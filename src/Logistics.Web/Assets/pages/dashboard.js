import { api, getPlan, ready, subscribe } from "../app/store.js";
import { carrierIds, count, dayPhase, esc, hasModule, km, lei, m3, methodDot, methodOf, num, progress, url } from "../app/format.js";
import { icon } from "../app/icon.js";
import { toast } from "../app/toast.js";

// Panou principal: unde suntem în zi (indicatorii, pe un rând), apoi widgeturile.
// Widgeturile stau pe o grilă de 12 coloane, unde le-a pus administratorul (serverul le
// desenează cu CSS grid). „Aranjează panoul” încarcă GridStack doar atunci: widgeturile
// se mută de titlu, se redimensionează din colț, se ascund și se adaugă înapoi; aranjarea
// se salvează pentru toată firma (PUT api/dashboard).

// La fel ca în _components.scss (.dash-widgets): înălțimea unui rând și spațiul din jurul unui widget
const ROW_PX = 40;
const MARGIN_PX = 6;

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = {
    kpis: ref("kpis"), methods: ref("methods"), fleet: ref("fleet"), zones: ref("zones"),
    widgets: ref("widgets"), arrange: ref("arrange"), add: ref("add"), addMenu: ref("add-menu"),
  };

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
      for (const body of [els.methods, els.fleet, els.zones]) body.innerHTML = '<p class="dash-empty">Planul nu s-a putut încărca.</p>';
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
      <table class="table app-table">
        <thead><tr>
          <th scope="col">Metodă</th>
          <th scope="col" class="num">Comenzi</th>
          <th scope="col" class="num d-none d-sm-table-cell">Colete</th>
          <th scope="col" class="num d-none d-sm-table-cell">Volum</th>
          <th scope="col" class="num">Cost estimat</th>
        </tr></thead>
        <tbody>${methods.map(methodRow).join("")}</tbody>
      </table>`;

    els.fleet.innerHTML = plan.vehicles.length
      ? plan.vehicles.map((vehicle) => {
        const plate = esc(vehicle.plate);
        const ratio = vehicle.capacityM3 ? vehicle.m3 / vehicle.capacityM3 : 0;
        const link = `${url("vehicles")}?v=${encodeURIComponent(vehicle.id)}`;
        return `
          <div class="fleet-row">
            ${hasModule("fleet") ? `<a href="${esc(link)}" class="fw-semibold">${plate}</a>` : `<strong>${plate}</strong>`}
            ${progress(ratio, `Volum ${vehicle.plate}`)}
            <span class="fleet-metrics text-body-secondary">${num(ratio * 100)}% volum · ${count(vehicle.orders.length, "oprire", "opriri")} · ${km(vehicle.km)}</span>
          </div>`;
      }).join("")
      : '<p class="dash-empty">Flota nu are vehicule.</p>';

    const short = { flota: "Flotă", neplanificat: "Nepl." };
    els.zones.innerHTML = `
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
      </table>`;
  }

  if (els.arrange) arranging(root, page, els);

  await ready;
  if (page.disposed) return;
  page.cleanup(subscribe(render));
  page.every(30_000, renderClock);
  render();
}

// ---------- Aranjarea (doar administratorul) ----------

function arranging(root, page, els) {
  const start = root.querySelector('[data-action="arrange"]');
  const widgets = () => [...els.widgets.querySelectorAll(":scope > .dash-widget")];
  const widgetOf = (id) => els.widgets.querySelector(`:scope > [data-widget="${CSS.escape(id)}"]`);
  const defaults = JSON.parse(els.widgets.dataset.default);
  let grid = null;
  let before = null;
  let dirty = false;
  let saving = false;

  /** Aranjarea de pe ecran: [{id, x, y, w, h}] pentru widgeturile de pe panou. */
  function current() {
    return widgets().filter((el) => !el.hidden).map((el) => {
      const node = el.gridstackNode;
      const at = (name) => Number(el.getAttribute(`gs-${name}`));
      return node
        ? { id: el.dataset.widget, x: node.x, y: node.y, w: node.w, h: node.h }
        : { id: el.dataset.widget, x: at("x"), y: at("y"), w: at("w"), h: at("h") };
    });
  }

  /** Așază widgeturile ca pe server (CSS grid), în ordinea citirii; cele care lipsesc din aranjare se ascund. */
  function place(layout) {
    const byId = new Map(layout.map((widget) => [widget.id, widget]));
    for (const el of widgets()) {
      const widget = byId.get(el.dataset.widget);
      el.removeAttribute("style");
      el.className = widget ? "dash-widget grid-stack-item" : "dash-widget";
      el.hidden = !widget;
      if (widget) {
        for (const name of ["x", "y", "w", "h"]) el.setAttribute(`gs-${name}`, widget[name]);
        el.style.gridArea = `${widget.y + 1} / ${widget.x + 1} / span ${widget.h} / span ${widget.w}`;
      } else {
        el.removeAttribute("gs-x");
        el.removeAttribute("gs-y");
      }
    }
    const order = (el) => {
      const widget = byId.get(el.dataset.widget);
      return widget ? widget.y * 100 + widget.x : Infinity;
    };
    for (const el of widgets().sort((a, b) => order(a) - order(b))) els.widgets.append(el);
  }

  function renderAddMenu() {
    const hidden = widgets().filter((el) => el.hidden);
    els.add.disabled = !hidden.length;
    els.addMenu.innerHTML = hidden.map((el) =>
      `<li><button type="button" class="dropdown-item" data-show="${esc(el.dataset.widget)}">${esc(el.dataset.title)}</button></li>`).join("");
  }

  function changed() {
    dirty = true;
    renderAddMenu();
  }

  /** Deschide aranjarea; „Renunță” se întoarce la `original` (aranjarea salvată). */
  async function open(original = current()) {
    before = original;
    start.disabled = true;
    let GridStack;
    try {
      [{ GridStack }] = await Promise.all([import("gridstack"), import("gridstack/dist/gridstack.min.css")]);
    } catch (error) {
      start.disabled = false;
      toast("Aranjarea nu s-a putut deschide. Reîncarcă pagina și încearcă din nou.", "danger");
      console.error(error);
      return;
    }
    if (page.disposed) return;

    for (const el of widgets()) {
      const head = el.querySelector(".app-card-head");
      head.insertAdjacentHTML("beforeend",
        `<button type="button" class="btn btn-sm btn-outline-secondary dash-widget-hide" data-hide="${esc(el.dataset.widget)}" aria-label="Ascunde ${esc(el.dataset.title)}">${icon("x")} Ascunde</button>`);
    }
    els.widgets.classList.add("grid-stack", "is-arranging");
    grid = GridStack.init({
      column: 12,
      cellHeight: ROW_PX,
      margin: MARGIN_PX,
      handle: ".app-card-head",
      alwaysShowResizeHandle: true,
      resizable: { handles: "se" },
      animate: false,
    }, els.widgets);
    grid.on("change", () => { dirty = true; });

    start.hidden = true;
    els.arrange.hidden = false;
    renderAddMenu();
    els.arrange.querySelector('[data-action="arrange-save"]').focus();
  }

  /** Înapoi la panoul obișnuit, cu aranjarea dată. */
  function close(layout) {
    grid?.destroy(false);
    grid = null;
    els.widgets.removeAttribute("style");
    els.widgets.removeAttribute("gs-current-row");
    els.widgets.className = "dash-widgets";
    for (const button of els.widgets.querySelectorAll(".dash-widget-hide")) button.remove();
    place(layout);
    dirty = false;
    els.arrange.hidden = true;
    start.hidden = false;
    start.disabled = false;
  }

  function show(id) {
    const el = widgetOf(id);
    const size = defaults.find((widget) => widget.id === id);
    el.hidden = false;
    el.classList.add("grid-stack-item");
    el.removeAttribute("style");
    el.setAttribute("gs-w", size.w);
    el.setAttribute("gs-h", size.h);
    els.widgets.append(el);
    grid.makeWidget(el, { autoPosition: true });
    changed();
    el.querySelector(".dash-widget-hide").focus({ preventScroll: true });
    el.scrollIntoView({ block: "nearest" });
  }

  function hide(id) {
    const el = widgetOf(id);
    grid.removeWidget(el, false);
    el.removeAttribute("style");
    el.removeAttribute("gs-x");
    el.removeAttribute("gs-y");
    el.classList.remove("grid-stack-item");
    el.hidden = true;
    changed();
    els.add.focus();
  }

  async function save() {
    if (saving) return;
    saving = true;
    const button = els.arrange.querySelector('[data-action="arrange-save"]');
    button.disabled = true;
    try {
      const saved = await api("PUT", "api/dashboard", { widgets: current() });
      if (page.disposed) return;
      close(saved.widgets);
      toast("Aranjarea panoului a fost salvată pentru toți utilizatorii.");
      start.focus();
    } catch (error) {
      toast(error.message, "danger");
    } finally {
      saving = false;
      button.disabled = false;
    }
  }

  /** Pune aranjarea implicită pe grilă; se salvează doar la „Salvează”. */
  async function resetToDefaults() {
    const original = before;
    close(defaults);
    await open(original);
    dirty = true;
  }

  root.addEventListener("click", (event) => {
    const target = event.target.closest("[data-action], [data-hide], [data-show]");
    if (!target || !root.contains(target)) return;
    if (target.dataset.hide) hide(target.dataset.hide);
    else if (target.dataset.show) show(target.dataset.show);
    else if (target.dataset.action === "arrange") open();
    else if (!grid) return; // GridStack încă se încarcă
    else if (target.dataset.action === "arrange-save") save();
    else if (target.dataset.action === "arrange-default") resetToDefaults();
    else if (target.dataset.action === "arrange-cancel") {
      close(before);
      start.focus();
    }
  });
  page.guard(() => (grid && dirty ? "Aranjarea panoului nu e salvată. Pleci fără să o salvezi?" : null));
  page.cleanup(() => grid?.destroy(false));
}
