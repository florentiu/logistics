import { onTop, packBest, problem, restingHeight, snap } from "../app/packing.js";
import { balance, centred } from "../app/balance.js";
import { api } from "../app/store.js";
import { count, num, stopColor, url } from "../app/format.js";
import { delegate, refs } from "../app/dom.js";
import { html, raw, setHtml } from "../app/html.js";
import { actionModal } from "../app/action-modal.js";
import { toast } from "../app/toast.js";
import { visit } from "../navigator.js";
import { createPlanView } from "../three/load-plan-view.js";

// Simulări încărcare (Views/LoadPlans). Lista: o simulare nouă se face și se deschide. Editorul:
// spațiul și marfa în stânga; în dreapta, așezarea automată (app/packing.js, packBest) și mutarea
// de mână în 3D (three/load-plan-view.js), cu echilibrul după Codul CTU (app/balance.js). Fiecare
// schimbare se salvează singură, peste versiunea văzută (409: altcineva a salvat între timp).
//
// Marfa se încarcă întâi cea mai grea (Codul CTU: marfa grea jos), iar o încărcătură parțială se
// mută spre uși până are centrul de greutate la mijloc. O schimbare a mărfii sau a spațiului face
// așezarea din nou; mutările de mână se păstrează până atunci.

const SNAP = 50; // mm: cât de aproape de un perete sau de un vecin se lipește bucata trasă
const SAVE_AFTER = 800; // ms de liniște după ultima schimbare, până la salvare
const ARRANGE_AFTER = 300; // ms după ultima tastă în marfă, până la așezarea din nou

const KIND = { pallet: "Palet", box: "Cutie" };
const PALLETS = { "1200:800": "Palet EUR", "1200:1000": "Palet industrial", "1100:1100": "Palet Asia", "1219:1016": "Palet America" };
const time = (iso) => new Date(iso).toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit", timeZone: "Europe/Bucharest" });
const metres = (mm) => num(mm / 1000, 2);
const CTU = "Codul CTU, anexa 7: la container, centrul de greutate al mărfii stă în banda din mijloc, lată de 5% din lungime "
  + "(±2,5%, verde pe podea); până la 10% (galben) doar cu spreadere care compensează. La camion, limitele sunt în diagrama lui.";

export function mount(root, page) {
  const els = refs(root);
  if (els.createForm) creating(els.createForm);
  if (root.dataset.plan) editor(root, page);
}

/** Numele și spațiul: simularea nouă se face, apoi se deschide editorul ei. */
function creating(form) {
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const button = form.querySelector('[type="submit"]');
    const data = new FormData(form);
    button.disabled = true;
    try {
      const { plan } = await api("POST", "api/load-plans", { name: data.get("name"), space: data.get("space") });
      visit(url(`load-plans/${plan.id}`));
    } catch (error) {
      toast(error.message, "danger");
      button.disabled = false;
    }
  });
}

function editor(root, page) {
  const els = refs(root);
  const actions = refs(root, "data-action");
  const titleBar = document.getElementById("loadplan-actions"); // în bara titlului, în afara paginii
  const saveState = titleBar.querySelector('[data-ref="save-state"]');
  const { plan: loaded, spaces } = JSON.parse(els.editor.textContent);
  const standard = (key) => spaces.find((space) => space.key === key);
  const draft = { name: loaded.name, space: structuredClone(loaded.space), goods: structuredClone(loaded.goods) };
  let saved = loaded; // ce e pe server: id-ul și versiunea peste care se salvează
  let layout = { placed: [], rejected: [] };
  let history = []; // așezările dinaintea mutărilor de mână, pentru „Anulează”
  let selected = null;
  let drag = null; // { index, original, candidate, problem } sau { index, original, blocked }
  let view = null;

  // --- marfa: bucățile din ea și unde stau ---

  const ready = (goods) => [goods.length, goods.width, goods.height].every((side) => side >= 1) && goods.weight > 0 && goods.quantity >= 1;
  const spaceReady = () => [draft.space.length, draft.space.width, draft.space.height].every((side) => side >= 1);

  /** Bucățile mărfii gata de așezat, fiecare cu marfa ei (goods), în ordinea din listă. */
  const units = () => draft.goods.filter(ready).flatMap((goods) => Array.from({ length: goods.quantity }, (_, index) => ({
    goods: goods.id, kind: goods.kind, index, l: goods.length, w: goods.width, h: goods.height, kg: goods.weight, stackable: goods.stackable,
  })));

  /** Spațiul, în forma din packing.js. */
  const packingSpace = () => {
    const { length, width, height, door, payload, kind } = draft.space;
    return { l: length, w: width, h: height, door: door ? { w: door.width, h: door.height } : null, payload: payload ?? null, kind };
  };

  /**
   * Așezarea automată: întâi marfa cea mai grea (jos), apoi cea mai ușoară; la urmă, toată spre uși,
   * cât să aibă centrul de greutate la mijlocul lungimii (Codul CTU), dacă rămâne loc.
   */
  function arrange() {
    const all = units().sort((a, b) => b.kg - a.kg);
    if (!spaceReady()) {
      layout = { placed: [], rejected: all.map((item) => ({ item, reason: null })) };
      return;
    }
    const space = packingSpace();
    const packed = packBest(space, all);
    layout = { ...packed, placed: centred(space, packed.placed) };
  }

  /** Așezarea salvată: fiecare poziție primește o bucată din marfa ei; ce rămâne e afară. */
  function fromPlacements(placements) {
    const free = new Map(draft.goods.map((goods) => [goods.id, []]));
    for (const unit of units()) free.get(unit.goods).push(unit);
    const placed = [];
    for (const p of placements) {
      const item = free.get(p.goods)?.shift();
      if (item) placed.push({ x: p.x, y: p.y, z: p.z, l: p.turned ? item.w : item.l, w: p.turned ? item.l : item.w, h: item.h, item });
    }
    return { placed, rejected: [...free.values()].flat().map((item) => ({ item, reason: null })) };
  }

  const placements = () => layout.placed.map((box) => ({ goods: box.item.goods, x: box.x, y: box.y, z: box.z, turned: box.l !== box.item.l }));

  // --- salvarea: după fiecare schimbare, când se face liniște ---

  let saveTimer = null;
  let saving = false;
  let again = false;
  let stopped = false; // 409 sau 404: pagina nu mai arată ce e pe server

  function state(text, tone = "") {
    saveState.textContent = text;
    saveState.className = `loadplan-save small ${tone ? `text-${tone}` : "text-body-secondary"}`;
  }

  function changed() {
    if (stopped) return;
    clearTimeout(saveTimer);
    state("Nesalvată…");
    saveTimer = setTimeout(save, SAVE_AFTER);
  }

  async function save() {
    saveTimer = null;
    if (saving) {
      again = true;
      return;
    }
    if (!spaceReady() || !draft.goods.every(ready) || !draft.name.trim()) {
      state("Nesalvată: completează numele, măsurile și marfa.", "warning");
      return;
    }
    saving = true;
    state("Se salvează…");
    try {
      const body = { name: draft.name, space: draft.space, goods: draft.goods, placements: placements(), version: saved.version };
      ({ plan: saved } = await api("PUT", `api/load-plans/${saved.id}`, { plan: body }));
      state(`Salvată la ${time(saved.savedAt)}`);
    } catch (error) {
      if (error.status === 409 || error.status === 404) {
        stopped = true;
        state(error.message, "danger");
        toast(error.message, "danger");
      } else {
        state(`Nesalvată: ${(error.data?.problems ?? [error.message])[0]}`, "danger");
      }
    } finally {
      saving = false;
      if (again && !stopped) {
        again = false;
        save();
      }
    }
  }

  // la plecarea de pe pagină, ce aștepta liniștea se salvează acum
  page.cleanup(() => {
    if (saveTimer) {
      clearTimeout(saveTimer);
      save();
    }
  });

  // --- spațiul ---

  const SPACE_FIELDS = {
    length: [(s) => s.length, (s, v) => { s.length = v; }],
    width: [(s) => s.width, (s, v) => { s.width = v; }],
    height: [(s) => s.height, (s, v) => { s.height = v; }],
    "door-width": [(s) => s.door?.width, (s, v) => { s.door = { ...s.door, width: v }; }],
    "door-height": [(s) => s.door?.height, (s, v) => { s.door = { ...s.door, height: v }; }],
    payload: [(s) => s.payload, (s, v) => { s.payload = v; }],
  };

  function showSpace() {
    const { space } = draft;
    for (const input of root.querySelectorAll("[data-space]")) input.value = SPACE_FIELDS[input.dataset.space][0](space) ?? "";
    els.spaceKey.value = space.key;
    els.door.hidden = !standard(space.key).door;
    const truck = space.kind === "truck";
    root.querySelector('[data-landmark="front"]').textContent = truck ? "Cabină" : "Capăt";
    els.spaceHint.textContent = (truck
      ? "Valorile din fișa unei semiremorci obișnuite; sarcina utilă: 40 t pe drum, minus tractorul și remorca."
      : "Interiorul și ușa: minimul ISO (IMO MSC.1/Circ.1498); sarcina utilă la 30.480 kg brut.")
      + (space.payload == null ? " Sarcina utilă nu e în surse: scrie-o de pe plăcuța lui." : "")
      + " Scrie valorile celui primit, dacă le ai.";
  }

  function useStandard(key) {
    draft.space = structuredClone(standard(key));
    showSpace();
    rearrange();
  }

  // --- marfa ---

  const colors = () => new Map(draft.goods.map((goods, i) => [goods.id, stopColor(i + 1)]));
  // la un produs din fișe, măsurile, greutatea și stivuirea sunt ale fișei: se văd, nu se schimbă aici
  const SHEET_FIELDS = new Set(["length", "width", "height", "weight", "stackable"]);
  const locked = (goods, name) => Boolean(goods.product) && SHEET_FIELDS.has(name);
  const field = (goods, name, label, extra = "") => html`<input type="number" class="form-control form-control-sm mono" data-field="${name}" value="${goods[name] ?? ""}" min="1" ${raw(extra)} ${locked(goods, name) ? raw("disabled") : ""} aria-label="${label}" title="${label}" placeholder="${label.split(" ")[0]}">`;

  function showGoods() {
    const palette = colors();
    if (!draft.goods.length) {
      setHtml(els.goods, html`<li class="loadplan-empty">Nicio marfă încă. Alege din „Adaugă…” un palet sau o cutie.</li>`);
      return;
    }
    // antetul coloanelor, aliniat cu câmpurile de dedesubt
    setHtml(els.goods, html`
      <li class="loadplan-goods-line loadplan-goods-sizes loadplan-goods-legend" aria-hidden="true">
        <span>Lungime</span><span class="loadplan-sep">×</span><span>Lățime</span><span class="loadplan-sep">×</span><span>Înălțime</span><span>Kg/buc.</span><span>Bucăți</span>
      </li>
      ${draft.goods.map((goods) => html`
      <li class="loadplan-goods-item" data-goods="${goods.id}" style="--goods-color: ${palette.get(goods.id)}">
        <div class="loadplan-goods-line">
          <span class="loadplan-swatch" aria-hidden="true"></span>
          <span class="loadplan-kind" title="${goods.product ? `Din fișa produsului ${goods.product}` : ""}">${goods.product ? "Produs" : KIND[goods.kind]}</span>
          <input type="text" class="form-control form-control-sm" data-field="name" value="${goods.name}" maxlength="120" aria-label="Numele mărfii">
          <button type="button" class="btn btn-sm btn-outline-secondary loadplan-remove" data-action="remove-goods" aria-label="Scoate ${goods.name}" title="Scoate marfa">×</button>
        </div>
        <div class="loadplan-goods-line loadplan-goods-sizes">
          ${field(goods, "length", "Lungimea (mm)", 'step="1"')}<span class="loadplan-sep" aria-hidden="true">×</span>
          ${field(goods, "width", "Lățimea (mm)", 'step="1"')}<span class="loadplan-sep" aria-hidden="true">×</span>
          ${field(goods, "height", "Înălțimea (mm)", 'step="1"')}
          ${field(goods, "weight", "Kg pe bucată", 'step="0.001"')}
          ${field(goods, "quantity", "Bucăți", 'step="1"')}
        </div>
        <div class="loadplan-goods-line">
          <label class="form-check form-check-inline mb-0">
            <input class="form-check-input" type="checkbox" data-field="stackable" ${goods.stackable ? raw("checked") : ""} ${locked(goods, "stackable") ? raw("disabled") : ""}>
            <span class="form-check-label">Se stivuiește</span>
          </label>
          <span class="loadplan-goods-state" data-state></span>
        </div>
      </li>`)}`);
  }

  function nextId() {
    const ids = new Set(draft.goods.map((goods) => goods.id));
    let n = draft.goods.length + 1;
    while (ids.has(`m${n}`)) n++;
    return `m${n}`;
  }

  /** Marfa nouă, la sfârșitul listei; focusul pe primul câmp de completat. */
  function pushGoods(goods, focus) {
    draft.goods.push(goods);
    showGoods();
    els.goods.lastElementChild.querySelector(`[data-field="${focus}"]`).focus();
    rearrange();
  }

  function addGoods(choice) {
    if (choice === "product") {
      pickProduct();
      return;
    }
    const [kind, l, w] = choice.split(":");
    pushGoods({
      id: nextId(),
      kind,
      name: kind === "box" ? "Cutie" : PALLETS[`${l}:${w}`] ?? "Palet",
      length: l ? Number(l) : null,
      width: w ? Number(w) : null,
      height: null,
      weight: null,
      stackable: kind === "box",
      quantity: null,
    }, l ? "height" : "length");
  }

  /** Un produs din fișe: paletul plin din fișa lui (cele cu paletul complet), căutat după cod sau denumire. */
  function pickProduct() {
    let found = [];
    let asked = 0;
    async function search(query) {
      const ask = ++asked;
      const { products } = await api("GET", `api/load-plans/products?q=${encodeURIComponent(query)}`);
      if (ask !== asked) return; // a venit între timp o căutare mai nouă
      found = products;
      setHtml(els.modal.querySelector("[data-products]"), found.length
        ? html`${found.map((sheet, i) => html`
            <li><button type="button" class="loadplan-product" data-pick="${i}">
              <strong>${sheet.name}</strong> <span class="mono">${sheet.code}</span>
              <span class="loadplan-product-meta">${sheet.summary}</span>
            </button></li>`)}`
        : html`<li class="loadplan-empty">Niciun produs cu paletul complet în fișă (laturile, greutatea și bucățile pe palet). Le completezi în Depozit → Produse.</li>`);
    }
    modal.open({
      title: "Produs din fișe",
      body: html`
        <label class="form-label" for="loadplan-product-search">Codul sau denumirea</label>
        <input type="search" class="form-control" id="loadplan-product-search" data-product-search autocomplete="off">
        <ul class="loadplan-products" data-products></ul>`,
      focus: "[data-product-search]",
      from: els.add,
    });
    const input = els.modal.querySelector("[data-product-search]");
    let timer = null;
    input.addEventListener("input", () => {
      clearTimeout(timer);
      timer = setTimeout(() => search(input.value).catch((error) => toast(error.message, "danger")), 200);
    });
    els.modal.querySelector("[data-products]").addEventListener("click", delegate({
      "[data-pick]": (button) => {
        const sheet = found[Number(button.dataset.pick)];
        modal.close(() => pushGoods({
          id: nextId(),
          kind: "pallet",
          name: sheet.name,
          length: sheet.palletLength,
          width: sheet.palletWidth,
          height: sheet.palletHeight,
          weight: sheet.palletWeight,
          stackable: sheet.stackable ?? false,
          quantity: null,
          product: sheet.code,
        }, "quantity"));
      },
    }));
    search("").catch((error) => toast(error.message, "danger"));
  }

  /** Câte bucăți din fiecare marfă stau în spațiu, câte afară și de ce. */
  function showStates() {
    for (const row of els.goods.querySelectorAll("[data-goods]")) {
      const goods = draft.goods.find((g) => g.id === row.dataset.goods);
      const cell = row.querySelector("[data-state]");
      if (!ready(goods)) {
        cell.textContent = "Completează măsurile, greutatea și bucățile.";
        cell.className = "loadplan-goods-state text-warning";
        continue;
      }
      const inside = layout.placed.filter((box) => box.item.goods === goods.id).length;
      const out = layout.rejected.filter(({ item }) => item.goods === goods.id);
      const reasons = [...new Set(out.map(({ reason }) => reason).filter(Boolean))];
      cell.textContent = out.length
        ? `${num(inside)} în spațiu · ${num(out.length)} afară${reasons.length ? ` (${reasons.join(", ")})` : ""}`
        : `Toate ${num(inside)} în spațiu`;
      cell.className = `loadplan-goods-state ${out.length ? "text-danger" : "text-body-secondary"}`;
    }
  }

  // --- rezumatul: cât s-a pus, volumul, greutatea, podeaua, echilibrul ---

  function showSummary() {
    const { space } = draft;
    const total = layout.placed.length + layout.rejected.length;
    const volume = layout.placed.reduce((sum, b) => sum + b.l * b.w * b.h, 0) / (space.length * space.width * space.height);
    const kg = layout.placed.reduce((sum, b) => sum + b.item.kg, 0);
    const floor = layout.placed.reduce((max, b) => Math.max(max, b.x + b.l), 0);
    const result = layout.placed.length ? balance(packingSpace(), layout.placed) : null;
    view?.setBalance(result?.centre ?? null, { level: result?.along.level, bands: space.kind === "container" });

    setHtml(els.summary, html`
      <div><dt>Puse</dt><dd>${num(layout.placed.length)} din ${count(total, "bucată", "bucăți")}${layout.rejected.length ? html` <span class="text-danger">· ${num(layout.rejected.length)} afară</span>` : ""}</dd></div>
      <div><dt>Volum</dt><dd class="mono">${num(volume * 100)}%</dd></div>
      <div><dt>Greutate</dt><dd class="mono">${num(kg)}${space.payload ? ` din ${num(space.payload)}` : ""} kg</dd></div>
      <div><dt>Podea</dt><dd class="mono">${metres(floor)} din ${metres(space.length)} m</dd></div>
      <div class="loadplan-balance"><dt>Centrul de greutate</dt><dd>${result ? balanceText(result) : "—"}</dd></div>`);
  }

  function balanceText({ along, across, low }) {
    const [tone, text] = {
      ok: ["success", "lângă mijloc"],
      spreader: ["warning", "doar cu spreadere care compensează"],
      off: ["danger", "prea departe de mijloc: mută marfa"],
      diagram: ["", "după diagrama de încărcare a vehiculului"],
    }[along.level];
    const side = along.offset >= 0 ? "spre uși" : "spre capăt";
    return html`
      <span class="${`status-chip${tone ? ` is-${tone}` : ""}`}" title="${CTU}"><span class="statusbar-dot" aria-hidden="true"></span>${text}</span>
      <span class="mono">${metres(Math.abs(along.offset))} m ${side} (${num(along.ratio * 100, 1)}% din lungime)</span>
      ${Math.abs(across.offset) >= 1 ? html`<span class="mono">${metres(Math.abs(across.offset))} m de la mijlocul lățimii</span>` : ""}
      ${low ? "" : html`<span class="text-danger">sus: peste jumătatea înălțimii, pune marfa grea jos</span>`}`;
  }

  // --- scena ---

  function showScene() {
    if (!view) return;
    const palette = colors();
    if (spaceReady()) view.setSpace(draft.space);
    view.setBoxes(layout.placed, (item) => palette.get(item.goods));
    select(null);
    showSummary();
  }

  function rearrange() {
    arrange();
    history = [];
    showStates();
    showScene();
    updateTools();
    changed();
  }

  let arrangeTimer = null;
  page.cleanup(() => clearTimeout(arrangeTimer));
  function rearrangeSoon() {
    clearTimeout(arrangeTimer);
    arrangeTimer = setTimeout(rearrange, ARRANGE_AFTER);
  }

  // --- mutarea de mână ---

  const others = (index) => layout.placed.filter((_, i) => i !== index);

  function describe(box) {
    const goods = draft.goods.find((g) => g.id === box.item.goods);
    return `${goods.name}: ${num(box.x)} mm de la capăt, ${num(box.z)} mm de la stânga${box.y ? `, pe ${num(box.y)} mm` : ", pe podea"}`;
  }

  function select(index) {
    selected = index;
    view?.select(index);
    els.move.textContent = index === null
      ? "Trage o bucată ca s-o muți; R o rotește, Ctrl Z anulează mutarea."
      : `${describe(layout.placed[index])}. Trage-o, sau R ca s-o rotești.`;
    updateTools();
  }

  /** Bucata i ajunge la `box` (după o mutare sau o rotire), dacă se poate: altfel, de ce nu. */
  function commit(index, box) {
    history.push([...layout.placed]);
    layout.placed = layout.placed.map((b, i) => (i === index ? box : b));
    view.updateBox(index, box, true);
    select(index);
    showSummary();
    changed();
  }

  function dragTo(index, corner) {
    const original = drag?.original ?? layout.placed[index];
    if (!drag) {
      const carried = onTop(layout.placed, original).length;
      drag = carried ? { index, original, blocked: `Are marfă deasupra: mută întâi ce e peste ea.` } : { index, original };
    }
    if (drag.blocked) {
      els.move.textContent = drag.blocked;
      return;
    }
    const space = packingSpace();
    const rest = others(index);
    const candidate = { ...original, x: corner.x, z: corner.z };
    Object.assign(candidate, snap(space, rest, candidate, SNAP));
    candidate.y = restingHeight(rest, candidate);
    drag.candidate = candidate;
    drag.problem = problem(space, rest, candidate);
    view.updateBox(index, candidate, !drag.problem);
    els.move.textContent = drag.problem ? `Nu poate sta aici: ${drag.problem}.` : `${describe(candidate)}.`;
  }

  function drop(index) {
    const current = drag;
    drag = null;
    if (!current) return;
    if (current.blocked || current.problem || !current.candidate) {
      view.updateBox(index, current.original, true);
      if (current.blocked || current.problem) toast(current.blocked ?? `Rămâne unde era: ${current.problem}.`, "warning");
      select(index);
      return;
    }
    commit(index, current.candidate);
  }

  function rotate() {
    if (selected === null) return;
    const box = layout.placed[selected];
    if (onTop(layout.placed, box).length) {
      toast("Are marfă deasupra: mută întâi ce e peste ea.", "warning");
      return;
    }
    // în jurul mijlocului ei
    const turned = { ...box, l: box.w, w: box.l, x: Math.round(box.x + (box.l - box.w) / 2), z: Math.round(box.z + (box.w - box.l) / 2) };
    const rest = others(selected);
    turned.y = restingHeight(rest, turned);
    const refused = problem(packingSpace(), rest, turned);
    if (refused) toast(`Nu se poate roti aici: ${refused}.`, "warning");
    else commit(selected, turned);
  }

  function undo() {
    if (!history.length) return;
    layout.placed = history.pop();
    const palette = colors();
    view.setBoxes(layout.placed, (item) => palette.get(item.goods));
    select(null);
    showSummary();
    changed();
  }

  function updateTools() {
    actions.rotate.disabled = !view || selected === null;
    actions.undo.disabled = !view || history.length === 0;
    actions.arrange.disabled = !view;
  }

  // --- evenimentele paginii ---

  root.addEventListener("input", (e) => {
    const target = e.target;
    if (target === els.name) {
      draft.name = target.value;
      changed();
      return;
    }
    if (target.dataset.space) {
      SPACE_FIELDS[target.dataset.space][1](draft.space, target.value === "" ? null : Number(target.value));
      rearrangeSoon();
      return;
    }
    const row = target.closest("[data-goods]");
    if (!row || !target.dataset.field) return;
    const goods = draft.goods.find((g) => g.id === row.dataset.goods);
    const name = target.dataset.field;
    if (name === "name") {
      goods.name = target.value;
      changed();
    } else if (name === "stackable") {
      goods.stackable = target.checked;
      rearrange();
    } else {
      goods[name] = target.value === "" ? null : Number(target.value);
      rearrangeSoon();
    }
  });

  root.addEventListener("change", (e) => {
    if (e.target === els.spaceKey) useStandard(e.target.value);
    if (e.target === els.add && e.target.value) {
      addGoods(e.target.value);
      e.target.value = "";
    }
  });

  const modal = actionModal(els.modal, page);
  const perspectives = [...root.querySelectorAll("[data-perspective]")];
  root.addEventListener("click", delegate({
    "[data-perspective]": (button) => {
      for (const other of perspectives) {
        other.classList.toggle("active", other === button);
        other.setAttribute("aria-pressed", other === button);
      }
      view?.setPerspective(button.dataset.perspective);
    },
    "[data-zoom]": (button) => view?.zoom(button.dataset.zoom === "in" ? 0.8 : 1.25),
    '[data-action="arrange"]': () => {
      const before = [...history, [...layout.placed]];
      rearrange();
      history = before; // „Așază automat” se poate anula, ca o mutare
      updateTools();
    },
    '[data-action="walls"]': (button) => {
      const closed = button.getAttribute("aria-pressed") !== "true";
      button.setAttribute("aria-pressed", closed);
      button.classList.toggle("active", closed);
      view?.setClosed(closed);
    },
    '[data-action="rotate"]': rotate,
    '[data-action="undo"]': undo,
    '[data-action="standard"]': () => useStandard(draft.space.key),
    '[data-action="remove-goods"]': (button) => {
      const id = button.closest("[data-goods]").dataset.goods;
      draft.goods = draft.goods.filter((goods) => goods.id !== id);
      showGoods();
      rearrange();
    },
  }));

  page.on(titleBar, "click", delegate({
    '[data-action="delete"]': (button) => modal.open({
      title: `Ștergi simularea „${draft.name}”?`,
      body: html`<p class="mb-0">Marfa și așezarea ei se pierd. Nu se poate anula.</p>`,
      submit: "Șterge simularea",
      from: button,
      onSubmit: async () => {
        clearTimeout(saveTimer);
        saveTimer = null;
        stopped = true;
        if (await modal.send(api("DELETE", `api/load-plans/${saved.id}`), "Simularea s-a șters.", { reload: false })) visit(url("load-plans"));
        else stopped = false;
      },
    }),
  }));

  page.on(document, "keydown", (e) => {
    if (e.defaultPrevented || e.isComposing || e.target.closest?.("input, select, textarea, .modal") || !view) return;
    if ((e.ctrlKey || e.metaKey) && !e.altKey && e.key.toLowerCase() === "z") {
      e.preventDefault();
      undo();
    } else if (!e.ctrlKey && !e.metaKey && !e.altKey && e.key.toLowerCase() === "r") {
      rotate();
    } else if (e.key === "Escape" && selected !== null) {
      select(null);
    }
  });

  // --- pornirea ---

  showSpace();
  showGoods();
  if (loaded.placements.length) layout = fromPlacements(loaded.placements);
  else arrange();
  showStates();
  try {
    view = createPlanView(els.viewport, { onSelect: select, onDrag: dragTo, onDrop: drop });
  } catch {
    view = null;
  }
  if (view) page.cleanup(() => view.dispose());
  els.sceneMessage.hidden = Boolean(view);
  if (!view) els.sceneMessage.textContent = "Vederea 3D necesită WebGL. Marfa și cifrele de mai jos se calculează oricum.";
  for (const button of root.querySelectorAll('[data-perspective], [data-zoom], [data-action="walls"]')) button.disabled = !view;
  showScene();
  if (!view) showSummary();
  updateTools();
  // o simulare fără poziții salvate (marfa abia completată) primește așezarea de acum
  if (!loaded.placements.length && layout.placed.length) changed();
}
