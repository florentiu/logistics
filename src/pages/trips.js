import { getPlan, moveOrder, ready, subscribe } from "../tms/store.js";
import { assignPopup, createRoutesMap } from "../tms/routes-map.js";
import { toast } from "../tms/toast.js";
import { count, esc, hasModule, km, lei, m3, carrierIds, methodBadge, methodDot, methodOf, METHODS, num, progress, url } from "../tms/format.js";

// Curse: harta cu drumul fiecărei mașini din flotă și unde trebuie să ajungă toate coletele.

const hours = (minutes) => {
  const h = Math.floor(minutes / 60);
  const m = Math.round(minutes % 60);
  return h ? `${h} h ${String(m).padStart(2, "0")} min` : `${m} min`;
};

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = { summary: ref("summary"), trips: ref("trips") };
  let selected = null;

  // Click pe un colet de pe hartă: alegi cu ce pleacă (dubă, Platformă, Curier, Neplanificat)
  const map = createRoutesMap(ref("map"), {
    popup: (o) => assignPopup(o, getPlan(), map.colorOf),
    onPopupClick(ev) {
      const button = ev.target.closest("[data-move]");
      if (!button) return;
      const { order, move } = button.dataset;
      map.map.closePopup();
      moveOrder(order, move || null)
        .then((plan) => {
          const o = plan.orders.find((x) => x.id === order);
          const v = plan.vehicles.find((x) => x.id === o?.vehicleId);
          toast(v ? `${order} → ${v.plate}, oprirea ${o.stop}` : `${order} → ${METHODS[o?.method]?.one ?? "propunerea automată"}`);
        })
        .catch((error) => toast(error.message, "danger"));
    },
  });
  page.cleanup(() => map.destroy());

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
          <span class="trip-km${v.overKm ? " text-danger" : ""}">${km(v.km)}</span>
        </header>
        <div class="trip-meta">
          ${esc(v.type)} · ${count(v.orders.length, "oprire", "opriri")} · ~${hours(v.minutes)} la volan${way ? ` · ${count(way, "colet mic luat", "colete mici luate")} pe drum` : ""}
          ${v.overKm ? ` · <span class="text-danger fw-semibold">peste ${km(plan.settings.maxRouteKm)}</span>` : ""}
        </div>
        <div class="trip-load">
          <span>${m3(v.m3)} / ${m3(v.capacityM3)}</span>
          ${progress(v.m3 / v.capacityM3, `Volum ${v.plate}`)}
        </div>
        <ol class="trip-stops">
          ${v.orders
            .map(
              (o) => `
                <li>
                  <span class="trip-stop-num">${o.stop}</span>
                  <div class="trip-stop-info">
                    <div><strong>${esc(o.city)}</strong> <span class="text-body-secondary">· ${o.id}</span>${o.onTheWay ? ` <span class="order-tag is-way">pe drum${o.detour > 0 ? ` +${o.detour} km` : ""}</span>` : ""}${o.big ? ' <span class="order-tag is-big">mare</span>' : ""}</div>
                    <div class="trip-stop-meta">${esc(o.client)} · ${count(o.parcels, "colet", "colete")} · ${m3(o.m3)}</div>
                  </div>
                </li>`,
            )
            .join("")}
        </ol>
        <div class="trip-actions">
          ${hasModule("labels") ? `<a class="btn btn-sm btn-outline-secondary" href="${url(`labels?trip=${v.id}`)}">Foi colete</a>` : ""}
          ${hasModule("fleet") ? `<a class="trip-link" href="${url("vehicles")}?v=${v.id}">Încărcare 3D</a>` : ""}
        </div>
      </article>`;
  }

  function render() {
    const plan = getPlan();
    if (!plan) return;

    const active = plan.vehicles.filter((v) => v.orders.length);
    const totalKm = active.reduce((t, v) => t + v.km, 0);
    const couriers = [...carrierIds(), "neplanificat"]
      .map((m) => `<span class="d-inline-flex align-items-center gap-1">${methodDot(m)} ${esc(methodOf(m).label)}: <strong>${plan.totals[m]?.count ?? 0}</strong></span>`)
      .join("");

    els.summary.innerHTML = `
      <div class="trips-kpi">
        <div><strong>${num(active.length)}</strong> ${active.length === 1 ? "cursă" : "curse"} cu flota proprie · ${km(totalKm)} pe drum</div>
        <div><strong>${num(plan.onTheWay.count)}</strong> colete mici luate pe drum · ~${lei(plan.onTheWay.saved)} economisiți la curier</div>
      </div>
      <div class="trips-couriers">${couriers}</div>
      ${plan.totals.neplanificat.count ? `<a class="small" href="${url("planning")}">Rezolvă neplanificatele în Planificare →</a>` : ""}`;

    map.update(plan); // întâi harta: de la ea vin culorile dubelor
    els.trips.innerHTML = plan.vehicles.map((v) => tripCard(v, plan)).join("");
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
  page.cleanup(subscribe(render));

  render();
}
