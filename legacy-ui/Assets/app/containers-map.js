import { L, baseMap } from "./base-map.js";
import { url } from "./format.js";
import { html, setHtml } from "./html.js";
import { icon } from "./icon.js";

// Harta containerelor (GeoJSON din GET /api/containers/map): drumul parcurs (linie plină), cel
// rămas până la destinație (întreruptă), porturile (destinațiile mai mari) și containerele, unde
// sunt acum, colorate după stare. Clic pe un container: unde e, nava, drumul, ETA-ul și pagina lui.

const CONSTANTA = [44.17, 28.65];

// „2026-12-02T08:00:00+02:00” → „02.12 08:00”: ora României, cum vine de la server
const when = (moment) => (moment ? `${moment.slice(8, 10)}.${moment.slice(5, 7)} ${moment.slice(11, 16)}` : "—");

const tone = (name) => (name ? ` is-${name}` : "");

// Leaflet primește HTML ca text (iconițe, ferestre): îl facem cu html`…`, apoi String(…)
const shipIcon = (state) =>
  L.divIcon({
    className: "",
    html: String(html`<span class="map-ship${tone(state)}">${icon("ship")}</span>`),
    iconSize: [30, 30],
    iconAnchor: [15, 15],
    popupAnchor: [0, -14],
  });

const popup = (p) => html`
  <div class="map-popup">
    <div class="order-card-top">
      <a class="mono fw-medium" href="${url(`containers/${p.number}`)}">${p.number}</a>
      <span class="status-chip${tone(p.tone)}"><span class="statusbar-dot" aria-hidden="true"></span>${p.statusTitle}</span>
    </div>
    <div>${p.text}</div>
    <div class="order-meta">${p.origin ?? "—"} → ${p.destination ?? "—"}${p.vessel ? ` · ${p.vessel}` : ""}</div>
    <div class="order-meta${p.etaPassed ? " text-danger" : ""}">ETA ${when(p.eta)}${p.etaPassed ? ", a trecut" : ""}${p.atSea ? " · loc estimat pe drum" : ""}</div>
  </div>`;

/** Harta în `el`; `draw(geojson)` o desenează din nou și întoarce câte containere arată. */
export function createContainersMap(el) {
  // harta lumii, cu zoom întreg: la jumătăți de zoom plăcile se măresc și se văd marginile lor pe mare
  const map = baseMap(el, { attribution: "drumuri pe mare: Eurostat SeaRoute", zoomSnap: 1 });
  const routes = L.layerGroup().addTo(map);
  const ports = L.layerGroup().addTo(map);
  const ships = L.layerGroup().addTo(map);

  const legend = L.control({ position: "topright" });
  legend.onAdd = () => {
    const div = L.DomUtil.create("div", "map-legend");
    setHtml(div, html`
      <div><span class="map-ship is-legend is-accent">${icon("ship")}</span> Pe drum</div>
      <div><span class="map-ship is-legend is-success">${icon("ship")}</span> Ajuns</div>
      <div><span class="map-ship is-legend">${icon("ship")}</span> La plecare</div>
      <div><span class="map-legend-line is-traveled"></span> Parcurs</div>
      <div><span class="map-legend-line is-remaining"></span> De parcurs</div>`);
    return div;
  };
  legend.addTo(map);

  function draw(collection) {
    routes.clearLayers();
    ports.clearLayers();
    ships.clearLayers();
    const bounds = [];
    let shown = 0;
    for (const { geometry, properties: p } of collection.features) {
      if (geometry.type === "LineString") {
        const line = geometry.coordinates.map(([lng, lat]) => [lat, lng]);
        L.polyline(line, { className: `map-sea-route is-${p.kind}`, interactive: false }).addTo(routes);
        bounds.push(...line);
        continue;
      }
      const [lng, lat] = geometry.coordinates;
      if (p.kind === "port") {
        L.circleMarker([lat, lng], { radius: p.destination ? 6 : 4, className: `map-port${p.destination ? " is-destination" : ""}` })
          .bindTooltip(String(html`${p.name}${p.code ? ` (${p.code})` : ""}`))
          .addTo(ports);
      } else {
        L.marker([lat, lng], { icon: shipIcon(p.tone), title: p.number, alt: p.number })
          .bindPopup(String(popup(p)))
          .addTo(ships);
        bounds.push([lat, lng]);
        shown++;
      }
    }
    if (bounds.length) map.fitBounds(L.latLngBounds(bounds), { padding: [30, 30], maxZoom: 7 });
    else map.setView(CONSTANTA, 5);
    return shown;
  }

  return { map, draw, destroy: () => map.remove() };
}
