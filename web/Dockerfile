# Imaginea aplicației React (frontend-ul), separată de cea a API-ului (Dockerfile din rădăcină): fișierele
# construite de Vite, servite de nginx, fără root. Adresa API-ului se dă la pornire (LOGISTICS_API_URL),
# nu la build, deci aceeași imagine merge la orice instalare. Se construiește din rădăcina repo-ului:
# clientul API-ului se face din contractul lui (src/Logistics.Web/openapi.json).
#
#   docker build -f web/Dockerfile -t logistics-web .
#   docker run -p 8081:8080 -e LOGISTICS_API_URL=https://api.firma.ro logistics-web

# --- fișierele aplicației: tipurile verificate, apoi build-ul Vite, în web/dist
FROM node:22-bookworm-slim AS build
WORKDIR /src
COPY web/package.json web/package-lock.json web/
RUN npm --prefix web ci --ignore-scripts
COPY web web
COPY src/Logistics.Web/openapi.json src/Logistics.Web/
RUN npm --prefix web run build

# --- producție: nginx pe 8080, ca utilizatorul nginx
FROM nginxinc/nginx-unprivileged:1.30-alpine
USER root
# configurația instalării o scrie la pornire 40-logistics-config.sh, aici (paginile rămân doar de citit)
RUN mkdir -p /run/logistics && chown nginx:nginx /run/logistics
USER nginx
COPY web/docker/nginx.conf /etc/nginx/conf.d/default.conf
COPY web/docker/headers.conf /etc/nginx/logistics/headers.conf
COPY --chmod=0755 web/docker/config.sh /docker-entrypoint.d/40-logistics-config.sh
COPY --from=build /src/web/dist /usr/share/nginx/html

EXPOSE 8080

HEALTHCHECK --interval=10s --timeout=5s --start-period=10s --retries=3 \
  CMD ["wget", "-q", "-O", "/dev/null", "http://127.0.0.1:8080/config.json"]
