# Imaginea de producție (Dokploy, logistics.florentiu.me): interfața cu Vite, aplicația cu
# dotnet publish, pe imaginea aspnet. La pornire rulează `migrate`, apoi aplicația (docker/entrypoint.sh).
#
#   docker build -t logistics .
#   docker run -p 8080:8080 -v /cale/certificat:/run/secrets/logistics:ro \
#     -e ConnectionStrings__Logistics=... \
#     -e Logistics__DataProtection__CertificatePath=/run/secrets/logistics/dataprotection.pfx \
#     -e Logistics__DataProtection__CertificatePassword=... logistics

# --- interfața: src/Logistics.Host/wwwroot/build
FROM node:22-bookworm-slim AS assets
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci --ignore-scripts
COPY vite.config.js ./
COPY src/Logistics.Host/Assets src/Logistics.Host/Assets
RUN npm run build

# --- proiectele (.csproj și Directory.*.props din src), fără surse: restore-ul de mai jos rămâne
#     în cache cât nu se schimbă niciun proiect, oricâte module ar fi
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS projects
WORKDIR /src
COPY src ./src
RUN find src -type f ! -name '*.csproj' ! -name 'Directory.*.props' -delete

# --- aplicația: dotnet publish (avertismentele sunt erori, ca în CI)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY --from=projects /src/src ./src
RUN dotnet restore src/Logistics.Host/Logistics.Host.csproj
COPY src ./src
COPY --from=assets /src/src/Logistics.Host/wwwroot/build src/Logistics.Host/wwwroot/build
RUN dotnet publish src/Logistics.Host/Logistics.Host.csproj --configuration Release --no-restore --output /out

# --- producție
FROM mcr.microsoft.com/dotnet/aspnet:10.0
# Npgsql încearcă GSSAPI la conectare; fără bibliotecă scrie o eroare în log la fiecare pornire
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out ./
COPY --chmod=0755 docker/entrypoint.sh /entrypoint.sh
# HTTPS-ul îl fac Cloudflare și Traefik: X-Forwarded-Proto/For ajung la aplicație
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

USER app
EXPOSE 8080

# /health/live răspunde când aplicația a pornit (după migrate). Swarm pornește versiunea nouă,
# așteaptă să fie sănătoasă și abia apoi o oprește pe cea veche. Fără curl în imagine: bash, /dev/tcp.
HEALTHCHECK --interval=10s --timeout=5s --start-period=60s --retries=3 \
  CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health/live HTTP/1.0\\r\\nHost: localhost\\r\\n\\r\\n' >&3 && head -1 <&3 | grep -q ' 200 '"]

ENTRYPOINT ["/entrypoint.sh"]
