import { packAll } from "../app/packing.js";
import { createLoadView } from "../three/load-view.js";
import { count, stopColor } from "../app/format.js";
import { delegate, refs } from "../app/dom.js";
import { html, setHtml } from "../app/html.js";
import { confirmLoad } from "../app/loads.js";
import { visit } from "../navigator.js";

// Încărcarea 3D a unei mașini din planul confirmat (Views/Loading/Vehicle.cshtml). Pagina vine gata
// de pe server, cu opririle în ordinea încărcării; duba vine în JSON (Loading/LoadResponse). Aici:
// coletele așezate în dubă, unghiul și zoomul, oprirea scoasă în evidență, ordinea opririlor și
// „Confirmă încărcarea”. Altă mașină e o altă pagină (lista din stânga, selectorul pe telefon).

const volume = (parcel) => parcel.l * parcel.w * parcel.h;

function activate(buttons, key, value) {
  for (const button of buttons) {
    const active = button.dataset[key] === value;
    button.classList.toggle("active", active);
    button.setAttribute("aria-pressed", active);
  }
}

export function mount(root, page) {
  const els = refs(root);
  const { clearStop } = refs(root, "data-action");
  const perspectives = [...root.querySelectorAll("[data-perspective]")];
  const ordering = [...root.querySelectorAll("[data-stop-order]")];
  const sceneButtons = [...perspectives, ...root.querySelectorAll("[data-zoom]")];
  const phone = window.matchMedia("(max-width: 767.98px)");
  const scene = els.scene ? JSON.parse(els.scene.textContent) : null;
  const stops = els.stops ? [...els.stops.children] : []; // în ordinea încărcării, ca de pe server

  let highlight = null;
  let view = null;
  let layout = { placed: [], rejected: [] };

  function showHighlight() {
    const order = scene?.orders.find((entry) => entry.id === highlight);
    view?.highlight(order?.id ?? null);
    for (const button of root.querySelectorAll("[data-highlight]")) {
      button.setAttribute("aria-pressed", button.dataset.highlight === order?.id);
    }
    if (clearStop) clearStop.hidden = !order;
    if (!scene || !els.sceneStatus) return;

    const shown = order ? layout.placed.filter(({ parcel }) => parcel.id === order.id).length : layout.placed.length;
    const rejected = order ? layout.rejected.filter((parcel) => parcel.id === order.id).length : layout.rejected.length;
    // planul e confirmat: ce nu încape în așezarea calculată se vede la rampă, nu se mai mută din Planificare
    setHtml(els.sceneStatus, html`
      ${order ? html`<strong>Oprirea ${order.stop} · ${order.city}</strong>` : ""}
      <span>${count(shown, "colet în dubă", "colete în dubă")}${rejected
        ? ` · ${count(rejected, "colet nu încape", "colete nu încap")} în așezarea calculată`
        : ""}</span>`);
  }

  function selectStop(id) {
    highlight = highlight === id ? null : id;
    showHighlight();
    if (highlight && phone.matches) els.viewport?.scrollIntoView({ block: "nearest" });
  }

  els.picker?.addEventListener("change", () => {
    if (els.picker.value) visit(els.picker.value);
  });

  root.addEventListener("click", delegate({
    "[data-highlight]": (stop) => selectStop(stop.dataset.highlight),
    "[data-perspective]": (button) => {
      if (!view) return;
      activate(perspectives, "perspective", button.dataset.perspective);
      view.setPerspective(button.dataset.perspective);
    },
    "[data-zoom]": (button) => view?.zoom(button.dataset.zoom === "in" ? 0.8 : 1.25),
    "[data-stop-order]": (button) => {
      activate(ordering, "stopOrder", button.dataset.stopOrder);
      // livrarea e ordinea încărcării, întoarsă: prima oprire intră ultima
      els.stops.append(...(button.dataset.stopOrder === "delivery" ? [...stops].reverse() : stops));
      els.stops.scrollTop = 0;
    },
    '[data-action="clear-stop"]': () => {
      const last = highlight;
      selectStop(null);
      els.stops?.querySelector(`[data-highlight="${CSS.escape(last)}"]`)?.focus({ preventScroll: true });
    },
    '[data-load] [data-action="load"]': confirmLoad,
  }));

  if (!scene) return; // fără încărcătură sau fără dimensiunile mașinii: mesajul e deja în pagină

  // ultima oprire intră prima; din fiecare comandă, întâi coletele mari
  const parcels = scene.orders.flatMap((order) => [...order.packages]
    .sort((a, b) => volume(b) - volume(a))
    .map((parcel) => ({ ...parcel, id: order.id, stop: order.stop })));
  layout = packAll(scene.vehicle.cargo, parcels);

  try {
    view = createLoadView(els.viewport);
  } catch {
    view = null;
  }
  if (view) {
    page.cleanup(() => view.dispose());
    view.setVehicle(scene.vehicle, scene.company, "overview");
    view.setParcels(layout.placed, (parcel) => stopColor(parcel.stop));
  } else {
    els.sceneMessage.textContent = "Vederea 3D necesită WebGL. Poți consulta ordinea din lista opririlor.";
  }
  els.sceneMessage.hidden = Boolean(view);
  for (const button of sceneButtons) button.disabled = !view;
  showHighlight();
}
