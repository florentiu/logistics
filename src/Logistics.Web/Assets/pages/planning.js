import { Modal } from "bootstrap";
import { clearMoves, confirmPlan, getPlan, moveOrder, moveOrders, ready, subscribe } from "../app/store.js";
import { toast } from "../app/toast.js";
import { fitEditorViewport } from "../app/editor-viewport.js";
import { visit } from "../navigator.js";
import { icon } from "../app/icon.js";
import { assignPopup, createRoutesMap } from "../app/routes-map.js";
import {
  METHODS,
  carrierIds,
  count,
  esc,
  hasModule,
  km,
  lei,
  m3,
  methodDot,
  methodOf,
  num,
  progress,
  url,
} from "../app/format.js";

// Planificare: fiecare comandă de azi stă într-o coloană (metoda de transport).
// Aplicația propune singură; dispecerul mută ce trebuie (tras între coloane sau prin butonul Mută)
// și confirmă planul până la ora de sfârșit a planificării.

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = {
    stats: ref("stats"), board: ref("board"), map: ref("map"), confirm: ref("confirm"), clear: ref("clear"),
    checks: ref("checks"), confirmError: ref("confirm-error"), group: ref("group"), groupPicker: ref("group-picker"),
    modal: ref("modal"), form: ref("modal-form"), submit: ref("modal-submit"),
  };
  const narrow = window.matchMedia("(max-width: 991.98px)");
  const scroll = new Map();
  const modal = new Modal(els.modal);
  els.modal.querySelector(".modal-dialog").classList.add("modal-dialog-scrollable");
  fitEditorViewport(els.modal, page);
  page.cleanup(() => modal.dispose());

  let view = "board";
  let group = null;
  let plan = null;
  let confirming = false;
  let editing = null;
  let savingMove = false;

  // ---------- Afișare ----------

  function render() {
    const state = getPlan();
    if (!state) {
      els.stats.textContent = "Planul nu s-a putut încărca.";
      return;
    }

    if (plan !== state) {
      els.confirmError.textContent = "";
      els.confirmError.hidden = true;
    }
    plan = state;
    if (group === null || !Object.hasOwn(METHODS, group)) {
      if (state.totals.neplanificat.count) group = "neplanificat";
      else if (state.vehicles.some((vehicle) => vehicle.overM3)) group = "flota";
      else group = Object.keys(METHODS).find((method) => state.totals[method]?.count) ?? "neplanificat";
    }
    renderToolbar(state);
    renderGroupPicker(state);
    if (view === "board") renderBoard(state);
    else renderMap();
  }

  function renderToolbar(state) {
    const totalM3 = state.orders.reduce((total, order) => total + order.m3, 0);
    const later = state.tomorrow.length
      ? `<span>${count(state.tomorrow.length, "comandă intrată", "comenzi intrate")} după ${esc(state.settings.cutoff)} trec în planul de mâine.</span>`
      : "";
    els.stats.innerHTML = `<strong>Planul de azi</strong><span>${count(state.orders.length, "comandă", "comenzi")} · ${m3(totalM3)}</span>${later}`;

    const open = state.totals.neplanificat.count;
    const overloaded = state.vehicles.filter((vehicle) => vehicle.overM3);
    const blocked = !state.confirmedAt && (open > 0 || overloaded.length > 0);
    const previousCheck = els.checks.contains(document.activeElement) ? document.activeElement.dataset.checkGroup : null;
    els.checks.hidden = !blocked;
    els.checks.innerHTML = blocked ? `
      <span>${icon("alert-triangle")} De rezolvat înainte de confirmare</span>
      ${open ? `<button type="button" class="btn btn-sm btn-outline-secondary" data-check-group="neplanificat">${count(open, "comandă neplanificată", "comenzi neplanificate")}</button>` : ""}
      ${overloaded.length ? `<button type="button" class="btn btn-sm btn-outline-secondary" data-check-group="flota">${overloaded.length === 1 ? `${esc(overloaded[0].plate)} este supraîncărcat` : count(overloaded.length, "vehicul supraîncărcat", "vehicule supraîncărcate")}</button>` : ""}` : "";
    els.confirm.disabled = confirming || Boolean(state.confirmedAt) || blocked;
    els.confirm.classList.toggle("btn-success", Boolean(state.confirmedAt));
    els.confirm.classList.toggle("btn-primary", !state.confirmedAt);
    els.confirm.textContent = state.confirmedAt
      ? `Plan confirmat la ${new Date(state.confirmedAt).toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit" })}`
      : confirming ? "Se confirmă…" : "Confirmă planul";
    els.clear.disabled = state.movesCount === 0;
    if (previousCheck) {
      (els.checks.querySelector(`[data-check-group="${CSS.escape(previousCheck)}"]`) ?? els.confirm).focus({ preventScroll: true });
    }
  }

  function renderGroupPicker(state) {
    els.groupPicker.hidden = view !== "board";
    els.group.innerHTML = Object.keys(METHODS).map((method) => {
      const count = state.totals[method]?.count ?? 0;
      return `<option value="${esc(method)}">${esc(methodOf(method).label)} · ${num(count)}</option>`;
    }).join("");
    els.group.value = group;
  }

  function orderButton(id) {
    return els.board.querySelector(`[data-order="${CSS.escape(id)}"] [data-open-move]`);
  }

  function renderBoard(state) {
    const focusedOrder = els.board.contains(document.activeElement) ? document.activeElement.closest("[data-order]")?.dataset.order : null;
    for (const col of els.board.querySelectorAll(".board-col")) {
      scroll.set(col.dataset.drop, col.querySelector(".board-col-body").scrollTop);
    }
    const methods = narrow.matches ? [group] : Object.keys(METHODS);
    els.board.innerHTML = methods.map((method) => column(method, state)).join("");
    for (const col of els.board.querySelectorAll(".board-col")) {
      col.querySelector(".board-col-body").scrollTop = scroll.get(col.dataset.drop) ?? 0;
    }
    if (focusedOrder) (orderButton(focusedOrder) ?? els.group).focus({ preventScroll: true });
  }

  function column(method, state) {
    const list = state.orders.filter((o) => o.method === method);
    const t = state.totals[method];

    let meta = "";
    if (method === "neplanificat") meta = list.length ? "Au nevoie de decizia ta" : "";
    else if (list.length) meta = `${count(t.parcels, "colet", "colete")} · ${m3(t.m3)} · ~${lei(t.cost)}`;

    let body;
    if (method === "flota") {
      body = state.vehicles.map((v) => vehicleBlock(v, state)).join("") || '<p class="board-empty">Flota nu are vehicule disponibile.</p>';
    } else if (!list.length) {
      body = `<div class="board-empty">${method === "neplanificat" ? "Nicio excepție. Toate comenzile au transport." : "Nicio comandă."}</div>`;
    } else if (method === "neplanificat") {
      body = list.map((o) => card(o, true)).join("");
    } else {
      body = groupByZone(list)
        .map(
          ([zone, items]) => `
            <div class="board-group-head"><span>${esc(state.zones[zone] ?? zone)}</span><span>${items.length} · ${m3(items.reduce((s, o) => s + o.m3, 0))}</span></div>
            ${items.map((o) => card(o)).join("")}`,
        )
        .join("");
    }

    let actions = "";
    if (method === "neplanificat" && list.length && carrierIds().length) {
      actions = `<div class="board-col-actions">
             <div class="dropdown">
               <button type="button" class="btn btn-outline-secondary dropdown-toggle" data-bs-toggle="dropdown" aria-expanded="false">Toate la …</button>
               <ul class="dropdown-menu">
                 ${carrierIds().map((id) => `<li><button type="button" class="dropdown-item d-flex align-items-center gap-2" data-move-all="${id}">${methodDot(id)} ${esc(METHODS[id].one)}</button></li>`).join("")}
               </ul>
             </div>
           </div>`;
    } else if (method !== "neplanificat" && list.length) {
      actions = `<div class="board-col-actions">
             <button type="button" class="btn btn-outline-secondary" data-move-back="${method}">${icon("arrow-back-up")} Toate → Neplanificate</button>
           </div>`;
    }

    return `
      <section class="board-col ${methodOf(method).cls}" data-drop="${esc(method)}">
        <header class="board-col-head">
          <div class="board-col-title">${methodDot(method)}<h2 tabindex="-1">${esc(methodOf(method).label)}</h2><span class="board-col-count">${list.length}</span></div>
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
      <div class="board-vehicle${v.overM3 ? " is-overloaded" : ""}" data-drop="vehicle:${esc(v.id)}" tabindex="-1">
        <div class="board-vehicle-head">
          <strong>${esc(v.plate)}</strong>
          <span class="board-vehicle-type">${v.destination ? `→ ${esc(v.destination)}` : esc(v.type)}</span>
          ${hasModule("fleet") ? `<a href="${url("vehicles")}?v=${encodeURIComponent(v.id)}">Încărcare 3D</a>` : ""}
        </div>
        <div class="board-vehicle-meters">
          ${bar("Volum", v.m3 / v.capacityM3)}
        </div>
        ${v.overM3 ? `<div class="board-vehicle-overload">${icon("alert-triangle")} Supraîncărcat · ${m3(v.m3)} / ${m3(v.capacityM3)}</div>` : ""}
        <div class="board-vehicle-route${v.overKm ? " is-warning" : ""}">${route}</div>
        ${v.orders.length ? v.orders.map((o) => card(o)).join("") : '<div class="board-empty">Nicio comandă alocată.</div>'}
      </div>`;
  }

  // Unde stă acum comanda (aceeași formă ca valorile de mutare)
  const placeOf = (o) => (o.method === "flota" ? `vehicle:${o.vehicleId}` : o.method);

  function card(o, showReason = false) {
    const reason = o.manual
      ? '<div class="order-reason is-manual">Mutată manual</div>'
      : showReason && o.reason ? `<div class="order-reason">${esc(o.reason)}</div>` : "";

    return `
      <article class="order-card" draggable="${!narrow.matches}" data-order="${esc(o.id)}">
        <div class="order-card-top">
          <div class="order-identity">
            ${o.stop ? `<span class="order-stop" title="Oprirea ${o.stop}">${o.stop}</span>` : ""}
            <span class="order-id">${esc(o.id)}</span>
            <span class="order-time">${esc(o.time)}</span>
            ${o.big ? '<span class="order-tag is-big">mare</span>' : ""}
            ${o.onTheWay ? `<span class="order-tag is-way" title="${esc(o.reason)}">pe drum</span>` : ""}
          </div>
          <div class="order-actions">
            ${o.method !== "neplanificat" ? `<button type="button" class="btn btn-sm order-back d-none d-lg-inline-flex" data-move="neplanificat" title="Trimite înapoi în Neplanificate" aria-label="Trimite ${esc(o.id)} înapoi în Neplanificate">${icon("arrow-back-up")}</button>` : ""}
            <button type="button" class="btn btn-sm btn-outline-secondary order-move" data-open-move aria-haspopup="dialog" aria-label="Mută comanda ${esc(o.id)}">Mută</button>
          </div>
        </div>
        <div class="order-client"><span>${esc(o.client)}</span><span class="order-qty">${count(o.parcels, "colet", "colete")} · ${m3(o.m3)}</span></div>
        <div class="order-meta">${esc(o.city)}, ${esc(o.county)} · ${km(o.km)}${o.cost ? ` · ~${lei(o.cost)}` : ""}</div>
        ${reason}
      </article>`;
  }

  // ---------- Mutarea unei comenzi ----------

  function openMove(id) {
    const order = plan?.orders.find((item) => item.id === id);
    if (!order) return;
    const current = placeOf(order);
    const option = (value, label) =>
      `<option value="${esc(value)}"${current === value ? " selected" : ""}>${esc(label)}</option>`;
    const carriers = carrierIds();
    ref("modal-title").textContent = `Mută comanda ${order.id}`;
    ref("modal-body").innerHTML = `
      <p class="small text-body-secondary mb-3">${esc(order.client)} · ${esc(order.city)}, ${esc(order.county)}</p>
      <label class="form-label" for="planning-destination">Destinație</label>
      <select class="form-select" id="planning-destination" data-ref="destination">
        ${plan.fleet.length ? `<optgroup label="Flotă proprie">${plan.fleet.map((vehicle) => option(`vehicle:${vehicle.id}`, vehicle.plate)).join("")}</optgroup>` : ""}
        ${carriers.length ? `<optgroup label="Transportatori">${carriers.map((id) => option(id, methodOf(id).one)).join("")}</optgroup>` : ""}
        ${option("neplanificat", "Neplanificate")}
        ${order.manual ? option("", "Revino la propunerea automată") : ""}
      </select>
      ${hasModule("labels") ? `<a class="small d-inline-block mt-3" data-parcel-link href="${url(`labels?parcel=${encodeURIComponent(order.id)}-01`)}">${icon("tag")} Foi colete (${num(order.parcels)})</a>` : ""}
      <p class="alert alert-danger mt-3 mb-0" role="alert" data-ref="move-error" hidden></p>`;
    els.submit.textContent = "Mută comanda";
    els.submit.disabled = true;
    editing = { id, current };
    modal.show();
  }

  page.on(els.modal, "shown.bs.modal", () => ref("destination")?.focus());
  page.on(els.modal, "hide.bs.modal", (event) => {
    if (savingMove) event.preventDefault();
  });
  page.on(els.modal, "hidden.bs.modal", () => {
    const button = editing && orderButton(editing.id);
    editing = null;
    (button ?? (narrow.matches ? els.group : els.board.querySelector(".board-col h2")))?.focus({ preventScroll: true });
  });
  page.on(els.modal, "change", (event) => {
    if (event.target !== ref("destination") || !editing) return;
    ref("move-error").hidden = true;
    els.submit.disabled = event.target.value === editing.current;
  });
  page.on(els.modal, "click", (event) => {
    const link = event.target.closest("[data-parcel-link]");
    if (!link || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
    event.preventDefault();
    if (savingMove) return;
    els.modal.addEventListener("hidden.bs.modal", () => visit(link.href), { once: true });
    modal.hide();
  });
  page.on(els.form, "submit", async (event) => {
    event.preventDefault();
    if (!editing || els.submit.disabled) return;
    const destination = ref("destination");
    const feedback = ref("move-error");
    const { id } = editing;
    const label = destination.selectedOptions[0].textContent;
    const target = destination.value;
    savingMove = true;
    destination.disabled = true;
    els.submit.disabled = true;
    feedback.hidden = true;
    try {
      await moveOrder(id, target || null);
      toast(target ? `${id} → ${label}` : `${id} revine la propunerea automată.`);
      savingMove = false;
      if (!page.disposed) modal.hide();
    } catch (error) {
      savingMove = false;
      feedback.textContent = error.message;
      feedback.hidden = false;
      destination.disabled = false;
      els.submit.disabled = false;
    }
  });

  // ---------- Harta ----------

  let routesMap = null;

  function renderMap() {
    routesMap ??= createRoutesMap(els.map, {
      popup,
      keepPopupInView: true,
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
    for (const button of root.querySelectorAll("[data-view]")) {
      const active = button.dataset.view === view;
      button.classList.toggle("active", active);
      button.setAttribute("aria-pressed", active);
    }
    els.board.hidden = view !== "board";
    els.map.hidden = view !== "map";
    render();
  }

  function showGroup(method) {
    group = method;
    setView("board");
    const column = els.board.querySelector(`.board-col[data-drop="${CSS.escape(method)}"]`);
    const target = column?.querySelector(".is-overloaded") ?? column?.querySelector("h2");
    target?.focus();
  }

  page.on(els.group, "change", () => {
    group = els.group.value;
    if (plan) renderBoard(plan);
  });
  page.on(narrow, "change", () => {
    if (view === "board" && plan) renderBoard(plan);
  });

  // ---------- Acțiuni ----------

  function moveTo(orderId, target) {
    const order = plan.orders.find((o) => o.id === orderId);
    if (!order) return;
    if (target === placeOf(order)) return;
    moveOrder(orderId, target || null).catch((error) => toast(error.message, "danger"));
  }

  // Serverul verifică să nu mai fie comenzi neplanificate sau mașini supraîncărcate
  async function confirm() {
    if (!plan || els.confirm.disabled) return;
    confirming = true;
    els.confirmError.textContent = "";
    els.confirmError.hidden = true;
    renderToolbar(plan);
    try {
      await confirmPlan();
      toast("Planul e confirmat.", "success");
    } catch (error) {
      els.confirmError.textContent = error.message;
      els.confirmError.hidden = false;
    } finally {
      confirming = false;
      if (!page.disposed) renderToolbar(plan);
    }
  }

  root.addEventListener("click", (e) => {
    const target = e.target.closest("[data-move], [data-move-all], [data-move-back], [data-open-move], [data-check-group], [data-view], [data-action]");
    if (!target || !root.contains(target)) return;

    if ("openMove" in target.dataset) {
      openMove(target.closest("[data-order]").dataset.order);
    } else if (target.dataset.checkGroup) {
      showGroup(target.dataset.checkGroup);
    } else if ("move" in target.dataset) {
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
    if (!cardEl || narrow.matches) return;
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
  if (page.disposed) return;
  page.cleanup(subscribe(render));
  page.cleanup(() => routesMap?.destroy());
  render();
}
