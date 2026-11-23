#!/bin/sh
set -eu

cd "$(dirname "$0")/.."
project=src/Logistics.Host

export DOTNET_ENVIRONMENT=Development ASPNETCORE_ENVIRONMENT=Development
ConnectionStrings__Logistics=$(node --print 'require("./src/Logistics.Host/appsettings.Development.json").ConnectionStrings.Logistics')
export ConnectionStrings__Logistics

docker compose up --wait --wait-timeout 60 postgres
docker compose exec -T postgres sh -ec '
  exec psql -X --set=ON_ERROR_STOP=1 --username="$POSTGRES_USER" --dbname=postgres --set=database="$POSTGRES_DB"
' <<'SQL'
SELECT format('CREATE DATABASE %I', :'database')
WHERE NOT EXISTS (SELECT 1 FROM pg_database WHERE datname = :'database')
\gexec
SQL

if [ ! -d node_modules ]; then
  npm ci
fi
npm run build

dotnet run --project "$project" -- migrate
exec dotnet run --no-build --project "$project"
