import L from "leaflet";
import "leaflet/dist/leaflet.css";
import { carrierIds, count, http, km, m3, methodBadge, methodDot, methodOf, METHODS, stopColor } from "./format.js";
import { html, setHtml } from "./html.js";

// Harta cu cursele flotei proprii (pe drumurile reale) și toate destinațiile coletelor.
//
// Drumurile vin de la serverul nostru (GET /api/rute), care întreabă serverul de
// rutare OSRM local — adresele clienților nu pleacă la servicii externe.
// Dacă rutarea nu răspunde, cursa se desenează drept.

// Culoarea cursei a i-a (0, 1, 2 ...): aceleași culori ca opririle, din temă
export const routeColor = (i) => stopColor(i + 1);

const memory = new Map();

/** Drumul real printre puncte: { coords: [[lat, lng]...], km, minutes } sau null */
export function roadRoute(points) {
  const key = points.map((p) => `${p.lng.toFixed(5)},${p.lat.toFixed(5)}`).join(";");
  if (!memory.has(key)) {
    memory.set(
      key,
      // ";" codat: unele proxy-uri (Traefik) transformă ";" din query în "&"
      http(`api/routes?p=${encodeURIComponent(key)}`, { headers: { Accept: "application/json" } })
        .then((r) => (r.ok ? r.json() : null))
        .catch(() => null),
    );
  }
  return memory.get(key);
}

/**
 * Fereastra unui colet pe hartă: datele lui și unde îl trimiți
 * (o dubă anume, un transportator, Neplanificat). Butoanele au data-move / data-order.
 */
export function assignPopup(o, plan, colorOf, editable = true) {
  const where = o.method === "flota" ? `vehicle:${o.vehicleId}` : o.method;
  const button = (value, dot, label, note = "") =>
    html`<button type="button" class="map-assign-btn${value.startsWith("vehicle:") ? " is-van" : ""}${where === value ? " is-active" : ""}" data-move="${value}" data-order="${o.id}">
       ${dot}<span>${label}</span>${note && html`<small>${note}</small>`}
     </button>`;

  const vans = plan.vehicles.map((v) =>
    button(
      `vehicle:${v.id}`,
      html`<span class="method-dot" style="background:${colorOf(v.id)}"></span>`,
      v.plate,
      v.destination ? `→ ${v.destination}` : "fără cursă",
    ));

  return html`
    <div class="map-popup">
      <div class="order-card-top"><span class="order-id">${o.id}</span> ${methodBadge(o.method)}${o.stop ? html` <span class="order-time">oprirea ${o.stop}</span>` : ""}</div>
      <div class="order-client">${o.client}</div>
      <div class="order-meta">${o.city}, ${o.county} · ${count(o.parcels, "colet", "colete")} · ${m3(o.m3)} · ${km(o.km)}</div>
      <div class="order-meta">${o.reason}</div>
      ${editable && html`
        <div class="map-assign-title">Trimite cu</div>
        <div class="map-assign">
          ${vans}
          ${carrierIds().map((id) => button(id, methodDot(id), METHODS[id].one))}
          ${button("neplanificat", methodDot("neplanificat"), "Neplanificat")}
        </div>
        ${o.manual && html`<button type="button" class="btn btn-link btn-sm p-0 mt-1" data-move="" data-order="${o.id}">Revino la propunerea automată</button>`}`}
    </div>`;
}

// Leaflet primește HTML ca text (iconițe, etichete, ferestre): îl facem cu html`…`, apoi String(…)
const stopIcon = (number, color, dim) =>
  L.divIcon({
    className: "",
    html: String(html`<span class="map-stop${dim ? " is-dim" : ""}" style="--stop-color:${color}">${number}</span>`),
    iconSize: [22, 22],
    iconAnchor: [11, 11],
  });

const depotIcon = L.divIcon({ className: "", html: '<span class="map-depot">D</span>', iconSize: [24, 24], iconAnchor: [12, 12] });

/**
 * @param {HTMLElement} el
 * @param {{ popup?: (order) => Html, onPopupClick?: (event) => void, keepPopupInView?: boolean, onRoadKm?: (vehicleId, km) => void }} options
 *   popup: fereastra unei destinații, ca html`…` (de exemplu assignPopup)
 */
export function createRoutesMap(el, options = {}) {
  const map = L.map(el, { zoomSnap: 0.5 });
  L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
    maxZoom: 18,
    attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> · rute OSRM',
  }).addTo(map);

  const routesLayer = L.layerGroup().addTo(map);
  const markersLayer = L.layerGroup().addTo(map);

  const legend = L.control({ position: "topright" });
  legend.onAdd = () => {
    const div = L.DomUtil.create("div", "map-legend");
    setHtml(div, html`
      <div><span class="map-stop is-legend" style="--stop-color:${routeColor(0)}">1</span> Oprire mașină proprie</div>
      ${[...carrierIds(), "neplanificat"].map((m) => html`<div><span class="method-dot ${methodOf(m).cls}" style="border-radius:50%"></span> ${methodOf(m).label}</div>`)}
      <div><span class="map-depot is-legend">D</span> Depozit</div>`);
    return div;
  };
  legend.addTo(map);

  if (options.onPopupClick) {
    // onclick (nu addEventListener): aceeași fereastră deschisă de mai multe ori are un singur handler
    map.on("popupopen", (e) => {
      e.popup.getElement().onclick = options.onPopupClick;
    });
  }

  let version = 0;
  let fitted = false;
  let lastPlan = null;
  let highlight = null;

  const colorOf = (plan, vehicleId) =>
    routeColor(Math.max(0, plan.vehicles.findIndex((v) => v.id === vehicleId)));

  function draw(plan) {
    const current = ++version;
    lastPlan = plan;
    routesLayer.clearLayers();
    markersLayer.clearLayers();
    const { depot } = plan;

    // Cursele: întâi drept, apoi pe drumul real când răspunde OSRM
    plan.vehicles.forEach((v, i) => {
      if (!v.orders.length) return;
      const color = routeColor(i);
      const dim = highlight && highlight !== v.id;
      const points = [depot, ...v.orders, depot];
      const line = L.polyline(
        points.map((p) => [p.lat, p.lng]),
        { color, weight: 4, opacity: dim ? 0.15 : 0.45, dashArray: "6 8" },
      )
        .bindTooltip(String(html`${v.plate} → ${v.destination ?? ""} · ${km(v.km)}`), { sticky: true })
        .addTo(routesLayer);

      roadRoute(points).then((road) => {
        if (!road || current !== version) return;
        line.setLatLngs(road.coords);
        line.setStyle({ dashArray: null, opacity: dim ? 0.2 : 0.85 });
        options.onRoadKm?.(v.id, road.km);
      });
    });

    // Destinațiile
    for (const o of plan.orders) {
      const popup = options.popup ? options.popup(o) : null;
      let marker;
      if (o.method === "flota" && o.vehicleId) {
        const dim = highlight && highlight !== o.vehicleId;
        marker = L.marker([o.lat, o.lng], {
          icon: stopIcon(o.stop, colorOf(plan, o.vehicleId), dim),
          title: `${o.id} · ${o.city}`,
          zIndexOffset: dim ? 300 : 500,
        });
      } else {
        marker = L.circleMarker([o.lat, o.lng], {
          radius: o.big ? 7 : 5,
          color: "#fff",
          weight: 1.5,
          fillColor: methodOf(o.method).color,
          fillOpacity: highlight ? 0.35 : 0.95,
        });
      }
      if (popup) marker.bindPopup(String(popup), { minWidth: 280, maxWidth: 320, keepInView: options.keepPopupInView });
      marker.addTo(markersLayer);
    }

    L.marker([depot.lat, depot.lng], { icon: depotIcon, zIndexOffset: 1000 })
      .bindTooltip(String(html`Depozit · ${depot.name}`))
      .addTo(markersLayer);

    map.invalidateSize();
    if (!fitted) {
      if (plan.orders.length) {
        map.fitBounds(L.latLngBounds([...plan.orders, depot].map((p) => [p.lat, p.lng])), { padding: [30, 30] });
        fitted = true;
      } else if (current === 1) {
        map.setView([depot.lat, depot.lng], 11);
      }
    }
  }

  return {
    map,
    update(plan, vehicleId = null) {
      highlight = vehicleId;
      draw(plan);
    },
    // la plecarea de pe pagină: Leaflet scoate și ascultătorii de pe window
    destroy() {
      version += 1;
      map.remove();
    },
    // Încadrează o cursă (sau tot, dacă vehicleId e null)
    focus(vehicleId) {
      if (!lastPlan) return;
      const v = lastPlan.vehicles.find((x) => x.id === vehicleId);
      const points = v ? [lastPlan.depot, ...v.orders] : [lastPlan.depot, ...lastPlan.orders];
      if (points.length > 1) map.fitBounds(L.latLngBounds(points.map((p) => [p.lat, p.lng])), { padding: [40, 40], animate: false });
      else map.setView([lastPlan.depot.lat, lastPlan.depot.lng], 11, { animate: false });
    },
    colorOf: (vehicleId) => (lastPlan ? colorOf(lastPlan, vehicleId) : routeColor(0)),
  };
}
