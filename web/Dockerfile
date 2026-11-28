# Imaginea aplicației React (Dokploy): build-ul Vite din web/, servit de nginx ca fișiere statice, pe portul 8080.
# Contextul e rădăcina repo-ului, fiindcă clientul API-ului se face din src/Logistics.Web/openapi.json; ce intră în el
# spune web/Dockerfile.dockerignore. Adresa API-ului e în web/public/config.json, pe care build-ul îl copiază.
#
#   docker build -f web/Dockerfile -t logistics-web .
#   docker run -p 8080:8080 logistics-web

# --- build-ul, ca în CI: npm ci (cu lockfile-ul), apoi clientul API-ului, rutele, tipurile și Vite
FROM node:22-slim AS build
WORKDIR /repo
COPY web/package.json web/package-lock.json web/
RUN npm --prefix web ci --ignore-scripts
COPY src/Logistics.Web/openapi.json src/Logistics.Web/
COPY web web
RUN npm --prefix web run build

# --- producție: nginx fără root, pe 8080
FROM nginxinc/nginx-unprivileged:1.30-alpine
COPY web/nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /repo/web/dist /usr/share/nginx/html
EXPOSE 8080

# Swarm pornește versiunea nouă, așteaptă să fie sănătoasă și abia apoi o oprește pe cea veche
HEALTHCHECK --interval=10s --timeout=5s --start-period=10s --retries=3 \
  CMD ["wget", "-q", "-O", "/dev/null", "http://127.0.0.1:8080/"]
