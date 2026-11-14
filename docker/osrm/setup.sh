#!/usr/bin/env sh
# Pregătește serverul de rutare OSRM cu harta României (OpenStreetMap, de pe Geofabrik).
# Rulează o singură dată (și când vrei hartă mai nouă): npm run routing:setup
# Apoi: docker compose up -d osrm   → http://localhost:5000
set -e

cd "$(dirname "$0")"
mkdir -p data

IMAGE="ghcr.io/project-osrm/osrm-backend:v5.27.1"
PBF="data/romania-latest.osm.pbf"

if [ ! -f "$PBF" ]; then
  echo "→ Descarc harta României…"
  curl -fL --progress-bar -o "$PBF.part" https://download.geofabrik.de/europe/romania-latest.osm.pbf
  mv "$PBF.part" "$PBF"
fi

echo "→ Extrag drumurile (profil mașină)…"
docker run --rm -v "$PWD/data:/data" "$IMAGE" osrm-extract -p /opt/car.lua /data/romania-latest.osm.pbf

echo "→ Pregătesc rutarea…"
docker run --rm -v "$PWD/data:/data" "$IMAGE" osrm-partition /data/romania-latest.osrm
docker run --rm -v "$PWD/data:/data" "$IMAGE" osrm-customize /data/romania-latest.osrm

echo "✓ Gata. Pornește serverul cu: docker compose up -d osrm"
