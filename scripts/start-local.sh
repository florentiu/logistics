#!/bin/sh
set -eu

cd "$(dirname "$0")/.."
project=src/Logistics.Web

export DOTNET_ENVIRONMENT=Development ASPNETCORE_ENVIRONMENT=Development
ConnectionStrings__Logistics=$(node --print 'require("./src/Logistics.Web/appsettings.Development.json").ConnectionStrings.Logistics')
export ConnectionStrings__Logistics

# baza o creează migrate, dacă lipsește
docker compose up --wait --wait-timeout 60 postgres

if [ ! -d node_modules ]; then
  npm ci
fi
npm run build

dotnet run --project "$project" -- migrate
exec dotnet run --no-build --project "$project"
