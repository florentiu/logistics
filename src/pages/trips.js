import { Modal } from "bootstrap";
import { getPlan, moveOrder, ready, subscribe } from "../tms/store.js";
import { assignPopup, createRoutesMap } from "../tms/routes-map.js";
import { toast } from "../tms/toast.js";
import { count, esc, http, km, lei, m3, methodBadge, methodDot, METHODS, num, phasePill, progress, url } from "../tms/format.js";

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
          <button type="button" class="btn btn-sm btn-primary" data-etransport="${v.id}">e-Transport</button>
          <a class="btn btn-sm btn-outline-secondary" href="${url(`foi-colete?cursa=${v.id}`)}">Foi colete</a>
          <a class="trip-link" href="${url("vehicule")}?v=${v.id}">Încărcare 3D</a>
        </div>
      </article>`;
  }

  function render() {
    const plan = getPlan();
    if (!plan) return;

    const active = plan.vehicles.filter((v) => v.orders.length);
    const totalKm = active.reduce((t, v) => t + v.km, 0);
    const couriers = ["platforma", "curier", "neplanificat"]
      .map((m) => `<span class="d-inline-flex align-items-center gap-1">${methodDot(m)} ${METHODS[m].label}: <strong>${plan.totals[m].count}</strong></span>`)
      .join("");

    els.summary.innerHTML = `
      <div class="d-flex align-items-center gap-2 flex-wrap">${phasePill(plan.settings)}</div>
      ${plan.distances === "estimate" ? '<div class="alert alert-warning small py-2 mb-0">Serverul de rutare nu răspunde, așa că distanțele sunt estimate. Pornește-l cu <code>docker compose up -d osrm</code>.</div>' : ""}
      <div class="trips-kpi">
        <div><strong>${num(active.length)}</strong> ${active.length === 1 ? "cursă" : "curse"} cu flota proprie · ${km(totalKm)} pe drum</div>
        <div><strong>${num(plan.onTheWay.count)}</strong> colete mici luate pe drum · ~${lei(plan.onTheWay.saved)} economisiți la curier</div>
      </div>
      <div class="trips-couriers">${couriers}</div>
      ${plan.totals.neplanificat.count ? `<a class="small" href="${url("planificare")}">Rezolvă neplanificatele în Planificare →</a>` : ""}`;

    map.update(plan); // întâi harta: de la ea vin culorile dubelor
    els.trips.innerHTML = plan.vehicles.map((v) => tripCard(v, plan)).join("");
  }

  // ---------- e-Transport ----------

  const modalEl = document.getElementById("etransport-modal");
  const modal = new Modal(modalEl);
  const etr = {
    title: modalEl.querySelector("#etransport-title"),
    body: modalEl.querySelector('[data-ref="etr-body"]'),
    footer: modalEl.querySelector('[data-ref="etr-footer"]'),
    vehicle: null,
    date: null,
  };
  const tomorrow = () => {
    const d = new Date();
    d.setDate(d.getDate() + 1);
    return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
  };

  async function openETransport(vehicleId) {
    etr.vehicle = vehicleId;
    etr.date ??= tomorrow();
    modal.show();
    await loadETransport();
  }

  async function loadETransport() {
    etr.body.innerHTML = '<div class="text-center py-5"><div class="spinner-border text-primary" role="status"><span class="visually-hidden">Se încarcă…</span></div></div>';
    etr.footer.innerHTML = "";

    let data;
    try {
      const response = await http(`etransport/${etr.vehicle}/rezumat?data=${etr.date}`, { headers: { Accept: "application/json" } });
      data = await response.json();
      if (!response.ok) throw new Error(data.error ?? "Eroare de la server.");
    } catch (error) {
      etr.body.innerHTML = `<div class="alert alert-danger mb-0">${esc(error.message)}</div>`;
      return;
    }

    const base = `etransport/${data.vehicle.id}`;
    const blocked = data.missingCompany.length > 0;
    const required = data.consignments.filter((c) => c.required).length;
    etr.title.textContent = `e-Transport · ${data.vehicle.plate} → ${data.vehicle.destination}`;

    etr.body.innerHTML = `
      <div class="etr-intro">
        <label class="etr-date">Data transportului
          <input type="date" class="form-control form-control-sm" value="${data.date}" data-ref="etr-date">
        </label>
        <p class="small text-body-secondary mb-0">
          Câte o declarație pentru fiecare livrare (partidă), adică ${count(data.consignments.length, "declarație", "declarații")} și tot atâtea coduri UIT.
          Obligatoriu peste ${num(data.limits.kg)} kg brut sau ${num(data.limits.lei)} lei fără TVA pe livrare.
          UIT-ul se cere cu cel mult 3 zile înainte de plecare, e valabil 5 zile și se dă șoferului.
        </p>
      </div>
      ${blocked ? `<div class="alert alert-warning small">Ca să generez declarațiile, completează în <a href="${url("setari")}">Setări</a>: ${esc(data.missingCompany.join(", "))}.</div>` : ""}
      ${data.planConfirmed ? "" : '<div class="alert alert-secondary small py-2">Planul de azi nu e confirmat încă. Declară după confirmare, ca să nu se mai schimbe cursa.</div>'}
      <div class="table-scroll">
        <table class="table tms-table align-middle etr-table">
          <thead>
            <tr>
              <th>Oprire</th><th>Client</th><th>Livrare</th><th class="num">Linii</th><th class="num">Brut</th><th class="num">Valoare</th><th>Declarare</th><th></th>
            </tr>
          </thead>
          <tbody>
            ${data.consignments
              .map(
                (c) => `
                  <tr>
                    <td><span class="trip-stop-num" style="--trip-color:${map.colorOf(data.vehicle.id)}">${c.stop}</span></td>
                    <td><div class="fw-semibold">${esc(c.client)}</div><div class="cell-muted">${esc(c.id)} · CUI ${esc(c.clientCui ?? "—")}</div></td>
                    <td>${esc(c.address)}</td>
                    <td class="num">${c.lines}</td>
                    <td class="num">${num(c.grossKg)} kg</td>
                    <td class="num">${num(c.valueLei)} lei</td>
                    <td>${c.required ? '<span class="badge bg-danger-subtle text-danger-emphasis">Obligatoriu</span>' : '<span class="badge bg-secondary-subtle text-secondary-emphasis">Sub prag</span>'}</td>
                    <td class="text-end">
                      ${c.valid
                        ? `<a class="btn btn-sm btn-outline-secondary" href="${url(`${base}/xml/${c.id}?data=${data.date}`)}" download>XML</a>`
                        : blocked
                          ? '<span class="cell-muted">—</span>'
                          : `<span class="text-danger small" title="${esc(c.errors.join("\n"))}">Date lipsă</span>`}
                    </td>
                  </tr>`,
              )
              .join("")}
          </tbody>
        </table>
      </div>`;

    etr.footer.innerHTML = `
      <span class="me-auto small text-body-secondary">${count(data.consignments.length, "declarație", "declarații")} · ${count(required, "obligatorie", "obligatorii")} · verificate pe schema ANAF v2</span>
      <a class="btn btn-outline-primary${blocked || !required ? " disabled" : ""}" href="${url(`${base}/zip?doar=obligatorii&data=${data.date}`)}" download>Descarcă obligatoriile (ZIP)</a>
      <a class="btn btn-primary${blocked ? " disabled" : ""}" href="${url(`${base}/zip?data=${data.date}`)}" download>Descarcă toate (ZIP)</a>`;

    etr.body.querySelector('[data-ref="etr-date"]').addEventListener("change", (e) => {
      etr.date = e.target.value || tomorrow();
      loadETransport();
    });
  }

  els.trips.addEventListener("click", (e) => {
    const etrButton = e.target.closest("[data-etransport]");
    if (etrButton) {
      openETransport(etrButton.dataset.etransport);
      return;
    }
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
  page.every(30_000, () => {
    const pill = els.summary.querySelector(".phase-pill");
    if (pill && getPlan()) pill.outerHTML = phasePill(getPlan().settings);
  });
  render();
}
