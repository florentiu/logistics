import { confirmedPlan, getPlan, moveOrder, ready, subscribe } from "../app/store.js";
import { assignPopup, createRoutesMap, routeColor } from "../app/routes-map.js";
import { icon } from "../app/icon.js";
import { delegate, refs } from "../app/dom.js";
import { toast } from "../app/toast.js";
import { count, dayText, km, loadingUrl, m3, METHODS, num, progress, url } from "../app/format.js";
import { html, setHtml } from "../app/html.js";

const hours = (minutes) => {
  const rounded = Math.round(minutes);
  const h = Math.floor(rounded / 60);
  const m = rounded % 60;
  return h ? `${h} h ${String(m).padStart(2, "0")} min` : `${m} min`;
};

function vehicleRow(vehicle, color, selected) {
  return html`
    <li>
      <button type="button" class="trip-row" data-vehicle="${vehicle.id}" aria-controls="trips-details"
          aria-pressed="${selected === vehicle.id}" style="--trip-color:${color}">
        <span class="trip-swatch" aria-hidden="true"></span>
        <span class="trip-row-main">
          <strong class="mono">${vehicle.plate}</strong>
          <span>${vehicle.destination} · ${count(vehicle.orders.length, "oprire", "opriri")}</span>
        </span>
        <span class="trip-row-km num${vehicle.overKm ? " text-danger" : ""}">${km(vehicle.km)}</span>
        ${icon("chevron-right")}
      </button>
    </li>`;
}

function details(vehicle, color, plan, live) {
  const way = vehicle.orders.filter((order) => order.onTheWay).length;
  const stops = vehicle.orders.map((order) => html`
    <li>
      <span class="trip-stop-num">${order.stop}</span>
      <div class="trip-stop-info">
        <div><strong>${order.city}</strong> <span class="trip-stop-code mono">${order.id}</span></div>
        <div class="trip-stop-meta">${order.client} · ${count(order.parcels, "colet", "colete")} · ${m3(order.m3)}</div>
        ${order.onTheWay ? html`<span class="order-tag is-way">pe drum${order.detour > 0 ? ` +${km(order.detour)}` : ""}</span>` : ""}
        ${order.big ? html`<span class="order-tag is-big">mare</span>` : ""}
      </div>
    </li>`);
  const id = encodeURIComponent(vehicle.id);
  const actions = [
    // foile coletelor se fac din planul de azi
    ...(live ? [html`<a class="btn btn-sm btn-outline-secondary" href="${url(`labels?trip=${id}`)}">${icon("tag")} Foi colete</a>`] : []),
    // încărcarea e a planului confirmat: înainte de confirmare nu e nimic de încărcat
    ...(plan.confirmedAt
      ? [html`<a class="btn btn-sm btn-outline-secondary" href="${loadingUrl(vehicle, plan)}">${icon("truck-loading")} Încărcare 3D</a>`]
      : []),
  ];

  return html`
    <header class="app-card-head">
      <h2 id="trips-detail-title">Opriri · <span class="mono">${vehicle.plate}</span></h2>
      <span class="ms-auto small text-body-secondary">${count(vehicle.orders.length, "oprire", "opriri")}</span>
    </header>
    <div class="trip-details-meta">
      <div>${vehicle.type} · ~${hours(vehicle.minutes)} la volan${way ? ` · ${count(way, "colet mic luat", "colete mici luate")} pe drum` : ""}
        ${vehicle.overKm ? html` · <span class="text-danger fw-semibold">peste ${km(plan.settings.maxRouteKm)}</span>` : ""}
      </div>
      <div class="trip-load">
        <span>${m3(vehicle.m3)} / ${m3(vehicle.capacityM3)}</span>
        ${progress(vehicle.m3 / vehicle.capacityM3, `Volum ${vehicle.plate}`)}
      </div>
      ${actions.length ? html`<div class="trip-actions">${actions}</div>` : ""}
    </div>
    <ol class="trip-stops" role="list" aria-label="Opriri în ordinea traseului" tabindex="0" style="--trip-color:${color}">${stops}</ol>`;
}

export async function mount(root, page) {
  const els = refs(root);
  const desktop = window.matchMedia("(min-width: 992px)");
  // ?v=: mașina cerută (din căutare sau de pe Panou); fără cursă, e marcată în „Fără cursă”
  let requested = new URLSearchParams(location.search).get("v");
  // azi: planul în lucru (store.js, la zi singur); altă zi (?date=): planul ei confirmat, doar de citit
  const live = root.dataset.live !== "false";
  const day = root.dataset.day;
  const actionBar = document.getElementById("trips-actions");
  let other = null;
  let failed = false;
  const current = () => (live ? getPlan() : other);
  let selected = requested;
  let showMap = false;
  let map = null;

  function drawMap(focus = false) {
    const plan = current();
    if (els.mapPanel.hidden || !plan) return;

    if (!map) {
      map = createRoutesMap(els.map, {
        popup: (order) => assignPopup(order, current(), map.colorOf, live),
        keepPopupInView: true,
        onPopupClick: delegate({
          "[data-move]": (button) => {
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
        }),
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
    if (vehicle) setHtml(els.detail, details(vehicle, routeColor(index), plan, live));
    else els.detail.replaceChildren();
  }

  function render() {
    const plan = current();
    if (!plan) {
      setHtml(els.trips, !live && !failed
        ? html`<p class="trips-empty" role="status">Planul din ${dayText(day)} nu e confirmat. Alege altă zi.</p>`
        : html`<p class="trips-empty" role="alert">Planul nu s-a putut încărca.</p>`);
      return;
    }

    const active = plan.vehicles.filter((vehicle) => vehicle.orders.length);
    if (!active.some((vehicle) => vehicle.id === selected)) selected = null;

    const focusedVehicle = els.trips.contains(document.activeElement) ? document.activeElement.dataset.vehicle : null;
    const idle = plan.vehicles.filter((vehicle) => !vehicle.orders.length);
    const idleOpen = els.trips.querySelector(".trips-idle-group")?.open ?? idle.some((vehicle) => vehicle.id === requested);
    const routes = plan.vehicles.flatMap((vehicle, index) =>
      (vehicle.orders.length ? [vehicleRow(vehicle, routeColor(index), selected)] : []));
    setHtml(els.trips, html`
      ${routes.length ? html`<ul class="trips-routes" aria-label="Vehicule cu cursă">${routes}</ul>` : html`<p class="trips-empty">${live ? "Nu sunt curse planificate pentru azi." : `Planul din ${dayText(day)} nu are curse ale flotei.`}</p>`}
      ${idle.length ? html`<details class="trips-idle-group"${idleOpen ? html` open` : ""}>
        <summary>Fără cursă <span class="num">${num(idle.length)}</span></summary>
        <ul class="trips-idle">
          ${idle.map((vehicle) => html`<li${vehicle.id === requested ? html` aria-current="true"` : ""}><strong class="mono">${vehicle.plate}</strong><span>${vehicle.type}</span></li>`)}
        </ul>
      </details>` : ""}`);
    if (focusedVehicle) {
      els.trips.querySelector(`[data-vehicle="${CSS.escape(focusedVehicle)}"]`)?.focus({ preventScroll: true });
    }
    showDetails(plan);
    drawMap();
  }

  function selectVehicle(id) {
    const plan = current();
    if (!plan) return;
    selected = selected === id ? null : id;
    requested = null;
    els.trips.querySelector(".trips-idle [aria-current]")?.removeAttribute("aria-current");
    for (const button of els.trips.querySelectorAll("[data-vehicle]")) {
      button.setAttribute("aria-pressed", button.dataset.vehicle === selected);
    }
    // adresa ține mașina aleasă: un link copiat deschide aceeași cursă
    const address = new URL(window.location.href);
    if (selected) address.searchParams.set("v", selected);
    else address.searchParams.delete("v");
    history.replaceState(history.state, "", address);
    showDetails(plan);
    drawMap(true);
  }

  els.trips.addEventListener("click", delegate({
    "[data-vehicle]": (row) => selectVehicle(row.dataset.vehicle),
  }));
  root.querySelector(".trips-views").addEventListener("click", delegate({
    "[data-view]": (button) => {
      showMap = button.dataset.view === "map";
      updateView();
      drawMap(true);
    },
  }));
  page.on(desktop, "change", () => {
    updateView();
    drawMap(true);
  });

  // altă zi: pagina din nou, cu ?date= (navigatorul o deschide fără reîncărcare)
  page.on(actionBar, "change", (event) => {
    if (event.target.matches('input[type="date"]')) event.target.form?.requestSubmit();
  });

  await ready;
  if (page.disposed) return;
  if (live) {
    page.cleanup(subscribe(render));
  } else {
    try {
      other = await confirmedPlan(day);
    } catch (error) {
      failed = true;
      toast(error.message, "danger");
    }
    if (page.disposed) return;
    if (other) {
      const at = new Date(other.confirmedAt);
      refs(actionBar).readonly.textContent = `Confirmat pe ${at.toLocaleDateString("ro-RO", { day: "2-digit", month: "2-digit" })} la ${at.toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit" })} · doar de citit`;
    }
  }
  updateView();
  render();
  if (selected) drawMap(true); // mașina din ?v=: harta pe cursa ei
}
