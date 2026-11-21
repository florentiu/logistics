import { getPlan, ready, subscribe } from "../tms/store.js";
import { carrierIds, count, dayPhase, esc, hasModule, km, lei, m3, methodDot, methodOf, num, progress, url } from "../tms/format.js";
import { icon } from "../tms/icon.js";

// Panou principal: unde suntem în zi, câte comenzi, cum sunt împărțite.

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = { kpis: ref("kpis"), methods: ref("methods"), zones: ref("zones") };

  function phaseKpi(settings) {
    const p = dayPhase(settings);
    const notes = {
      comenzi: `până la ${settings.cutoff} se primesc comenzile pentru planul de azi`,
      planificare: `până la ${settings.planningEnd} trebuie confirmat planul`,
      incheiat: `planificarea s-a încheiat la ${settings.planningEnd}`,
    };
    return `
      <div class="kpi">
        <div class="kpi-label">${p.title}</div>
        <div class="kpi-value">${p.left ?? "Gata"}</div>
        <div class="kpi-note">${notes[p.id]}</div>
      </div>`;
  }

  function render() {
    const plan = getPlan();
    const state = plan;
    const totalM3 = plan.orders.reduce((t, o) => t + o.m3, 0);
    const totalParcels = plan.orders.reduce((t, o) => t + o.parcels, 0);
    const open = plan.totals.neplanificat.count;
    const confirmedAt = state.confirmedAt
      ? new Date(state.confirmedAt).toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit" })
      : null;

    els.kpis.innerHTML = [
      phaseKpi(state.settings),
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
         <div class="kpi-note">${confirmedAt ? `la ${confirmedAt}` : `de confirmat până la ${state.settings.planningEnd}`}</div>
       </a>`,
    ].join("");

    const methodRow = (m) => {
      const t = plan.totals[m];
      return `
        <tr>
          <td><span class="d-inline-flex align-items-center gap-2">${methodDot(m)} ${esc(methodOf(m).label)}</span></td>
          <td class="num">${num(t.count)}</td>
          <td class="num">${num(t.parcels)}</td>
          <td class="num">${m3(t.m3)}</td>
          <td class="num">${m === "neplanificat" ? "—" : `~${lei(t.cost)}`}</td>
        </tr>`;
    };

    els.methods.innerHTML = `
      <header class="tms-card-head"><h2>Pe metode de transport</h2></header>
      <div class="table-scroll">
        <table class="table tms-table">
          <thead><tr><th>Metodă</th><th class="num">Comenzi</th><th class="num">Colete</th><th class="num">Volum</th><th class="num">Cost estimat</th></tr></thead>
          <tbody>${["flota", ...carrierIds(), "neplanificat"].map(methodRow).join("")}</tbody>
        </table>
      </div>
      <div class="tms-card-body border-top">
        <div class="planner-heading mb-2">Flota proprie</div>
        ${plan.vehicles
          .map(
            (v) => `
              <div class="fleet-row">
                ${hasModule("fleet") ? `<a href="${url("vehicles")}?v=${v.id}" class="fw-semibold text-decoration-none">${v.plate}</a>` : `<strong>${v.plate}</strong>`}
                ${progress(v.m3 / v.capacityM3, `Volum ${v.plate}`)}
                <span class="text-body-secondary">${num((v.m3 / v.capacityM3) * 100)}% volum · ${count(v.orders.length, "oprire", "opriri")} · ${km(v.km)}</span>
              </div>`,
          )
          .join("")}
      </div>`;

    const short = { flota: "Flotă", neplanificat: "Nepl." };
    const cols = ["flota", ...carrierIds(), "neplanificat"];
    els.zones.innerHTML = `
      <header class="tms-card-head"><h2>Pe zone</h2></header>
      <div class="table-scroll">
        <table class="table tms-table">
          <thead>
            <tr>
              <th>Zonă</th><th class="num">Total</th>
              ${cols.map((m) => `<th class="num" title="${esc(methodOf(m).label)}"><span class="d-inline-flex align-items-center gap-1">${methodDot(m)} ${esc(short[m] ?? methodOf(m).label)}</span></th>`).join("")}
            </tr>
          </thead>
          <tbody>
            ${plan.byZone
              .map(
                (z) => `
                  <tr>
                    <td>${z.name}</td>
                    <td class="num fw-semibold">${z.total || "—"}</td>
                    ${cols.map((m) => `<td class="num${z[m] ? "" : " cell-muted"}">${z[m] || "—"}</td>`).join("")}
                  </tr>`,
              )
              .join("")}
          </tbody>
        </table>
      </div>`;
  }

  await ready;
  page.cleanup(subscribe(render));
  page.every(30_000, render);
  render();
}
