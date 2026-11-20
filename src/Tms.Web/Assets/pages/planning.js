import { clearMoves, confirmPlan, getPlan, moveOrder, moveOrders, ready, subscribe } from "../tms/store.js";
import { toast } from "../tms/toast.js";
import { assignPopup, createRoutesMap } from "../tms/routes-map.js";
import {
  METHODS,
  carrierIds,
  count,
  esc,
  hasModule,
  km,
  lei,
  m3,
  methodBadge,
  methodDot,
  methodOf,
  num,
  progress,
  url,
} from "../tms/format.js";

// Planificare: fiecare comandă de azi stă într-o coloană (metoda de transport).
// Aplicația propune singură; dispecerul mută ce trebuie (drag & drop sau meniul ⋯)
// și confirmă planul până la ora de sfârșit a planificării.

const ICON_BACK =
  '<svg class="icon" viewBox="0 0 24 24"><path d="M9 14 4 9l5-5"/><path d="M4 9h10.5a5.5 5.5 0 0 1 0 11H11"/></svg>';
const ICON_MORE =
  '<svg class="icon" viewBox="0 0 24 24"><circle cx="5" cy="12" r="1.3"/><circle cx="12" cy="12" r="1.3"/><circle cx="19" cy="12" r="1.3"/></svg>';

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = { stats: ref("stats"), board: ref("board"), map: ref("map"), confirm: ref("confirm") };

  let view = "board";
  let plan = null;

  // ---------- Afișare ----------

  function render() {
    plan = getPlan();
    const state = plan;
    renderToolbar(state);
    if (view === "board") renderBoard(state);
    else renderMap();
  }

  function renderToolbar(state) {
    const totalM3 = plan.orders.reduce((t, o) => t + o.m3, 0);
    const later = plan.tomorrow.length
      ? ` · ${count(plan.tomorrow.length, "comandă intrată", "comenzi intrate")} după ${state.settings.cutoff} → planul de mâine`
      : "";
    els.stats.innerHTML = `<strong>${count(plan.orders.length, "comandă", "comenzi")}</strong> în planul de azi · ${m3(totalM3)}${later}`;

    if (state.confirmedAt) {
      const at = new Date(state.confirmedAt).toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit" });
      els.confirm.className = "btn btn-sm btn-success";
      els.confirm.textContent = `Plan confirmat la ${at}`;
    } else {
      els.confirm.className = "btn btn-sm btn-primary";
      els.confirm.textContent = "Confirmă planul";
    }
  }

  function renderBoard(state) {
    // păstrăm poziția de scroll a coloanelor după re-randare
    const scroll = [...els.board.querySelectorAll(".board-col-body")].map((b) => b.scrollTop);
    els.board.innerHTML = Object.keys(METHODS).map((method) => column(method, state)).join(""); // neplanificat, flota, transportatorii
    els.board.querySelectorAll(".board-col-body").forEach((b, i) => {
      b.scrollTop = scroll[i] ?? 0;
    });
  }

  function column(method, state) {
    const list = plan.orders.filter((o) => o.method === method);
    const t = plan.totals[method];

    let meta = "";
    if (method === "neplanificat") meta = list.length ? "Au nevoie de decizia ta" : "";
    else if (list.length) meta = `${count(t.parcels, "colet", "colete")} · ${m3(t.m3)} · ~${lei(t.cost)}`;

    let body;
    if (method === "flota") {
      body = plan.vehicles.map((v) => vehicleBlock(v, state)).join("");
    } else if (!list.length) {
      body = `<div class="board-empty">${method === "neplanificat" ? "Nicio excepție. Toate comenzile au transport." : "Nicio comandă."}</div>`;
    } else if (method === "neplanificat") {
      body = list.map((o) => card(o, state, true)).join("");
    } else {
      body = groupByZone(list)
        .map(
          ([zone, items]) => `
            <div class="board-group-head"><span>${esc(plan.zones[zone] ?? zone)}</span><span>${items.length} · ${m3(items.reduce((s, o) => s + o.m3, 0))}</span></div>
            ${items.map((o) => card(o, state)).join("")}`,
        )
        .join("");
    }

    let actions = "";
    if (method === "neplanificat" && list.length) {
      actions = `<div class="board-col-actions">
             <div class="dropdown">
               <button type="button" class="btn btn-outline-secondary dropdown-toggle" data-bs-toggle="dropdown" aria-expanded="false">Toate la …</button>
               <ul class="dropdown-menu">
                 ${carrierIds().map((id) => `<li><button type="button" class="dropdown-item d-flex align-items-center gap-2" data-move-all="${id}">${methodDot(id)} ${esc(METHODS[id].one)}</button></li>`).join("")}
               </ul>
             </div>
           </div>`;
    } else if (list.length) {
      actions = `<div class="board-col-actions">
             <button type="button" class="btn btn-outline-secondary" data-move-back="${method}">${ICON_BACK} Toate → Neplanificate</button>
           </div>`;
    }

    return `
      <section class="board-col ${methodOf(method).cls}" data-drop="${method}">
        <header class="board-col-head">
          <div class="board-col-title">${methodDot(method)}<h2>${esc(methodOf(method).label)}</h2><span class="board-col-count">${list.length}</span></div>
          ${meta ? `<div class="board-col-meta">${meta}</div>` : ""}
          ${actions}
        </header>
        <div class="board-col-body">${body}</div>
      </section>`;
  }

  function groupByZone(list) {
    const groups = new Map();
    for (const o of list) {
      if (!groups.has(o.zone)) groups.set(o.zone, []);
      groups.get(o.zone).push(o);
    }
    return [...groups];
  }

  const bar = (label, ratio) => `
    <div class="bar">
      <div class="bar-label"><span>${label}</span><span>${num(ratio * 100)}%</span></div>
      ${progress(ratio, label)}
    </div>`;

  function vehicleBlock(v, state) {
    const route = v.orders.length
      ? `${count(v.orders.length, "oprire", "opriri")} · ${km(v.km)} dus-întors${v.overKm ? ` (peste ${km(state.settings.maxRouteKm)})` : ""} · ~${lei(v.cost)}`
      : "Fără comenzi";

    return `
      <div class="board-vehicle" data-drop="vehicle:${v.id}">
        <div class="board-vehicle-head">
          <strong>${esc(v.plate)}</strong>
          <span class="board-vehicle-type">${v.destination ? `→ ${esc(v.destination)}` : esc(v.type)}</span>
          ${hasModule("fleet") ? `<a href="${url("vehicles")}?v=${v.id}">Încărcare 3D</a>` : ""}
        </div>
        <div class="board-vehicle-meters">
          ${bar("Volum", v.m3 / v.capacityM3)}
        </div>
        <div class="board-vehicle-route${v.overKm ? " is-warning" : ""}">${route}</div>
        ${v.orders.length ? v.orders.map((o) => card(o, state)).join("") : '<div class="board-empty">Trage aici comenzi</div>'}
      </div>`;
  }

  // Unde stă acum comanda (aceeași formă ca valorile de mutare)
  const placeOf = (o) => (o.method === "flota" ? `vehicle:${o.vehicleId}` : o.method);

  function moveMenu(o, state) {
    const where = placeOf(o);
    const item = (value, label) =>
      `<li><button type="button" class="dropdown-item${where === value ? " active" : ""}" data-move="${value}">${label}</button></li>`;

    return `
      <div class="dropdown${o.method === "neplanificat" ? " ms-auto" : ""}">
        <button type="button" class="btn btn-sm order-menu" data-bs-toggle="dropdown" data-bs-popper-config='{"strategy":"fixed"}' aria-expanded="false" aria-label="Mută comanda ${o.id}">${ICON_MORE}</button>
        <ul class="dropdown-menu dropdown-menu-end">
          <li><h6 class="dropdown-header">Mută la</h6></li>
          ${state.fleet.map((v) => item(`vehicle:${v.id}`, `Flotă · ${esc(v.plate)}`)).join("")}
          ${carrierIds().map((id) => item(id, esc(METHODS[id].one))).join("")}
          ${item("neplanificat", "Neplanificate")}
          ${o.manual ? `<li><hr class="dropdown-divider"></li>${item("", "Revino la propunerea automată")}` : ""}
          ${hasModule("labels") ? `<li><hr class="dropdown-divider"></li><li><a class="dropdown-item" href="${url(`labels?parcel=${o.id}-01`)}">Foi colete (${o.parcels})</a></li>` : ""}
        </ul>
      </div>`;
  }

  function card(o, state, showReason = false) {
    let reason = "";
    if (o.manual) reason = '<div class="order-reason is-manual">Mutată manual</div>';
    else if (showReason) reason = `<div class="order-reason">${esc(o.reason)}</div>`;

    return `
      <article class="order-card" draggable="true" data-order="${o.id}">
        <div class="order-card-top">
          ${o.stop ? `<span class="order-stop" title="Oprirea ${o.stop}">${o.stop}</span>` : ""}
          <span class="order-id">${o.id}</span>
          <span class="order-time">${o.time}</span>
          ${o.big ? '<span class="order-tag is-big">mare</span>' : ""}
          ${o.onTheWay ? `<span class="order-tag is-way" title="${esc(o.reason)}">pe drum</span>` : ""}
          ${o.method !== "neplanificat" ? `<button type="button" class="btn btn-sm order-back ms-auto" data-move="neplanificat" title="Trimite înapoi în Neplanificate" aria-label="Trimite ${o.id} înapoi în Neplanificate">${ICON_BACK}</button>` : ""}
          ${moveMenu(o, state)}
        </div>
        <div class="order-client"><span>${esc(o.client)}</span><span class="order-qty">${count(o.parcels, "colet", "colete")} · ${m3(o.m3)}</span></div>
        <div class="order-meta">${esc(o.city)}, ${o.county} · ${km(o.km)}${o.cost ? ` · ~${lei(o.cost)}` : ""}</div>
        ${reason}
      </article>`;
  }

  // ---------- Harta ----------

  let routesMap = null;

  function renderMap() {
    routesMap ??= createRoutesMap(els.map, {
      popup,
      onPopupClick(ev) {
        const button = ev.target.closest("[data-move]");
        if (!button) return;
        routesMap.map.closePopup();
        moveTo(button.dataset.order, button.dataset.move);
      },
    });
    routesMap.update(plan);
  }

  const popup = (o) => assignPopup(o, plan, routesMap.colorOf);

  function setView(next) {
    view = next;
    root.querySelectorAll("[data-view]").forEach((b) => b.classList.toggle("active", b.dataset.view === view));
    els.board.hidden = view !== "board";
    els.map.hidden = view !== "map";
    render();
  }

  // ---------- Acțiuni ----------

  function moveTo(orderId, target) {
    const order = plan.orders.find((o) => o.id === orderId);
    if (!order) return;
    if (target === placeOf(order)) return;
    moveOrder(orderId, target || null).catch((error) => toast(error.message, "danger"));
  }

  // Serverul verifică să nu mai fie comenzi neplanificate sau mașini supraîncărcate
  async function confirm() {
    if (plan.confirmedAt) return;
    try {
      await confirmPlan();
      toast("Planul e confirmat.", "success");
    } catch (error) {
      toast(error.message, "warning");
    }
  }

  root.addEventListener("click", (e) => {
    const target = e.target.closest("[data-move], [data-move-all], [data-move-back], [data-view], [data-action]");
    if (!target || !root.contains(target)) return;

    if ("move" in target.dataset) {
      moveTo(target.closest("[data-order]")?.dataset.order ?? target.dataset.order, target.dataset.move);
    } else if (target.dataset.moveAll) {
      const ids = plan.orders.filter((o) => o.method === "neplanificat").map((o) => o.id);
      const method = target.dataset.moveAll;
      moveOrders(ids, method)
        .then(() => toast(`Am mutat ${count(ids.length, "comandă", "comenzi")} la ${methodOf(method).one}.`))
        .catch((error) => toast(error.message, "danger"));
    } else if (target.dataset.moveBack) {
      const from = target.dataset.moveBack;
      const ids = plan.orders.filter((o) => o.method === from).map((o) => o.id);
      if (!window.confirm(`Trimiți înapoi în Neplanificate ${count(ids.length, "comanda", "comenzile")} de la ${methodOf(from).label}?`)) return;
      moveOrders(ids, "neplanificat")
        .then(() => toast(`Am trimis înapoi în Neplanificate ${count(ids.length, "comandă", "comenzi")}.`))
        .catch((error) => toast(error.message, "danger"));
    } else if (target.dataset.view) {
      setView(target.dataset.view);
    } else if (target.dataset.action === "clear-moves") {
      if (!plan.movesCount) {
        toast("Nu ai nicio mutare manuală.", "primary");
        return;
      }
      clearMoves()
        .then(() => toast("Am anulat mutările. Totul e din nou după propunerea automată."))
        .catch((error) => toast(error.message, "danger"));
    } else if (target.dataset.action === "confirm") {
      confirm();
    }
  });

  // ---------- Drag & drop ----------

  let dragId = null;
  let over = null;
  const setOver = (el) => {
    if (over === el) return;
    over?.classList.remove("is-drop-target");
    over = el;
    over?.classList.add("is-drop-target");
  };

  els.board.addEventListener("dragstart", (e) => {
    const cardEl = e.target.closest?.("[data-order]");
    if (!cardEl) return;
    dragId = cardEl.dataset.order;
    e.dataTransfer.effectAllowed = "move";
    e.dataTransfer.setData("text/plain", dragId);
    requestAnimationFrame(() => cardEl.classList.add("is-dragging"));
  });

  els.board.addEventListener("dragend", (e) => {
    e.target.closest?.("[data-order]")?.classList.remove("is-dragging");
    setOver(null);
    dragId = null;
  });

  els.board.addEventListener("dragover", (e) => {
    if (!dragId) return;
    const zone = e.target.closest?.("[data-drop]");
    if (!zone) {
      setOver(null);
      return;
    }
    e.preventDefault();
    e.dataTransfer.dropEffect = "move";
    setOver(zone);
  });

  els.board.addEventListener("dragleave", (e) => {
    if (!els.board.contains(e.relatedTarget)) setOver(null);
  });

  els.board.addEventListener("drop", (e) => {
    const zone = e.target.closest?.("[data-drop]");
    if (!zone || !dragId) return;
    e.preventDefault();
    const id = dragId;
    setOver(null);
    dragId = null;
    moveTo(id, zone.dataset.drop);
  });

  await ready;
  page.cleanup(subscribe(render));
  page.every(30_000, () => renderToolbar(getPlan()));
  page.cleanup(() => routesMap?.destroy());
  render();
}
