import { getPlan, ready, subscribe } from "../tms/store.js";
import { createRoutesMap } from "../tms/routes-map.js";
import { METHODS, count, esc, kg, km, lei, methodBadge, methodDot, num, phasePill, progress, url } from "../tms/format.js";

// Curse: harta cu drumul fiecărei mașini Renania și unde trebuie să ajungă toate coletele.

export async function mount(root) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = { summary: ref("summary"), trips: ref("trips") };

  let selected = null;
  const roadKm = new Map(); // km pe drumul real (OSRM), pe mașină

  const popup = (o) => `
    <div class="map-popup">
      <div class="order-card-top"><span class="order-id">${o.id}</span> ${methodBadge(o.method)}</div>
      <div class="order-client">${esc(o.client)}</div>
      <div class="order-meta">${esc(o.city)}, ${o.county} · ${count(o.parcels, "colet", "colete")} · ${kg(o.kg)}</div>
      <div class="order-meta">${esc(o.reason)}</div>
    </div>`;

  const map = createRoutesMap(ref("map"), {
    popup,
    onRoadKm(vehicleId, value) {
      roadKm.set(vehicleId, value);
      const el = root.querySelector(`[data-road="${vehicleId}"]`);
      if (el) el.outerHTML = roadText(vehicleId);
    },
  });

  // Km pe drumul real (de la OSRM); roșu dacă trece de limita pe zi
  function roadText(vehicleId) {
    const value = roadKm.get(vehicleId);
    if (!value) return `<span data-road="${vehicleId}">estimat</span>`;
    const max = getPlan()?.settings.maxRouteKm ?? Infinity;
    return value > max
      ? `<span data-road="${vehicleId}" class="text-danger fw-semibold" title="Estimarea e mai mică decât drumul real">pe drum ${km(Math.round(value))}, peste ${km(max)}</span>`
      : `<span data-road="${vehicleId}">pe drum ${km(Math.round(value))}</span>`;
  }

  function tripCard(v, plan) {
    const color = map.colorOf(v.id);
    const way = v.orders.filter((o) => o.onTheWay).length;

    if (!v.orders.length) {
      return `
        <article class="trip-card is-empty" style="--trip-color:${color}">
          <header class="trip-head"><span class="trip-swatch"></span><strong>${esc(v.plate)}</strong><span class="trip-dest">fără cursă azi</span></header>
        </article>`;
    }

    return `
      <article class="trip-card${selected === v.id ? " is-active" : ""}" data-vehicle="${v.id}" style="--trip-color:${color}">
        <header class="trip-head">
          <span class="trip-swatch"></span>
          <strong>${esc(v.plate)}</strong>
          <span class="trip-dest">→ ${esc(v.destination)}</span>
          <span class="trip-km">${km(v.km)}</span>
        </header>
        <div class="trip-meta">
          ${esc(v.type)} · ${count(v.orders.length, "oprire", "opriri")}${way ? ` · ${count(way, "colet mic luat", "colete mici luate")} pe drum` : ""}
          · ${roadText(v.id)}
          ${v.overKm ? ` · <span class="text-danger">peste ${km(plan.settings.maxRouteKm)}</span>` : ""}
        </div>
        <div class="trip-load">
          <span>${kg(v.kg)} / ${kg(v.payload)}</span>
          ${progress(v.kg / v.payload, `Greutate ${v.plate}`)}
        </div>
        <ol class="trip-stops">
          ${v.orders
            .map(
              (o) => `
                <li>
                  <span class="trip-stop-num">${o.stop}</span>
                  <div class="trip-stop-info">
                    <div><strong>${esc(o.city)}</strong> <span class="text-body-secondary">· ${o.id}</span>${o.onTheWay ? ` <span class="order-tag is-way">pe drum +${o.detour} km</span>` : ""}${o.big ? ' <span class="order-tag is-big">mare</span>' : ""}</div>
                    <div class="trip-stop-meta">${esc(o.client)} · ${count(o.parcels, "colet", "colete")} · ${kg(o.kg)}</div>
                  </div>
                </li>`,
            )
            .join("")}
        </ol>
        <a class="trip-link" href="${url("vehicule")}?v=${v.id}">Încărcare 3D</a>
      </article>`;
  }

  function render() {
    const plan = getPlan();
    if (!plan) return;

    const active = plan.vehicles.filter((v) => v.orders.length);
    const totalKm = active.reduce((t, v) => t + v.km, 0);
    const couriers = ["innoship", "curier", "neplanificat"]
      .map((m) => `<span class="d-inline-flex align-items-center gap-1">${methodDot(m)} ${METHODS[m].label}: <strong>${plan.totals[m].count}</strong></span>`)
      .join("");

    els.summary.innerHTML = `
      <div class="d-flex align-items-center gap-2 flex-wrap">${phasePill(plan.settings)}</div>
      <div class="trips-kpi">
        <div><strong>${num(active.length)}</strong> ${active.length === 1 ? "cursă" : "curse"} Renania · ${km(totalKm)} estimat</div>
        <div><strong>${num(plan.onTheWay.count)}</strong> colete mici luate pe drum · ~${lei(plan.onTheWay.saved)} economisiți la curier</div>
      </div>
      <div class="trips-couriers">${couriers}</div>
      ${plan.totals.neplanificat.count ? `<a class="small" href="${url("planificare")}">Rezolvă neplanificatele în Planificare →</a>` : ""}`;

    els.trips.innerHTML = plan.vehicles.map((v) => tripCard(v, plan)).join("");
    map.update(plan);
  }

  els.trips.addEventListener("click", (e) => {
    if (e.target.closest("a")) return;
    const card = e.target.closest("[data-vehicle]");
    if (!card) return;
    selected = selected === card.dataset.vehicle ? null : card.dataset.vehicle;
    els.trips.querySelectorAll("[data-vehicle]").forEach((c) => c.classList.toggle("is-active", c.dataset.vehicle === selected));
    map.setHighlight(selected);
    map.focus(selected);
  });

  await ready;
  subscribe(render);
  setInterval(() => {
    const pill = els.summary.querySelector(".phase-pill");
    if (pill && getPlan()) pill.outerHTML = phasePill(getPlan().settings);
  }, 30_000);
  render();
}
