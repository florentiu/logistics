import "./styles/main.scss";
import "bootstrap"; // JS-ul Bootstrap: dropdown, modal, tooltip, toast ...
import { initNav } from "./nav.js";

initNav();

// Modulul paginii: <div data-module="nume">. Fiecare se descarcă doar pe pagina lui
// (three.js și harta sunt mari).
const modules = {
  dashboard: () => import("./pages/dashboard.js"),
  orders: () => import("./pages/orders.js"),
  planning: () => import("./pages/planning.js"),
  settings: () => import("./pages/settings.js"),
  vehicles: () => import("./pages/vehicles.js"),
  trips: () => import("./pages/trips.js"),
  labels: () => import("./pages/labels.js"),
};

for (const el of document.querySelectorAll("[data-module]")) {
  modules[el.dataset.module]?.().then((m) => m.mount(el));
}
