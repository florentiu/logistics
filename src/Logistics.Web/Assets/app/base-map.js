import L from "leaflet";
import "leaflet/dist/leaflet.css";

// Harta de bază a aplicației (Leaflet cu OpenStreetMap). Doar aici se încarcă Leaflet; hărțile
// paginilor (cursele, containerele) îl iau de aici.

export { L };

/** O hartă în `el`, cu straturile OpenStreetMap și sursa datelor paginii în atribuire. */
export function baseMap(el, { attribution = "", ...options } = {}) {
  const map = L.map(el, { zoomSnap: 0.5, ...options });
  L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
    maxZoom: 18,
    attribution: `&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>${attribution ? ` · ${attribution}` : ""}`,
  }).addTo(map);
  return map;
}
