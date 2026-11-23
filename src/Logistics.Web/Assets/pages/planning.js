import { clearMoves, confirmPlan, confirmedPlan, getPlan, moveOrder, moveOrders, ready, refresh, subscribe } from "../app/store.js";
import { toast } from "../app/toast.js";
import { visit } from "../navigator.js";
import { icon } from "../app/icon.js";
import { delegate, plainClick, refs } from "../app/dom.js";
import { actionModal } from "../app/action-modal.js";
import { html, setHtml } from "../app/html.js";
import { assignPopup, createRoutesMap } from "../app/routes-map.js";
import {
  METHODS,
  carrierIds,
  count,
  dayText,
  km,
  lei,
  loadingUrl,
  m3,
  methodDot,
  methodOf,
  num,
  progress,
  url,
} from "../app/format.js";

// Planificare: fiecare comandă de azi stă într-o coloană (metoda de transport).
// Aplicația propune singură; dispecerul mută ce trebuie (tras între coloane sau prin butonul Mută)
// și confirmă planul până la ora de sfârșit a planificării. Altă zi (?date=) arată planul ei
// confirmat, doar de citit: fără mutări și fără confirmare.

export async function mount(root, page) {
  const els = refs(root);
  const actions = document.getElementById("planning-actions");
  const buttons = refs(actions);
  const narrow = window.matchMedia("(max-width: 991.98px)");
  const scroll = new Map();
  // la un 409 (altcineva a schimbat planul între timp), planul se ia din nou
  const modal = actionModal(els.modal, page, { scrollable: true, reload: refresh });
  // azi: planul în lucru (store.js, la zi singur); altă zi: planul ei confirmat, citit o dată
  const live = root.dataset.live !== "false";
  const day = root.dataset.day;
  let other = null;
  let failed = false;
  const current = () => (live ? getPlan() : other);

  let view = "board";
  let group = null;
  let plan = null;
  let confirming = false;

  // ---------- Afișare ----------

  function render() {
    const state = current();
    if (!state) {
      if (!live && !failed) {
        setHtml(els.board, html`<p class="board-empty board-no-plan" role="status">Planul din ${dayText(day)} nu e confirmat. Alege altă zi.</p>`);
        return;
      }
      els.confirmError.textContent = "Planul nu s-a putut încărca.";
      els.confirmError.hidden = false;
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
    if (!live) {
      const at = new Date(state.confirmedAt);
      buttons.readonly.textContent = `Confirmat pe ${at.toLocaleDateString("ro-RO", { day: "2-digit", month: "2-digit" })} la ${at.toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit" })} · doar de citit`;
      return;
    }
    const blocked = !state.confirmedAt && (state.totals.neplanificat.count > 0 || state.vehicles.some((vehicle) => vehicle.overM3));
    const confirmLabel = state.confirmedAt
      ? `Plan confirmat la ${new Date(state.confirmedAt).toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit" })}`
      : confirming ? "Se confirmă…" : "Confirmă planul";
    buttons.confirm.disabled = confirming || Boolean(state.confirmedAt) || blocked;
    buttons.confirm.classList.toggle("btn-success", Boolean(state.confirmedAt));
    buttons.confirm.classList.toggle("btn-primary", !state.confirmedAt);
    buttons.confirm.setAttribute("aria-label", confirmLabel);
    buttons.confirmLabel.textContent = confirmLabel;
    buttons.clear.disabled = state.movesCount === 0;
  }

  function renderGroupPicker(state) {
    els.groupPicker.hidden = view !== "board";
    setHtml(els.group, html`${Object.keys(METHODS).map((method) =>
      html`<option value="${method}">${methodOf(method).label} · ${num(state.totals[method]?.count ?? 0)}</option>`)}`);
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
    setHtml(els.board, html`${methods.map((method) => column(method, state))}`);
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
      body = state.vehicles.length
        ? html`${state.vehicles.map((v) => vehicleBlock(v, state))}`
        : html`<p class="board-empty">Flota nu are vehicule disponibile.</p>`;
    } else if (!list.length) {
      body = html`<div class="board-empty">${method === "neplanificat" ? "Nicio excepție. Toate comenzile au transport." : "Nicio comandă."}</div>`;
    } else if (method === "neplanificat") {
      body = html`${list.map((o) => card(o, true))}`;
    } else {
      body = html`${groupByZone(list).map(([zone, items]) => html`
            <div class="board-group-head"><span>${state.zones[zone] ?? zone}</span><span>${items.length} · ${m3(items.reduce((s, o) => s + o.m3, 0))}</span></div>
            ${items.map((o) => card(o))}`)}`;
    }

    let actions = "";
    if (!live) {
      // planul confirmat al altei zile: fără mutări
    } else if (method === "neplanificat" && list.length && carrierIds().length) {
      actions = html`<div class="board-col-actions">
             <div class="dropdown">
               <button type="button" class="btn btn-outline-secondary dropdown-toggle" data-bs-toggle="dropdown" aria-expanded="false">Toate la …</button>
               <ul class="dropdown-menu">
                 ${carrierIds().map((id) => html`<li><button type="button" class="dropdown-item d-flex align-items-center gap-2" data-move-all="${id}">${methodDot(id)} ${METHODS[id].one}</button></li>`)}
               </ul>
             </div>
           </div>`;
    } else if (method !== "neplanificat" && list.length) {
      actions = html`<div class="board-col-actions">
             <button type="button" class="btn btn-outline-secondary" data-move-back="${method}">${icon("arrow-back-up")} Toate → Neplanificate</button>
           </div>`;
    }

    return html`
      <section class="board-col ${methodOf(method).cls}" data-drop="${method}">
        <header class="board-col-head">
          <div class="board-col-title">${methodDot(method)}<h2 tabindex="-1">${methodOf(method).label}</h2><span class="board-col-count">${list.length}</span></div>
          ${meta ? html`<div class="board-col-meta">${meta}</div>` : ""}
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

  const bar = (label, ratio) => html`
    <div class="bar">
      <div class="bar-label"><span>${label}</span><span>${num(ratio * 100)}%</span></div>
      ${progress(ratio, label)}
    </div>`;

  function vehicleBlock(v, state) {
    const route = v.orders.length
      ? `${count(v.orders.length, "oprire", "opriri")} · ${km(v.km)} dus-întors${v.overKm ? ` (peste ${km(state.settings.maxRouteKm)})` : ""} · ~${lei(v.cost)}`
      : "Fără comenzi";

    return html`
      <div class="board-vehicle${v.overM3 ? " is-overloaded" : ""}" data-drop="vehicle:${v.id}">
        <div class="board-vehicle-head">
          <strong>${v.plate}</strong>
          <span class="board-vehicle-type">${v.destination ? `→ ${v.destination}` : v.type}</span>
          ${state.confirmedAt ? html`<a href="${loadingUrl(v, state)}">Încărcare 3D</a>` : ""}
        </div>
        <div class="board-vehicle-meters">
          ${bar("Volum", v.m3 / v.capacityM3)}
        </div>
        ${v.overM3 ? html`<div class="board-vehicle-overload">${icon("alert-triangle")} Supraîncărcat · ${m3(v.m3)} / ${m3(v.capacityM3)}</div>` : ""}
        <div class="board-vehicle-route${v.overKm ? " is-warning" : ""}">${route}</div>
        ${v.orders.length ? v.orders.map((o) => card(o)) : html`<div class="board-empty">Nicio comandă alocată.</div>`}
      </div>`;
  }

  // Unde stă acum comanda (aceeași formă ca valorile de mutare)
  const placeOf = (o) => (o.method === "flota" ? `vehicle:${o.vehicleId}` : o.method);

  function card(o, showReason = false) {
    const reason = o.manual
      ? html`<div class="order-reason is-manual">Mutată manual</div>`
      : showReason && o.reason ? html`<div class="order-reason">${o.reason}</div>` : "";

    return html`
      <article class="order-card" draggable="${live && !narrow.matches}" data-order="${o.id}">
        <div class="order-card-top">
          <div class="order-identity">
            ${o.stop ? html`<span class="order-stop" title="Oprirea ${o.stop}">${o.stop}</span>` : ""}
            <span class="order-id">${o.id}</span>
            <span class="order-time">${o.time}</span>
            ${o.big ? html`<span class="order-tag is-big">mare</span>` : ""}
            ${o.onTheWay ? html`<span class="order-tag is-way" title="${o.reason}">pe drum</span>` : ""}
          </div>
          ${live ? html`<div class="order-actions">
            ${o.method !== "neplanificat" ? html`<button type="button" class="btn btn-sm order-back d-none d-lg-inline-flex" data-move="neplanificat" title="Trimite înapoi în Neplanificate" aria-label="Trimite ${o.id} înapoi în Neplanificate">${icon("arrow-back-up")}</button>` : ""}
            <button type="button" class="btn btn-sm btn-outline-secondary order-move" data-open-move aria-haspopup="dialog" aria-label="Mută comanda ${o.id}">Mută</button>
          </div>` : ""}
        </div>
        <div class="order-client"><span>${o.client}</span><span class="order-qty">${count(o.parcels, "colet", "colete")} · ${m3(o.m3)}</span></div>
        <div class="order-meta">${o.city}, ${o.county} · ${km(o.km)}${o.cost ? ` · ~${lei(o.cost)}` : ""}</div>
        ${reason}
      </article>`;
  }

  // ---------- Mutarea unei comenzi ----------

  function openMove(id) {
    const order = plan?.orders.find((item) => item.id === id);
    if (!order) return;
    const current = placeOf(order);
    const option = (value, label) =>
      html`<option value="${value}"${current === value ? html` selected` : ""}>${label}</option>`;
    const carriers = carrierIds();
    modal.open({
      title: `Mută comanda ${order.id}`,
      body: html`
        <p class="small text-body-secondary mb-3">${order.client} · ${order.city}, ${order.county}</p>
        <label class="form-label" for="planning-destination">Destinație</label>
        <select class="form-select" id="planning-destination" data-ref="destination" data-current="${current}">
          ${plan.fleet.length ? html`<optgroup label="Flotă proprie">${plan.fleet.map((vehicle) => option(`vehicle:${vehicle.id}`, vehicle.plate))}</optgroup>` : ""}
          ${carriers.length ? html`<optgroup label="Transportatori">${carriers.map((id) => option(id, methodOf(id).one))}</optgroup>` : ""}
          ${option("neplanificat", "Neplanificate")}
          ${order.manual ? option("", "Revino la propunerea automată") : ""}
        </select>
        <a class="small d-inline-block mt-3" data-parcel-link href="${url(`labels?parcel=${encodeURIComponent(order.id)}-01`)}">${icon("tag")} Foi colete (${num(order.parcels)})</a>`,
      submit: "Mută comanda",
      ready: false, // abia după ce alegi altă destinație
      // după mutare, tabla e redesenată: focusul pe comanda din locul nou
      from: () => orderButton(id) ?? (narrow.matches ? els.group : els.board.querySelector(".board-col h2")),
      onSubmit: () => {
        const destination = els.destination;
        const label = destination.selectedOptions[0].textContent;
        const target = destination.value;
        // planul se actualizează singur (store.js): fără pagina luată din nou
        modal.send(moveOrder(id, target || null), target ? `${id} → ${label}` : `${id} revine la propunerea automată.`, { reload: false });
      },
    });
  }

  page.on(els.modal, "change", delegate({
    '[data-ref="destination"]': (select) => modal.ready(select.value !== select.dataset.current),
  }));
  page.on(els.modal, "click", delegate({
    // spre foile coletelor: întâi se închide fereastra, apoi se navighează
    "[data-parcel-link]": (link, event) => {
      if (!plainClick(event)) return;
      event.preventDefault();
      modal.close(() => visit(link.href));
    },
  }));

  // ---------- Harta ----------

  let routesMap = null;

  function renderMap() {
    routesMap ??= createRoutesMap(els.map, {
      popup,
      keepPopupInView: true,
      onPopupClick: delegate({
        "[data-move]": (button) => {
          routesMap.map.closePopup();
          moveTo(button.dataset.order, button.dataset.move);
        },
      }),
    });
    routesMap.update(plan);
  }

  const popup = (o) => assignPopup(o, plan, routesMap.colorOf, live);

  function setView(next) {
    view = next;
    for (const button of actions.querySelectorAll("[data-view]")) {
      const active = button.dataset.view === view;
      button.classList.toggle("active", active);
      button.setAttribute("aria-pressed", active);
    }
    els.board.hidden = view !== "board";
    els.map.hidden = view !== "map";
    if (plan) render();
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
    if (!plan || buttons.confirm.disabled) return;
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

  root.addEventListener("click", delegate({
    "[data-open-move]": (button) => openMove(button.closest("[data-order]").dataset.order),
    "[data-move]": (button) => moveTo(button.closest("[data-order]")?.dataset.order ?? button.dataset.order, button.dataset.move),
    "[data-move-all]": (button) => {
      const ids = plan.orders.filter((o) => o.method === "neplanificat").map((o) => o.id);
      const method = button.dataset.moveAll;
      moveOrders(ids, method)
        .then(() => toast(`Am mutat ${count(ids.length, "comandă", "comenzi")} la ${methodOf(method).one}.`))
        .catch((error) => toast(error.message, "danger"));
    },
    "[data-move-back]": (button) => {
      const from = button.dataset.moveBack;
      const ids = plan.orders.filter((o) => o.method === from).map((o) => o.id);
      if (!window.confirm(`Trimiți înapoi în Neplanificate ${count(ids.length, "comanda", "comenzile")} de la ${methodOf(from).label}?`)) return;
      moveOrders(ids, "neplanificat")
        .then(() => toast(`Am trimis înapoi în Neplanificate ${count(ids.length, "comandă", "comenzi")}.`))
        .catch((error) => toast(error.message, "danger"));
    },
  }));

  // altă zi: pagina din nou, cu ?date= (navigatorul o deschide fără reîncărcare)
  page.on(actions, "change", (event) => {
    if (event.target.matches('input[type="date"]')) buttons.day.requestSubmit();
  });
  page.on(actions, "click", delegate({
    "[data-view]": (button) => setView(button.dataset.view),
    '[data-action="clear-moves"]': () => {
      if (!plan?.movesCount) {
        toast("Nu ai nicio mutare manuală.", "primary");
        return;
      }
      clearMoves()
        .then(() => toast("Am anulat mutările. Totul e din nou după propunerea automată."))
        .catch((error) => toast(error.message, "danger"));
    },
    '[data-action="confirm"]': () => confirm(),
  }));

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
    if (!cardEl || !live || narrow.matches) return;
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
  page.cleanup(() => routesMap?.destroy());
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
  }
  render();
}
