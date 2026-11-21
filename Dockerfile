# Imaginea de producție (Dokploy, logistics.florentiu.me): interfața cu Vite, aplicația cu
# dotnet publish, pe imaginea aspnet. La pornire rulează `migrate`, apoi aplicația (docker/entrypoint.sh).
#
#   docker build -t tms .
#   docker run -p 8080:8080 -v /cale/certificat:/run/secrets/tms:ro \
#     -e ConnectionStrings__Tms=... \
#     -e Tms__DataProtection__CertificatePath=/run/secrets/tms/dataprotection.pfx \
#     -e Tms__DataProtection__CertificatePassword=... tms

# --- interfața: src/Tms.Web/wwwroot/build
FROM node:22-bookworm-slim AS assets
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci --ignore-scripts
COPY vite.config.js ./
COPY src/Tms.Web/Assets src/Tms.Web/Assets
RUN npm run build

# --- aplicația: dotnet publish (avertismentele sunt erori, ca în CI)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/Tms.Core/Tms.Core.csproj src/Tms.Core/
COPY src/Tms.Web/Tms.Web.csproj src/Tms.Web/
RUN dotnet restore src/Tms.Web/Tms.Web.csproj
COPY src ./src
COPY --from=assets /src/src/Tms.Web/wwwroot/build src/Tms.Web/wwwroot/build
RUN dotnet publish src/Tms.Web/Tms.Web.csproj --configuration Release --no-restore --output /out

# --- producție
FROM mcr.microsoft.com/dotnet/aspnet:10.0
# Npgsql încearcă GSSAPI la conectare; fără bibliotecă scrie o eroare în log la fiecare pornire
RUN apt-get update \
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /out ./
COPY --chmod=0755 docker/entrypoint.sh /entrypoint.sh
# fișierele aplicației (logo-ul): un volum montat aici, ca să rămână între versiuni
RUN mkdir -p /app/storage && chown app:app /app/storage

# HTTPS-ul îl fac Cloudflare și Traefik: X-Forwarded-Proto/For ajung la aplicație
ENV ASPNETCORE_HTTP_PORTS=8080 \
    ASPNETCORE_FORWARDEDHEADERS_ENABLED=true \
    Tms__StoragePath=/app/storage

USER app
EXPOSE 8080

# /health/live răspunde când aplicația a pornit (după migrate). Swarm pornește versiunea nouă,
# așteaptă să fie sănătoasă și abia apoi o oprește pe cea veche. Fără curl în imagine: bash, /dev/tcp.
HEALTHCHECK --interval=10s --timeout=5s --start-period=60s --retries=3 \
  CMD ["bash", "-c", "exec 3<>/dev/tcp/127.0.0.1/8080 && printf 'GET /health/live HTTP/1.0\\r\\nHost: localhost\\r\\n\\r\\n' >&3 && head -1 <&3 | grep -q ' 200 '"]

ENTRYPOINT ["/entrypoint.sh"]
