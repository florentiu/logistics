#!/bin/sh
# Rețeaua maritimă a hărții containerelor (Eurostat SeaRoute / MARNET, licență EUPL-1.2), din
# pachetul npm @ssroute/data-eurostat: nodurile [id, lon, lat] și muchiile [de la, la, mile marine],
# comprimate, ca resurse ale Logistics.Infrastructure (Containers/SeaRoutes), cu licența lângă ele.
set -eu

cd "$(dirname "$0")/.."
version=0.2.1
target=src/Logistics.Infrastructure/Containers/SeaRoutes
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT

(cd "$work" && npm pack "@ssroute/data-eurostat@$version" --silent >/dev/null && tar xzf "ssroute-data-eurostat-$version.tgz")
gzip -9n -c "$work/package/data/nodes.json" >"$target/marnet-nodes.json.gz"
gzip -9n -c "$work/package/data/edges.json" >"$target/marnet-edges.json.gz"
cp "$work/package/LICENSE" "$target/MARNET-LICENSE.txt"
