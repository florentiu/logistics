import { getPlan, ready, subscribe } from "../app/store.js";
import { packAll } from "../app/packing.js";
import { createLoadView } from "../three/load-view.js";
import { count, km, m3, num, progress, stopColor, url } from "../app/format.js";
import { delegate, plainClick, refs } from "../app/dom.js";
import { html, setHtml } from "../app/html.js";

const mini = (ratio) => html`
  <div class="vehicle-mini-meter">
    <div><span>Volum</span><strong>${num(ratio * 100)}%</strong></div>
    ${progress(ratio, "Volum")}
  </div>`;

const meter = (label, used, max, unit, digits = 0) => html`
  <div class="vehicle-meter">
    <div class="vehicle-meter-label">${label}</div>
    <div class="vehicle-meter-value"><strong>${num(used, digits)}</strong> / ${num(max, digits)} ${unit}</div>
    ${progress(max ? used / max : 0, label)}
  </div>`;

const loadOrder = (orders) => [...orders].reverse();

export async function mount(root, page) {
  const els = refs(root);
  const { clearStop } = refs(root, "data-action");
  const perspectives = [...root.querySelectorAll("[data-perspective]")];
  const ordering = [...root.querySelectorAll("[data-stop-order]")];
  const sceneButtons = [...perspectives, ...root.querySelectorAll("[data-zoom]")];
  const phone = window.matchMedia("(max-width: 767.98px)");

  let selected = new URLSearchParams(location.search).get("v");
  let highlight = null;
  let orderBy = "delivery";
  let camera = "overview";
  let vehicle;
  let layout = { placed: [], rejected: [] };
  let view;
  let unavailable = false;
  let shownVehicle;
  let shownLoad;

  function activate(buttons, key, value) {
    for (const button of buttons) {
      const active = button.dataset[key] === value;
      button.classList.toggle("active", active);
      button.setAttribute("aria-pressed", active);
    }
  }

  function renderVehicles(vehicles) {
    const focused = els.vehicles.contains(document.activeElement) ? document.activeElement.dataset.vehicle : null;
    setHtml(els.vehicles, html`${vehicles.map((entry) => html`
      <a class="vehicle-item" href="${url("vehicles")}?v=${encodeURIComponent(entry.id)}" data-vehicle="${entry.id}"${entry.id === selected ? html` aria-current="true"` : ""}>
        <div class="vehicle-item-head">
          <div><strong class="vehicle-plate">${entry.plate}</strong><span class="vehicle-type">${entry.type} · ${count(entry.orders.length, "oprire", "opriri")}</span></div>
          <span class="small text-body-secondary">${km(entry.km)}</span>
        </div>
        ${mini(entry.capacityM3 ? entry.m3 / entry.capacityM3 : 0)}
      </a>`)}`);
    setHtml(els.picker, vehicles.length
      ? html`${vehicles.map((entry) => html`<option value="${entry.id}">${entry.plate} · ${count(entry.orders.length, "oprire", "opriri")}</option>`)}`
      : html`<option>Flotă fără vehicule</option>`);
    if (vehicle) els.picker.value = selected;
    els.picker.disabled = !vehicle;
    if (focused) els.vehicles.querySelector(`[data-vehicle="${CSS.escape(focused)}"]`)?.focus({ preventScroll: true });
  }

  function renderSummary(settings) {
    const { l, w, h } = vehicle.cargo;
    setHtml(els.summary, html`
      <div class="vehicle-summary-head">
        <div>
          <h2 class="summary-plate">${vehicle.plate}</h2>
          <div class="vehicle-type">${vehicle.type} · ${num(l / 100, 2)} × ${num(w / 100, 2)} × ${num(h / 100, 2)} m${vehicle.driver ? ` · ${vehicle.driver}` : ""}</div>
        </div>
        <span class="vehicle-stop-count small text-body-secondary">${count(vehicle.orders.length, "oprire", "opriri")}</span>
      </div>
      <div class="summary-meters">
        ${meter("Volum", vehicle.m3, vehicle.capacityM3, "m³", 1)}
        ${meter("Traseu dus-întors", vehicle.km, settings.maxRouteKm, "km")}
      </div>
      ${layout.rejected.length ? html`<p class="alert alert-warning small mb-0 py-2">
        ${count(layout.rejected.length, "colet nu încape", "colete nu încap")}. Vezi alocările în <a href="${url("planning")}">Planificare</a>.</p>` : ""}`);
  }

  function renderStops() {
    const focused = els.stops.contains(document.activeElement) ? document.activeElement.dataset.highlight : null;
    const scroll = els.stops.scrollTop;
    const orders = orderBy === "loading" ? loadOrder(vehicle.orders) : vehicle.orders;
    setHtml(els.stops, orders.length ? html`<ol role="list">${orders.map((order) => html`
      <li>
        <button type="button" class="stop-item" data-highlight="${order.id}" aria-pressed="${highlight === order.id}">
          <span class="stop-num mono" style="--stop-color:${stopColor(order.stop)}">${order.stop}</span>
          <span class="stop-info">
            <span class="stop-city">${order.city} <span class="stop-code mono">${order.id}</span></span>
            <span class="stop-meta">${order.client} · ${count(order.parcels, "colet", "colete")} · ${m3(order.m3)}</span>
          </span>
        </button>
      </li>`)}</ol>` : html`<p class="vehicle-empty">Mașina nu are comenzi în planul de azi.</p>`);
    for (const button of ordering) button.disabled = !orders.length;
    els.stops.scrollTop = scroll;
    if (focused) els.stops.querySelector(`[data-highlight="${CSS.escape(focused)}"]`)?.focus({ preventScroll: true });
  }

  function showHighlight() {
    const order = vehicle?.orders.find((entry) => entry.id === highlight);
    view?.highlight(order?.id ?? null);
    for (const button of els.stops.querySelectorAll("[data-highlight]")) {
      button.setAttribute("aria-pressed", button.dataset.highlight === order?.id);
    }
    clearStop.hidden = !order;

    const shown = order ? layout.placed.filter(({ parcel }) => parcel.id === order.id).length : layout.placed.length;
    const rejected = order ? layout.rejected.filter((parcel) => parcel.id === order.id).length : layout.rejected.length;
    setHtml(els.sceneStatus, html`
      ${order ? html`<strong>Oprirea ${order.stop} · ${order.city}</strong>` : ""}
      <span>${count(shown, "colet în dubă", "colete în dubă")}${rejected ? ` · ${count(rejected, "colet neîncărcat", "colete neîncărcate")}` : ""}</span>`);
  }

  function render() {
    const plan = getPlan();
    if (!plan) {
      els.summary.textContent = "Planul nu s-a putut încărca.";
      return;
    }
    if (!plan.vehicles.some((entry) => entry.id === selected)) selected = plan.vehicles[0]?.id;
    vehicle = plan.vehicles.find((entry) => entry.id === selected);
    renderVehicles(plan.vehicles);
    if (!vehicle) {
      setHtml(els.summary, html`<p class="vehicle-empty">Nu sunt vehicule în flotă.</p>`);
      els.stops.replaceChildren();
      els.sceneStatus.replaceChildren();
      els.sceneMessage.textContent = "Vederea 3D apare după alegerea unui vehicul.";
      els.sceneMessage.hidden = false;
      for (const button of [...sceneButtons, ...ordering]) button.disabled = true;
      clearStop.hidden = true;
      view?.dispose();
      view = null;
      shownVehicle = shownLoad = null;
      return;
    }
    if (!vehicle.orders.some((entry) => entry.id === highlight)) highlight = null;

    const packages = loadOrder(vehicle.orders).flatMap((order) => [...order.packages]
      .sort((a, b) => b.l * b.w * b.h - a.l * a.w * a.h)
      .map((parcel) => ({ ...parcel, id: order.id, stop: order.stop })));
    const loadKey = JSON.stringify([vehicle.cargo, packages.map(({ id, stop, l, w, h }) => [id, stop, l, w, h])]);
    const company = plan.settings.company;
    const branding = {
      name: company.name,
      logoUrl: company.logoFile ? url(`company-logo?v=${company.logoVersion}`) : null,
    };
    const vehicleKey = JSON.stringify([vehicle.id, vehicle.plate, vehicle.cargo, branding]);

    if (!view && !unavailable) {
      try {
        view = createLoadView(els.viewport);
      } catch {
        unavailable = true;
      }
    }
    if (view && shownVehicle !== vehicleKey) {
      view.setVehicle(vehicle, branding, camera);
      shownVehicle = vehicleKey;
    }
    if (shownLoad !== loadKey) {
      layout = packAll(vehicle.cargo, packages);
      view?.setParcels(layout.placed, (parcel) => stopColor(parcel.stop));
      shownLoad = loadKey;
    }
    if (!view) els.sceneMessage.textContent = "Vederea 3D necesită WebGL. Poți consulta ordinea din lista opririlor.";
    els.sceneMessage.hidden = Boolean(view);
    for (const button of sceneButtons) button.disabled = !view;
    renderSummary(plan.settings);
    renderStops();
    showHighlight();
  }

  function selectVehicle(id) {
    if (selected === id) return;
    selected = id;
    highlight = null;
    history.replaceState(history.state, "", `?${new URLSearchParams({ v: id })}`);
    render();
  }

  function selectStop(id) {
    highlight = highlight === id ? null : id;
    showHighlight();
    if (highlight && phone.matches) els.viewport.scrollIntoView({ block: "nearest" });
  }

  els.picker.addEventListener("change", () => selectVehicle(els.picker.value));
  root.addEventListener("click", delegate({
    "[data-vehicle]": (link, event) => {
      if (!plainClick(event)) return; // Ctrl/⌘ + click: vehiculul în altă filă
      event.preventDefault();
      selectVehicle(link.dataset.vehicle);
    },
    "[data-highlight]": (stop) => selectStop(stop.dataset.highlight),
    "[data-perspective]": (button) => {
      if (!view) return;
      camera = button.dataset.perspective;
      activate(perspectives, "perspective", camera);
      view.setPerspective(camera);
    },
    "[data-zoom]": (button) => view?.zoom(button.dataset.zoom === "in" ? 0.8 : 1.25),
    "[data-stop-order]": (button) => {
      if (!vehicle) return;
      orderBy = button.dataset.stopOrder;
      activate(ordering, "stopOrder", orderBy);
      els.stops.scrollTop = 0;
      renderStops();
    },
    '[data-action="clear-stop"]': () => {
      const last = highlight;
      selectStop(null);
      els.stops.querySelector(`[data-highlight="${CSS.escape(last)}"]`)?.focus({ preventScroll: true });
    },
  }));

  await ready;
  if (page.disposed) return;
  page.cleanup(subscribe(render));
  page.cleanup(() => view?.dispose());
  render();
}
