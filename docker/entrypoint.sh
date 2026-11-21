#!/bin/sh
# Pornirea în producție (Dockerfile).
#  - fără argumente: schema bazei la zi (migrate), apoi aplicația. Dacă migrate pică, aplicația
#    nu pornește, iar Swarm păstrează versiunea veche.
#  - cu argumente: doar comanda, de exemplu `docker run -it --rm <imagine> users create ana@firma.ro`.
set -e

if [ "$#" -gt 0 ]; then
    exec dotnet /app/Logistics.Web.dll "$@"
fi

dotnet /app/Logistics.Web.dll migrate
exec dotnet /app/Logistics.Web.dll
