import { getPlan, ready, subscribe } from "../app/store.js";
import { carrierIds, count, dayPhase, esc, hasModule, km, lei, m3, methodDot, methodOf, num, progress, url } from "../app/format.js";
import { icon } from "../app/icon.js";

// Panou principal: unde suntem în zi, câte comenzi, cum sunt împărțite.

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = { kpis: ref("kpis"), methods: ref("methods"), fleet: ref("fleet"), zones: ref("zones") };

  function phaseKpi(settings) {
    const p = dayPhase(settings);
    const notes = {
      comenzi: `până la ${settings.cutoff} se primesc comenzile pentru planul de azi`,
      planificare: `până la ${settings.planningEnd} trebuie confirmat planul`,
    };
    return `
      <div class="kpi-label">${p.title}</div>
      <div class="kpi-value">${esc(p.left ?? p.until)}</div>
      ${notes[p.id] ? `<div class="kpi-note">${esc(notes[p.id])}</div>` : ""}`;
  }

  function renderClock() {
    const phase = ref("phase");
    const plan = getPlan();
    if (phase && plan) phase.innerHTML = phaseKpi(plan.settings);
  }

  function render() {
    const plan = getPlan();
    if (!plan) {
      els.kpis.querySelector('[role="status"]').textContent = "Planul nu s-a putut încărca.";
      return;
    }
    const methods = ["flota", ...carrierIds(), "neplanificat"];
    const totalM3 = plan.orders.reduce((t, o) => t + o.m3, 0);
    const totalParcels = plan.orders.reduce((t, o) => t + o.parcels, 0);
    const open = plan.totals.neplanificat.count;
    const confirmedAt = plan.confirmedAt
      ? new Date(plan.confirmedAt).toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit" })
      : null;

    els.kpis.innerHTML = [
      `<div class="kpi" data-ref="phase">${phaseKpi(plan.settings)}</div>`,
      `<div class="kpi">
         <div class="kpi-label">Comenzi în planul de azi</div>
         <div class="kpi-value">${num(plan.orders.length)}</div>
         <div class="kpi-note">${count(totalParcels, "colet", "colete")} · ${m3(totalM3)}${plan.tomorrow.length ? ` · ${num(plan.tomorrow.length)} pentru mâine` : ""}</div>
       </div>`,
      `<a class="kpi is-link ${open ? "is-danger" : "is-success"}" href="${url("planning")}">
         ${icon("chevron-right")}
         <div class="kpi-label">Comenzi fără transport</div>
         <div class="kpi-value">${num(open)}</div>
         <div class="kpi-note">${open ? "Vezi în Planificare" : "Toate comenzile au transport"}</div>
       </a>`,
      `<a class="kpi is-link${confirmedAt ? " is-success" : ""}" href="${url("planning")}">
         ${icon("chevron-right")}
         <div class="kpi-label">Planul de azi</div>
         <div class="kpi-value">${confirmedAt ? "Confirmat" : "Neconfirmat"}</div>
         <div class="kpi-note">${confirmedAt ? `la ${confirmedAt}` : `de confirmat până la ${esc(plan.settings.planningEnd)}`}</div>
       </a>`,
    ].join("");

    function methodRow(method) {
      const totals = plan.totals[method];
      return `
        <tr>
          <td>
            <span class="d-inline-flex align-items-center gap-2">${methodDot(method)} ${esc(methodOf(method).label)}</span>
            <span class="dash-table-detail d-sm-none">${count(totals.parcels, "colet", "colete")} · ${m3(totals.m3)}</span>
          </td>
          <td class="num">${num(totals.count)}</td>
          <td class="num d-none d-sm-table-cell">${num(totals.parcels)}</td>
          <td class="num d-none d-sm-table-cell">${m3(totals.m3)}</td>
          <td class="num dash-cost">${method === "neplanificat" ? "—" : `~${lei(totals.cost)}`}</td>
        </tr>`;
    }

    els.methods.innerHTML = `
      <header class="app-card-head"><h2 id="dash-methods-title">Pe metode de transport</h2></header>
      <div class="table-scroll" role="region" aria-label="Tabel metode de transport" tabindex="0">
        <table class="table app-table">
          <thead><tr>
            <th scope="col">Metodă</th>
            <th scope="col" class="num">Comenzi</th>
            <th scope="col" class="num d-none d-sm-table-cell">Colete</th>
            <th scope="col" class="num d-none d-sm-table-cell">Volum</th>
            <th scope="col" class="num">Cost estimat</th>
          </tr></thead>
          <tbody>${methods.map(methodRow).join("")}</tbody>
        </table>
      </div>`;
    els.methods.hidden = false;

    els.fleet.hidden = !plan.vehicles.length;
    els.fleet.innerHTML = plan.vehicles.length ? `
      <header class="app-card-head"><h2 id="dash-fleet-title">Flota proprie</h2></header>
      <div class="app-card-body">
        ${plan.vehicles.map((vehicle) => {
          const plate = esc(vehicle.plate);
          const ratio = vehicle.capacityM3 ? vehicle.m3 / vehicle.capacityM3 : 0;
          const link = `${url("vehicles")}?v=${encodeURIComponent(vehicle.id)}`;
          return `
            <div class="fleet-row">
              ${hasModule("fleet") ? `<a href="${esc(link)}" class="fw-semibold">${plate}</a>` : `<strong>${plate}</strong>`}
              ${progress(ratio, `Volum ${vehicle.plate}`)}
              <span class="fleet-metrics text-body-secondary">${num(ratio * 100)}% volum · ${count(vehicle.orders.length, "oprire", "opriri")} · ${km(vehicle.km)}</span>
            </div>`;
        }).join("")}
      </div>` : "";

    const short = { flota: "Flotă", neplanificat: "Nepl." };
    els.zones.innerHTML = `
      <header class="app-card-head"><h2 id="dash-zones-title">Pe zone</h2></header>
      <div class="table-scroll" role="region" aria-label="Tabel zone" tabindex="0">
        <table class="table app-table">
          <thead>
            <tr>
              <th scope="col">Zonă</th><th scope="col" class="num">Total</th>
              ${methods.map((method) => `<th scope="col" class="num d-none d-sm-table-cell" title="${esc(methodOf(method).label)}"><span class="d-inline-flex align-items-center gap-1">${methodDot(method)} ${esc(short[method] ?? methodOf(method).label)}</span></th>`).join("")}
            </tr>
          </thead>
          <tbody>
            ${plan.byZone.map((zone) => `
              <tr>
                <td>
                  ${esc(zone.name)}
                  ${zone.total ? `<div class="dash-zone-methods d-sm-none">${methods.filter((method) => zone[method]).map((method) =>
                    `<span>${methodDot(method)} ${esc(methodOf(method).label)} <strong>${num(zone[method])}</strong></span>`).join("")}</div>` : ""}
                </td>
                <td class="num fw-semibold">${zone.total ? num(zone.total) : "—"}</td>
                ${methods.map((method) => `<td class="num d-none d-sm-table-cell${zone[method] ? "" : " cell-muted"}">${zone[method] ? num(zone[method]) : "—"}</td>`).join("")}
              </tr>`).join("")}
          </tbody>
        </table>
      </div>`;
    els.zones.hidden = false;
  }

  await ready;
  if (page.disposed) return;
  page.cleanup(subscribe(render));
  page.every(30_000, renderClock);
  render();
}
