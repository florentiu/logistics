import L from "leaflet";
import "leaflet/dist/leaflet.css";
import { METHODS, esc, km } from "./format.js";

// Harta cu cursele Renania (pe drumurile reale) și toate destinațiile coletelor.
//
// Drumurile vin de la OSRM (router.project-osrm.org, date OpenStreetMap):
// serviciu public, bun pentru dezvoltare. În producție folosim un server de rutare
// propriu sau un furnizor plătit. Dacă OSRM nu răspunde, cursa se desenează drept.

export const ROUTE_COLORS = ["#3b6cf6", "#0ca678", "#d6336c", "#f59f00", "#7048e8", "#1098ad"];

const OSRM = "https://router.project-osrm.org/route/v1/driving/";
const memory = new Map();

function cacheGet(key) {
  try {
    const saved = sessionStorage.getItem(`osrm:${key}`);
    return saved ? JSON.parse(saved) : null;
  } catch {
    return null;
  }
}

function cacheSet(key, value) {
  try {
    sessionStorage.setItem(`osrm:${key}`, JSON.stringify(value));
  } catch {
    // fără sessionStorage: doar cache în memorie
  }
}

/** Drumul real printre puncte: { coords: [[lat, lng]...], km } sau null */
export function roadRoute(points) {
  const key = points.map((p) => `${p.lng.toFixed(5)},${p.lat.toFixed(5)}`).join(";");
  if (!memory.has(key)) {
    const cached = cacheGet(key);
    memory.set(
      key,
      cached
        ? Promise.resolve(cached)
        : fetch(`${OSRM}${key}?overview=full&geometries=geojson`)
            .then((r) => (r.ok ? r.json() : Promise.reject(new Error(`OSRM ${r.status}`))))
            .then((data) => {
              if (data.code !== "Ok") return null;
              const route = data.routes[0];
              const value = { coords: route.geometry.coordinates.map(([lng, lat]) => [lat, lng]), km: route.distance / 1000 };
              cacheSet(key, value);
              return value;
            })
            .catch(() => null),
    );
  }
  return memory.get(key);
}

const stopIcon = (number, color, dim) =>
  L.divIcon({
    className: "",
    html: `<span class="map-stop${dim ? " is-dim" : ""}" style="--stop-color:${color}">${number}</span>`,
    iconSize: [22, 22],
    iconAnchor: [11, 11],
  });

const depotIcon = L.divIcon({ className: "", html: '<span class="map-depot">D</span>', iconSize: [24, 24], iconAnchor: [12, 12] });

/**
 * @param {HTMLElement} el
 * @param {{ popup?: (order) => string, onPopupClick?: (event) => void, onRoadKm?: (vehicleId, km) => void }} options
 */
export function createRoutesMap(el, options = {}) {
  const map = L.map(el, { zoomSnap: 0.5 });
  L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
    maxZoom: 18,
    attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> · rute <a href="https://project-osrm.org">OSRM</a>',
  }).addTo(map);

  const routesLayer = L.layerGroup().addTo(map);
  const markersLayer = L.layerGroup().addTo(map);

  const legend = L.control({ position: "topright" });
  legend.onAdd = () => {
    const div = L.DomUtil.create("div", "map-legend");
    div.innerHTML = `
      <div><span class="map-stop is-legend" style="--stop-color:${ROUTE_COLORS[0]}">1</span> Oprire mașină Renania</div>
      ${["innoship", "curier", "neplanificat"].map((m) => `<div><span class="method-dot method-dot-${m}" style="border-radius:50%"></span> ${METHODS[m].label}</div>`).join("")}
      <div><span class="map-depot is-legend">D</span> Depozit</div>`;
    return div;
  };
  legend.addTo(map);

  if (options.onPopupClick) {
    map.on("popupopen", (e) => e.popup.getElement().addEventListener("click", options.onPopupClick));
  }

  let version = 0;
  let fitted = false;
  let lastPlan = null;
  let highlight = null;

  const colorOf = (plan, vehicleId) =>
    ROUTE_COLORS[Math.max(0, plan.vehicles.findIndex((v) => v.id === vehicleId)) % ROUTE_COLORS.length];

  function draw(plan) {
    const current = ++version;
    lastPlan = plan;
    routesLayer.clearLayers();
    markersLayer.clearLayers();
    const { depot } = plan;

    // Cursele: întâi drept, apoi pe drumul real când răspunde OSRM
    plan.vehicles.forEach((v, i) => {
      if (!v.orders.length) return;
      const color = ROUTE_COLORS[i % ROUTE_COLORS.length];
      const dim = highlight && highlight !== v.id;
      const points = [depot, ...v.orders, depot];
      const line = L.polyline(
        points.map((p) => [p.lat, p.lng]),
        { color, weight: 4, opacity: dim ? 0.15 : 0.45, dashArray: "6 8" },
      )
        .bindTooltip(`${esc(v.plate)} → ${esc(v.destination ?? "")} · ${km(v.km)}`, { sticky: true })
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
      if (o.method === "renania" && o.vehicleId) {
        marker = L.marker([o.lat, o.lng], {
          icon: stopIcon(o.stop, colorOf(plan, o.vehicleId), highlight && highlight !== o.vehicleId),
          zIndexOffset: 500,
        });
      } else {
        marker = L.circleMarker([o.lat, o.lng], {
          radius: o.big ? 7 : 5,
          color: "#fff",
          weight: 1.5,
          fillColor: METHODS[o.method].color,
          fillOpacity: highlight ? 0.35 : 0.95,
        });
      }
      if (popup) marker.bindPopup(popup);
      marker.addTo(markersLayer);
    }

    L.marker([depot.lat, depot.lng], { icon: depotIcon, zIndexOffset: 1000 })
      .bindTooltip(`Depozit · ${esc(depot.name)}`)
      .addTo(markersLayer);

    map.invalidateSize();
    if (!fitted && plan.orders.length) {
      map.fitBounds(L.latLngBounds([...plan.orders, depot].map((p) => [p.lat, p.lng])), { padding: [30, 30] });
      fitted = true;
    }
  }

  return {
    map,
    update: draw,
    setHighlight(vehicleId) {
      highlight = vehicleId;
      if (lastPlan) draw(lastPlan);
    },
    // Încadrează o cursă (sau tot, dacă vehicleId e null)
    focus(vehicleId) {
      if (!lastPlan) return;
      const v = lastPlan.vehicles.find((x) => x.id === vehicleId);
      const points = v ? [lastPlan.depot, ...v.orders] : [lastPlan.depot, ...lastPlan.orders];
      if (points.length > 1) map.fitBounds(L.latLngBounds(points.map((p) => [p.lat, p.lng])), { padding: [40, 40] });
    },
    colorOf: (vehicleId) => (lastPlan ? colorOf(lastPlan, vehicleId) : ROUTE_COLORS[0]),
  };
}
