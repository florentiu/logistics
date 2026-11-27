#!/bin/sh
# Configurația instalării pentru aplicație (/config.json, citit de src/config.ts la pornire), din
# variabilele containerului. Fără adresa API-ului, containerul nu pornește.
set -eu

if ! printf '%s' "${LOGISTICS_API_URL:-}" | grep -Eq '^https?://[A-Za-z0-9.-]+(:[0-9]+)?$'; then
  echo "LOGISTICS_API_URL trebuie să fie adresa API-ului, fără cale: de exemplu https://api.firma.ro" >&2
  exit 1
fi

printf '{"apiUrl":"%s"}\n' "$LOGISTICS_API_URL" > /run/logistics/config.json
