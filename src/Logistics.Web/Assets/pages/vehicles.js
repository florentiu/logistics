import { getPlan, ready, subscribe } from "../app/store.js";
import { packAll } from "../app/packing.js";
import { createLoadView } from "../three/load-view.js";
import { count, esc, km, m3, num, progress, stopColor, url } from "../app/format.js";

const mini = (ratio) => `
  <div class="vehicle-mini-meter">
    <div><span>Volum</span><strong>${num(ratio * 100)}%</strong></div>
    ${progress(ratio, "Volum")}
  </div>`;

const meter = (label, used, max, unit, digits = 0) => `
  <div class="vehicle-meter">
    <div class="vehicle-meter-label">${label}</div>
    <div class="vehicle-meter-value"><strong>${num(used, digits)}</strong> / ${num(max, digits)} ${unit}</div>
    ${progress(max ? used / max : 0, label)}
  </div>`;

const loadOrder = (orders) => [...orders].reverse();

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = {
    vehicles: ref("vehicles"), picker: ref("picker"), summary: ref("summary"), stops: ref("stops"),
    viewport: ref("viewport"), sceneMessage: ref("scene-message"), sceneStatus: ref("scene-status"),
    clear: root.querySelector('[data-action="clear-stop"]'),
  };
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
    els.vehicles.innerHTML = vehicles.map((entry) => `
      <a class="vehicle-item" href="${url("vehicles")}?v=${encodeURIComponent(entry.id)}" data-vehicle="${esc(entry.id)}"${entry.id === selected ? ' aria-current="true"' : ""}>
        <div class="vehicle-item-head">
          <div><strong class="vehicle-plate">${esc(entry.plate)}</strong><span class="vehicle-type">${esc(entry.type)} · ${count(entry.orders.length, "oprire", "opriri")}</span></div>
          <span class="small text-body-secondary">${km(entry.km)}</span>
        </div>
        ${mini(entry.capacityM3 ? entry.m3 / entry.capacityM3 : 0)}
      </a>`).join("");
    els.picker.innerHTML = vehicles.map((entry) =>
      `<option value="${esc(entry.id)}">${esc(entry.plate)} · ${count(entry.orders.length, "oprire", "opriri")}</option>`).join("")
      || '<option>Flotă fără vehicule</option>';
    if (vehicle) els.picker.value = selected;
    els.picker.disabled = !vehicle;
    if (focused) els.vehicles.querySelector(`[data-vehicle="${CSS.escape(focused)}"]`)?.focus({ preventScroll: true });
  }

  function renderSummary(settings) {
    const { l, w, h } = vehicle.cargo;
    els.summary.innerHTML = `
      <div class="vehicle-summary-head">
        <div>
          <h2 class="summary-plate">${esc(vehicle.plate)}</h2>
          <div class="vehicle-type">${esc(vehicle.type)} · ${num(l / 100, 2)} × ${num(w / 100, 2)} × ${num(h / 100, 2)} m${vehicle.driver ? ` · ${esc(vehicle.driver)}` : ""}</div>
        </div>
        <span class="vehicle-stop-count small text-body-secondary">${count(vehicle.orders.length, "oprire", "opriri")}</span>
      </div>
      <div class="summary-meters">
        ${meter("Volum", vehicle.m3, vehicle.capacityM3, "m³", 1)}
        ${meter("Traseu dus-întors", vehicle.km, settings.maxRouteKm, "km")}
      </div>
      ${layout.rejected.length ? `<p class="alert alert-warning small mb-0 py-2">
        ${count(layout.rejected.length, "colet nu încape", "colete nu încap")}. Vezi alocările în <a href="${url("planning")}">Planificare</a>.</p>` : ""}`;
  }

  function renderStops() {
    const focused = els.stops.contains(document.activeElement) ? document.activeElement.dataset.highlight : null;
    const scroll = els.stops.scrollTop;
    const orders = orderBy === "loading" ? loadOrder(vehicle.orders) : vehicle.orders;
    els.stops.innerHTML = orders.length ? `<ol role="list">${orders.map((order) => `
      <li>
        <button type="button" class="stop-item" data-highlight="${esc(order.id)}" aria-pressed="${highlight === order.id}">
          <span class="stop-num mono" style="--stop-color:${stopColor(order.stop)}">${order.stop}</span>
          <span class="stop-info">
            <span class="stop-city">${esc(order.city)} <span class="stop-code mono">${esc(order.id)}</span></span>
            <span class="stop-meta">${esc(order.client)} · ${count(order.parcels, "colet", "colete")} · ${m3(order.m3)}</span>
          </span>
        </button>
      </li>`).join("")}</ol>` : '<p class="vehicle-empty">Mașina nu are comenzi în planul de azi.</p>';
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
    els.clear.hidden = !order;

    const shown = order ? layout.placed.filter(({ parcel }) => parcel.id === order.id).length : layout.placed.length;
    const rejected = order ? layout.rejected.filter((parcel) => parcel.id === order.id).length : layout.rejected.length;
    els.sceneStatus.innerHTML = `
      ${order ? `<strong>Oprirea ${order.stop} · ${esc(order.city)}</strong>` : ""}
      <span>${count(shown, "colet în dubă", "colete în dubă")}${rejected ? ` · ${count(rejected, "colet neîncărcat", "colete neîncărcate")}` : ""}</span>`;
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
      els.summary.innerHTML = '<p class="vehicle-empty">Nu sunt vehicule în flotă.</p>';
      els.stops.innerHTML = "";
      els.sceneStatus.innerHTML = "";
      els.sceneMessage.textContent = "Vederea 3D apare după alegerea unui vehicul.";
      els.sceneMessage.hidden = false;
      for (const button of [...sceneButtons, ...ordering]) button.disabled = true;
      els.clear.hidden = true;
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
  root.addEventListener("click", (event) => {
    const link = event.target.closest("[data-vehicle]");
    if (link) {
      if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
      event.preventDefault();
      selectVehicle(link.dataset.vehicle);
      return;
    }
    const stop = event.target.closest("[data-highlight]");
    if (stop) selectStop(stop.dataset.highlight);
    const perspective = event.target.closest("[data-perspective]");
    if (perspective && view) {
      camera = perspective.dataset.perspective;
      activate(perspectives, "perspective", camera);
      view.setPerspective(camera);
    }
    const zoom = event.target.closest("[data-zoom]");
    if (zoom) view?.zoom(zoom.dataset.zoom === "in" ? 0.8 : 1.25);
    const order = event.target.closest("[data-stop-order]");
    if (order && vehicle) {
      orderBy = order.dataset.stopOrder;
      activate(ordering, "stopOrder", orderBy);
      els.stops.scrollTop = 0;
      renderStops();
    }
    if (event.target.closest('[data-action="clear-stop"]')) {
      const last = highlight;
      selectStop(null);
      els.stops.querySelector(`[data-highlight="${CSS.escape(last)}"]`)?.focus({ preventScroll: true });
    }
  });

  await ready;
  if (page.disposed) return;
  page.cleanup(subscribe(render));
  page.cleanup(() => view?.dispose());
  render();
}
