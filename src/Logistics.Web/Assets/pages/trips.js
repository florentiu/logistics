import { getPlan, moveOrder, ready, subscribe } from "../app/store.js";
import { assignPopup, createRoutesMap, routeColor } from "../app/routes-map.js";
import { icon } from "../app/icon.js";
import { toast } from "../app/toast.js";
import { carrierIds, count, esc, hasModule, km, lei, m3, methodDot, methodOf, METHODS, num, progress, url } from "../app/format.js";

const hours = (minutes) => {
  const rounded = Math.round(minutes);
  const h = Math.floor(rounded / 60);
  const m = rounded % 60;
  return h ? `${h} h ${String(m).padStart(2, "0")} min` : `${m} min`;
};

function summary(plan, active) {
  const totalKm = active.reduce((total, vehicle) => total + vehicle.km, 0);
  const couriers = [...carrierIds(), "neplanificat"]
    .map((method) => `<span class="trips-method">${methodDot(method)} ${esc(methodOf(method).label)} <strong>${num(plan.totals[method]?.count ?? 0)}</strong></span>`)
    .join("");

  return `
    <dl class="trips-stats">
      <div><dt>Curse proprii</dt><dd>${num(active.length)}</dd></div>
      <div><dt>Distanță totală</dt><dd>${km(totalKm)}</dd></div>
      <div><dt>Economii la curier</dt><dd>~${lei(plan.onTheWay.saved)}</dd></div>
    </dl>
    <div class="trips-breakdown">
      <span>${count(plan.onTheWay.count, "colet mic luat", "colete mici luate")} pe drum</span>
      ${couriers}
      ${plan.totals.neplanificat.count ? `<a href="${url("planning")}">Rezolvă în Planificare ${icon("chevron-right")}</a>` : ""}
    </div>`;
}

function vehicleRow(vehicle, color, selected) {
  return `
    <li>
      <button type="button" class="trip-row" data-vehicle="${esc(vehicle.id)}" aria-controls="trips-details"
          aria-pressed="${selected === vehicle.id}" style="--trip-color:${color}">
        <span class="trip-swatch" aria-hidden="true"></span>
        <span class="trip-row-main">
          <strong class="mono">${esc(vehicle.plate)}</strong>
          <span>${esc(vehicle.destination)} · ${count(vehicle.orders.length, "oprire", "opriri")}</span>
        </span>
        <span class="trip-row-km num${vehicle.overKm ? " text-danger" : ""}">${km(vehicle.km)}</span>
        ${icon("chevron-right")}
      </button>
    </li>`;
}

function details(vehicle, color, plan) {
  const way = vehicle.orders.filter((order) => order.onTheWay).length;
  const stops = vehicle.orders.map((order) => `
    <li>
      <span class="trip-stop-num">${order.stop}</span>
      <div class="trip-stop-info">
        <div><strong>${esc(order.city)}</strong> <span class="trip-stop-code mono">${esc(order.id)}</span></div>
        <div class="trip-stop-meta">${esc(order.client)} · ${count(order.parcels, "colet", "colete")} · ${m3(order.m3)}</div>
        ${order.onTheWay ? `<span class="order-tag is-way">pe drum${order.detour > 0 ? ` +${km(order.detour)}` : ""}</span>` : ""}
        ${order.big ? '<span class="order-tag is-big">mare</span>' : ""}
      </div>
    </li>`).join("");
  const id = encodeURIComponent(vehicle.id);
  const actions = [
    hasModule("labels") ? `<a class="btn btn-sm btn-outline-secondary" href="${url(`labels?trip=${id}`)}">${icon("tag")} Foi colete</a>` : "",
    hasModule("fleet") ? `<a class="btn btn-sm btn-outline-secondary" href="${url(`vehicles?v=${id}`)}">${icon("truck-loading")} Încărcare 3D</a>` : "",
  ].filter(Boolean).join("");

  return `
    <header class="app-card-head">
      <h2 id="trips-detail-title">Opriri · <span class="mono">${esc(vehicle.plate)}</span></h2>
      <span class="ms-auto small text-body-secondary">${count(vehicle.orders.length, "oprire", "opriri")}</span>
    </header>
    <div class="trip-details-meta">
      <div>${esc(vehicle.type)} · ~${hours(vehicle.minutes)} la volan${way ? ` · ${count(way, "colet mic luat", "colete mici luate")} pe drum` : ""}
        ${vehicle.overKm ? ` · <span class="text-danger fw-semibold">peste ${km(plan.settings.maxRouteKm)}</span>` : ""}
      </div>
      <div class="trip-load">
        <span>${m3(vehicle.m3)} / ${m3(vehicle.capacityM3)}</span>
        ${progress(vehicle.m3 / vehicle.capacityM3, `Volum ${vehicle.plate}`)}
      </div>
      ${actions ? `<div class="trip-actions">${actions}</div>` : ""}
    </div>
    <ol class="trip-stops" role="list" aria-label="Opriri în ordinea traseului" tabindex="0" style="--trip-color:${color}">${stops}</ol>`;
}

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = {
    summary: ref("summary"), trips: ref("trips"), detail: ref("detail"), panel: ref("panel"),
    mapPanel: ref("map-panel"), mapSelection: ref("map-selection"),
  };
  const desktop = window.matchMedia("(min-width: 992px)");
  let selected = null;
  let showMap = false;
  let map = null;

  function drawMap(focus = false) {
    const plan = getPlan();
    if (els.mapPanel.hidden || !plan) return;

    if (!map) {
      map = createRoutesMap(ref("map"), {
        popup: (order) => assignPopup(order, getPlan(), map.colorOf),
        keepPopupInView: true,
        onPopupClick(event) {
          const button = event.target.closest("[data-move]");
          if (!button) return;
          const { order, move } = button.dataset;
          map.map.closePopup();
          moveOrder(order, move || null)
            .then((updated) => {
              const item = updated.orders.find((entry) => entry.id === order);
              const vehicle = updated.vehicles.find((entry) => entry.id === item?.vehicleId);
              toast(vehicle ? `${order} → ${vehicle.plate}, oprirea ${item.stop}` : `${order} → ${METHODS[item?.method]?.one ?? "propunerea automată"}`);
            })
            .catch((error) => toast(error.message, "danger"));
        },
      });
      page.cleanup(() => map.destroy());
    }

    map.update(plan, selected);
    if (focus) map.focus(selected);
  }

  function updateView() {
    els.panel.hidden = !desktop.matches && showMap;
    els.mapPanel.hidden = !desktop.matches && !showMap;
    for (const button of root.querySelectorAll("[data-view]")) {
      const active = (button.dataset.view === "map") === showMap;
      button.classList.toggle("active", active);
      button.setAttribute("aria-pressed", active);
    }
  }

  function showDetails(plan) {
    const index = plan.vehicles.findIndex((vehicle) => vehicle.id === selected);
    const vehicle = plan.vehicles[index];
    els.detail.hidden = !vehicle;
    els.detail.innerHTML = vehicle ? details(vehicle, routeColor(index), plan) : "";
    els.mapSelection.hidden = !vehicle;
    els.mapSelection.textContent = vehicle?.plate ?? "";
  }

  function render() {
    const plan = getPlan();
    if (!plan) {
      els.summary.querySelector("[role=status]").textContent = "Planul nu s-a putut încărca.";
      return;
    }

    const active = plan.vehicles.filter((vehicle) => vehicle.orders.length);
    if (!active.some((vehicle) => vehicle.id === selected)) selected = null;

    const focusedVehicle = els.trips.contains(document.activeElement) ? document.activeElement.dataset.vehicle : null;
    const idleOpen = els.trips.querySelector(".trips-idle-group")?.open;
    const idle = plan.vehicles.filter((vehicle) => !vehicle.orders.length);
    const routes = plan.vehicles.map((vehicle, index) =>
      vehicle.orders.length ? vehicleRow(vehicle, routeColor(index), selected) : "").join("");
    els.summary.innerHTML = summary(plan, active);
    els.trips.innerHTML = `
      ${routes ? `<ul class="trips-routes" aria-label="Vehicule cu cursă">${routes}</ul>` : '<p class="trips-empty">Nu sunt curse planificate pentru azi.</p>'}
      ${idle.length ? `<details class="trips-idle-group"${idleOpen ? " open" : ""}>
        <summary>Fără cursă <span class="num">${num(idle.length)}</span></summary>
        <ul class="trips-idle">
          ${idle.map((vehicle) => `<li><strong class="mono">${esc(vehicle.plate)}</strong><span>${esc(vehicle.type)}</span></li>`).join("")}
        </ul>
      </details>` : ""}`;
    if (focusedVehicle) {
      els.trips.querySelector(`[data-vehicle="${CSS.escape(focusedVehicle)}"]`)?.focus({ preventScroll: true });
    }
    showDetails(plan);
    drawMap();
  }

  function selectVehicle(id) {
    const plan = getPlan();
    if (!plan) return;
    selected = selected === id ? null : id;
    for (const button of els.trips.querySelectorAll("[data-vehicle]")) {
      button.setAttribute("aria-pressed", button.dataset.vehicle === selected);
    }
    showDetails(plan);
    drawMap(true);
  }

  els.trips.addEventListener("click", (event) => {
    const vehicle = event.target.closest("[data-vehicle]");
    if (vehicle) selectVehicle(vehicle.dataset.vehicle);
  });
  root.querySelector(".trips-views").addEventListener("click", (event) => {
    const button = event.target.closest("[data-view]");
    if (!button) return;
    showMap = button.dataset.view === "map";
    updateView();
    drawMap(true);
  });
  ref("reset-map").addEventListener("click", () => selectVehicle(null));
  page.on(desktop, "change", () => {
    updateView();
    drawMap(true);
  });

  await ready;
  if (page.disposed) return;
  page.cleanup(subscribe(render));
  updateView();
  render();
}
