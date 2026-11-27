#!/bin/sh
# Pornirea locală (npm start): PostgreSQL din docker compose, migrările, aplicația React pe
# http://localhost:5174 (Vite, oprit odată cu scriptul) și API-ul pe http://localhost:5000.
set -eu

cd "$(dirname "$0")/.."
project=src/Logistics.Web

export DOTNET_ENVIRONMENT=Development ASPNETCORE_ENVIRONMENT=Development
ConnectionStrings__Logistics=$(node --print 'require("./src/Logistics.Web/appsettings.Development.json").ConnectionStrings.Logistics')
export ConnectionStrings__Logistics

# baza o creează migrate, dacă lipsește
docker compose up --wait --wait-timeout 60 postgres

dotnet run --project "$project" -- migrate

# aplicația React (web/): clientul API-ului din contract, apoi serverul ei Vite; vite chiar în procesul
# din fundal (exec), ca la ieșire să se oprească el, nu doar un npm din jurul lui
if [ ! -d web/node_modules ]; then
  npm --prefix web ci
fi
npm --prefix web run api
(cd web && exec node_modules/.bin/vite) &
web=$!
trap 'kill "$web" 2>/dev/null' EXIT INT TERM

dotnet run --no-build --project "$project"
