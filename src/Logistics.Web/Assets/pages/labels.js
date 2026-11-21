import { count, esc, http, methodDot, url } from "../app/format.js";
import { fitEditorViewport } from "../app/editor-viewport.js";
import { toast } from "../app/toast.js";
import { api } from "../app/store.js";

const A6 = { w: 396.85, h: 559.37 }; // 105 × 148 mm în pixeli CSS
const GROUPS = [
  { title: "Destinatar", level: "comanda", keys: ["recipient.name", "recipient.street", "recipient.city", "recipient.county", "recipient.postal", "recipient.cui"] },
  { title: "Transport", level: "comanda", keys: ["date", "transport.label", "transport.plate", "transport.destination", "transport.stop", "transport.uit", "transport.awb"] },
  { title: "Acest colet", level: "colet", keys: ["content.name", "content.qty", "content.unit", "content.dims", "content.kg", "notes"] },
];

const weight = (n) => `${Number(n).toLocaleString("ro-RO", { maximumFractionDigits: 3 })} kg`;
const fold = (text) => text.normalize("NFD").replace(/\p{Diacritic}/gu, "").toLocaleLowerCase("ro-RO");

function tomorrow() {
  const date = new Date();
  date.setDate(date.getDate() + 1);
  return `${date.getFullYear()}-${String(date.getMonth() + 1).padStart(2, "0")}-${String(date.getDate()).padStart(2, "0")}`;
}

const codeOf = ({ order, n }) => `${order}-${String(n).padStart(2, "0")}`;
const parcelPath = ({ order, n }) => `${encodeURIComponent(order)}/${n}`;

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const action = (name) => root.querySelector(`[data-action="${name}"]`);
  const els = {
    list: ref("list"), search: ref("search"), date: ref("date"), summary: ref("list-summary"),
    selection: ref("selection"), placeholder: ref("placeholder"), head: ref("head"), body: ref("body"),
    stage: ref("stage"), wrap: ref("wrap"), frame: ref("frame"), previewStatus: ref("preview-status"),
    open: ref("open"), orderAll: ref("order-all"), printNote: ref("print-note"),
    prev: action("prev"), next: action("next"), print: action("print"), form: ref("form"),
  };
  const compact = window.matchMedia("(max-width: 1199.98px)");
  const views = [...root.querySelectorAll("[data-label-view]")];
  const params = new URLSearchParams(location.search);
  els.date.value = params.get("date") || tomorrow();
  let date = els.date.value || tomorrow();
  els.date.value = date;
  let groups = [];
  let parcels = [];
  let results = [];
  let selected = null;
  let formData = null;
  let dirty = false;
  let saving = false;
  let frameReady = false;
  let expectedFrame = null;
  let previewTimer;
  let previewRequest;
  let revision = 0;

  function fit() {
    if (!els.stage.clientWidth || !els.stage.clientHeight) return;
    const scale = Math.min(Math.max(1, els.stage.clientWidth - 24) / A6.w, Math.max(1, els.stage.clientHeight - 24) / A6.h, 1.6);
    els.wrap.style.width = `${A6.w * scale}px`;
    els.wrap.style.height = `${A6.h * scale}px`;
    els.frame.style.transform = `scale(${scale})`;
  }

  const observer = new ResizeObserver(fit);
  observer.observe(els.stage);
  fitEditorViewport(root, page);
  page.cleanup(() => {
    observer.disconnect();
    cancelPreview();
  });

  function updateActions() {
    const index = selected ? results.findIndex(({ order, n }) => order === selected.order && n === selected.n) : -1;
    els.prev.disabled = saving || index <= 0;
    els.next.disabled = saving || index < 0 || index >= results.length - 1;
    els.print.disabled = saving || !frameReady;
    els.date.disabled = saving;
    els.printNote.hidden = !dirty;
    const status = ref("edit-status");
    if (status) status.hidden = !dirty;
    for (const button of views) button.disabled = button.dataset.labelView !== "list" && !selected;
  }

  function setView(view, focus = false) {
    root.dataset.view = view;
    for (const button of views) {
      const active = button.dataset.labelView === view;
      button.classList.toggle("active", active);
      button.setAttribute("aria-pressed", active);
    }
    if (!focus || !compact.matches) return;
    if (view === "list") (els.list.querySelector(".labels-chip.is-active") ?? els.search).focus();
    else els.head.querySelector("h2")?.focus({ preventScroll: true });
  }

  function renderList() {
    const q = fold(els.search.value.trim());
    const active = selected && codeOf(selected);
    let ordersShown = 0;
    results = [];
    const html = groups.map((g) => {
      const orders = g.orders.map((o) => {
        const orderMatch = !q || [o.id, o.client, o.city].some((text) => fold(text).includes(q));
        const matching = orderMatch ? o.parcels : o.parcels.filter((p) => fold(p.code).includes(q));
        return { ...o, parcels: matching };
      }).filter((o) => o.parcels.length);
      if (!orders.length) return "";
      ordersShown += orders.length;
      const total = orders.reduce((sum, o) => sum + o.parcels.length, 0);
      for (const o of orders) results.push(...o.parcels.map((p) => ({ order: o.id, n: p.n })));
      return `
        <section class="labels-group" data-group="${esc(g.id)}">
          <header class="labels-group-head">${methodDot(g.method)}<h2>${esc(g.title)}</h2><span>${count(total, "colet", "colete")}</span></header>
          ${orders.map((o) => `
            <div class="labels-order">
              <div class="labels-order-head">
                ${o.stop ? `<span class="order-stop">${o.stop}</span>` : ""}
                <span class="order-id">${esc(o.id)}</span>
              </div>
              <div class="labels-order-client">${esc(o.client)} · ${esc(o.city)}</div>
              <div class="labels-chips">
                ${o.parcels.map((p) => `
                  <button type="button" class="labels-chip${active === p.code ? " is-active" : ""}${p.edited ? " is-edited" : ""}"
                    data-order="${esc(o.id)}" data-n="${p.n}" title="${esc(p.dims)} · ${weight(p.kg)}"
                    aria-label="Colet ${esc(p.code)}" aria-pressed="${active === p.code}"${p.edited ? ' aria-description="Cu corecturi salvate"' : ""}>${p.n}</button>`).join("")}
              </div>
            </div>`).join("")}
        </section>`;
    }).join("");
    els.list.innerHTML = html || `<p class="labels-empty">${q ? "Niciun colet pentru căutarea introdusă." : "Nu sunt colete în planul de azi."}</p>`;
    els.summary.textContent = `${count(results.length, "colet", "colete")} · ${count(ordersShown, "comandă", "comenzi")}`;
    updateActions();
  }

  function markSelected() {
    for (const button of els.list.querySelectorAll(".labels-chip")) {
      const active = button.dataset.order === selected.order && Number(button.dataset.n) === selected.n;
      button.classList.toggle("is-active", active);
      button.setAttribute("aria-pressed", active);
    }
  }

  function rememberSelection() {
    const query = new URLSearchParams({ date });
    if (selected) query.set("parcel", codeOf(selected));
    history.replaceState(history.state, "", `?${query}`);
  }

  function select(order, n, { nextDate = date, openPreview = false } = {}) {
    if (saving) return false;
    if (selected?.order === order && selected.n === n && selected.date === nextDate) {
      if (openPreview) setView("preview", true);
      return true;
    }
    if (dirty && !window.confirm("Ai modificări nesalvate la foaia asta. Le pierzi?")) return false;

    cancelPreview();
    dirty = false;
    formData = null;
    date = nextDate;
    selected = { order, n, date };
    const parcel = parcels.find((p) => p.order === order && p.n === n);
    const code = codeOf(selected);

    els.head.innerHTML = `
      <h2 class="labels-code" tabindex="-1">Colet ${esc(code)}${parcel ? ` <span>· ${parcel.n} din ${parcel.total}</span>` : ""}</h2>
      <div class="labels-meta">${parcel ? `${esc(parcel.client)} · ${esc(parcel.city)} · ${esc(parcel.group)}` : "Colet din afara listei de azi."}</div>
      ${parcel ? `<div class="labels-meta">${esc(parcel.dims)} · ${weight(parcel.kg)}</div>` : ""}
      <div class="labels-dirty" data-ref="edit-status" role="status" hidden>Corecturi nesalvate</div>`;
    els.selection.hidden = false;
    els.placeholder.hidden = true;
    els.body.hidden = false;
    els.open.href = url(`labels/parcel/${parcelPath(selected)}?date=${date}`);
    els.orderAll.href = url(`labels/order/${encodeURIComponent(order)}?date=${date}`);

    markSelected();
    rememberSelection();
    showSaved();
    loadForm(selected);
    if (openPreview) setView("preview", true);
    return true;
  }

  function cancelPreview() {
    clearTimeout(previewTimer);
    previewRequest?.abort();
    previewRequest = null;
  }

  function waitForPreview() {
    expectedFrame = null;
    frameReady = false;
    els.wrap.hidden = true;
    els.previewStatus.textContent = "Se încarcă previzualizarea…";
    els.previewStatus.hidden = false;
    updateActions();
  }

  function showSaved() {
    cancelPreview();
    waitForPreview();
    const source = new URL(url(`labels/parcel/${parcelPath(selected)}?embed=1&date=${date}&v=${Date.now()}-${++revision}`), location.href);
    expectedFrame = { url: source.href };
    els.frame.removeAttribute("srcdoc");
    els.frame.src = source.href;
  }

  function previewFailed() {
    els.previewStatus.textContent = "Previzualizarea nu s-a încărcat. Poți deschide foaia salvată.";
  }

  els.frame.addEventListener("load", () => {
    const doc = els.frame.contentDocument;
    if (!doc || !expectedFrame) return;
    const sameDocument = expectedFrame.url ? doc.URL === expectedFrame.url
      : doc.querySelector('meta[name="label-preview"]')?.content === expectedFrame.draft;
    if (!sameDocument) return;
    if (doc.querySelector(".label .ids .code")?.textContent.trim() !== codeOf(selected)) {
      previewFailed();
      return;
    }
    frameReady = true;
    els.wrap.hidden = false;
    els.previewStatus.hidden = true;
    fit();
    updateActions();
  });

  function schedulePreview() {
    cancelPreview();
    waitForPreview();
    const parcel = selected;
    const fields = collect();
    previewTimer = setTimeout(async () => {
      const request = new AbortController();
      previewRequest = request;
      try {
        const response = await http(`labels/parcel/${parcelPath(parcel)}/preview?date=${parcel.date}`, {
          method: "POST", signal: request.signal,
          headers: { "Content-Type": "application/json", Accept: "text/html" },
          body: JSON.stringify({ fields }),
        });
        if (!response.ok) throw new Error();
        const html = await response.text();
        if (request.signal.aborted || selected !== parcel || page.disposed) return;
        const draft = String(++revision);
        expectedFrame = { draft };
        els.frame.srcdoc = html.replace("<head>", `<head><meta name="label-preview" content="${draft}">`);
      } catch {
        if (!request.signal.aborted && selected === parcel && !page.disposed) previewFailed();
      }
    }, 220);
  }

  async function loadForm(parcel) {
    els.form.innerHTML = '<p class="labels-empty" role="status">Se încarcă datele coletului…</p>';
    try {
      const data = await api("GET", `api/parcels/${parcelPath(parcel)}?date=${parcel.date}`);
      if (selected !== parcel || page.disposed) return;
      formData = data;
      renderForm();
    } catch (error) {
      if (selected === parcel && !page.disposed) els.form.innerHTML = `<p class="alert alert-danger m-3" role="alert">${esc(error.message)}</p>`;
    }
  }

  function renderForm() {
    const position = els.form.querySelector(".labels-form-scroll")?.scrollTop ?? 0;
    const byKey = Object.fromEntries(formData.fields.map((field) => [field.key, field]));
    const input = (f) => {
      const common = `class="form-control form-control-sm${f.value !== f.auto ? " is-edited" : ""}" id="lf-${f.key}" name="${f.key}" data-auto="${esc(f.auto)}"`;
      if (f.key === "notes") return `<textarea ${common} rows="2" placeholder="ex. Fragil">${esc(f.value)}</textarea>`;
      return `<input type="${f.key === "date" ? "date" : "text"}" ${common} value="${esc(f.value)}">`;
    };
    els.form.innerHTML = `
      <div class="labels-form-scroll">
        <p class="alert alert-danger small mb-2" role="alert" data-ref="form-error" hidden></p>
        ${GROUPS.map((g) => `
          <fieldset class="labels-fieldset">
            <legend>${g.title} <span>${g.level === "comanda" ? `toată comanda (${count(formData.total, "colet", "colete")})` : "doar acest colet"}</span></legend>
            ${g.keys.map((key) => byKey[key]).filter(Boolean).map((f) => `
              <div class="lf">
                <label for="lf-${f.key}">${esc(f.label)}</label>
                <div class="lf-row">
                  ${input(f)}
                  <button type="button" class="lf-reset" data-reset="${f.key}" aria-label="Revino la valoarea automată pentru ${esc(f.label)}" title="Revino la: ${esc(f.auto || "gol")}"${f.value === f.auto ? " hidden" : ""}>↺</button>
                </div>
                <div class="invalid-feedback" id="lf-error-${f.key}" data-error="${f.key}"></div>
              </div>`).join("")}
          </fieldset>`).join("")}
      </div>
      <div class="labels-form-actions">
        <button type="submit" class="btn btn-primary btn-sm">Salvează</button>
        <button type="button" class="btn btn-outline-secondary btn-sm" data-form="cancel">Renunță</button>
        <button type="button" class="btn btn-link btn-sm text-danger ms-auto" data-form="reset">Revino la datele automate</button>
      </div>`;
    els.form.querySelector(".labels-form-scroll").scrollTop = position;
    dirty = false;
    updateActions();
  }

  const collect = () => Object.fromEntries([...els.form.querySelectorAll("[name]")].map((el) => [el.name, el.value]));

  function changed(field) {
    const edited = field.value !== field.dataset.auto;
    field.classList.toggle("is-edited", edited);
    field.classList.remove("is-invalid");
    field.removeAttribute("aria-invalid");
    field.removeAttribute("aria-describedby");
    els.form.querySelector(`[data-reset="${CSS.escape(field.name)}"]`).hidden = !edited;
    ref("form-error").hidden = true;
    dirty = formData.fields.some((value) => els.form.elements.namedItem(value.key)?.value !== value.value);
    if (dirty) schedulePreview();
    else showSaved();
  }

  function setSaving(value) {
    saving = value;
    for (const field of els.form.querySelectorAll("input, textarea, button")) field.disabled = value;
    updateActions();
  }

  async function refreshList() {
    try {
      const data = await api("GET", "api/parcels");
      if (page.disposed) return;
      setGroups(data.groups);
      renderList();
    } catch {
      // Lista curentă rămâne disponibilă la o eroare temporară.
    }
  }

  function setGroups(value) {
    groups = value;
    parcels = groups.flatMap((g) => g.orders.flatMap((o) =>
      o.parcels.map((p) => ({ ...p, order: o.id, client: o.client, city: o.city, group: g.title, total: o.parcels.length }))));
  }

  async function save(method) {
    if (!formData || saving) return;
    const parcel = selected;
    const fields = method === "PUT" ? { fields: collect() } : undefined;
    const focusSave = els.form.contains(document.activeElement);
    ref("form-error").hidden = true;
    setSaving(true);
    let firstInvalid;
    try {
      const saved = await api(method, `api/parcels/${parcelPath(parcel)}?date=${parcel.date}`, fields);
      if (page.disposed) return;
      formData = saved;
      renderForm();
      showSaved();
      refreshList();
      toast(method === "PUT" ? "Foaia a fost salvată." : "Foaia a revenit la datele automate.");
      if (focusSave) els.form.querySelector('[type="submit"]')?.focus({ preventScroll: true });
    } catch (error) {
      if (page.disposed) return;
      const feedback = ref("form-error");
      feedback.textContent = error.message;
      feedback.hidden = false;
      for (const [key, message] of Object.entries(error.fields ?? {})) {
        const field = els.form.elements.namedItem(key);
        const inline = els.form.querySelector(`[data-error="${CSS.escape(key)}"]`);
        if (!field || !inline) continue;
        firstInvalid ??= field;
        field.classList.add("is-invalid");
        field.setAttribute("aria-invalid", "true");
        field.setAttribute("aria-describedby", inline.id);
        inline.textContent = message;
      }
    } finally {
      if (!page.disposed) {
        setSaving(false);
        firstInvalid?.focus();
      }
    }
  }

  function step(delta) {
    if (!selected || saving) return;
    const index = results.findIndex(({ order, n }) => order === selected.order && n === selected.n);
    const next = index >= 0 && results[index + delta];
    if (!next || !select(next.order, next.n)) return;
    if (!compact.matches) els.list.querySelector(".labels-chip.is-active")?.scrollIntoView({ block: "nearest" });
  }

  els.form.addEventListener("input", (event) => {
    if (event.target.name && formData) changed(event.target);
  });
  els.form.addEventListener("click", (event) => {
    const reset = event.target.closest("[data-reset]");
    if (reset) {
      const field = els.form.elements.namedItem(reset.dataset.reset);
      field.value = field.dataset.auto;
      changed(field);
      field.focus();
    } else if (event.target.closest('[data-form="cancel"]')) {
      renderForm();
      showSaved();
      els.form.querySelector('[data-form="cancel"]').focus({ preventScroll: true });
    } else if (event.target.closest('[data-form="reset"]')
      && window.confirm("Ștergi corecturile acestui colet și pe cele ale comenzii (destinatar, transport)?")) {
      save("DELETE");
    }
  });
  els.form.addEventListener("submit", (event) => {
    event.preventDefault();
    save("PUT");
  });
  for (const button of views) button.addEventListener("click", () => setView(button.dataset.labelView));
  els.list.addEventListener("click", (event) => {
    const chip = event.target.closest(".labels-chip");
    if (chip) select(chip.dataset.order, Number(chip.dataset.n), { openPreview: compact.matches });
  });
  els.search.addEventListener("input", renderList);
  els.date.addEventListener("change", () => {
    const nextDate = els.date.value || tomorrow();
    if (selected) select(selected.order, selected.n, { nextDate });
    else {
      date = nextDate;
      rememberSelection();
    }
    els.date.value = date;
  });
  els.prev.addEventListener("click", () => step(-1));
  els.next.addEventListener("click", () => step(1));
  els.print.addEventListener("click", () => {
    if (frameReady && !saving) els.frame.contentWindow?.print();
  });
  page.guard(() => dirty ? "Foaia are corecturi nesalvate. Pleci fără să le salvezi?" : null);
  page.on(document, "keydown", (event) => {
    if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey
      || event.target.closest("input, textarea, select, button, a, .labels-list")) return;
    if (compact.matches && root.dataset.view === "list") return;
    const delta = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[event.key];
    if (delta) {
      event.preventDefault();
      step(delta);
    }
  });

  try {
    const data = await api("GET", "api/parcels");
    if (page.disposed) return;
    setGroups(data.groups);
    renderList();
  } catch {
    if (!page.disposed) els.list.innerHTML = '<p class="labels-empty" role="alert">Lista coletelor nu s-a putut încărca.</p>';
    return;
  }

  const wanted = params.get("parcel")?.match(/^(.+)-(\d+)$/);
  const trip = params.get("trip");
  if (wanted) {
    select(wanted[1], Number(wanted[2]), { openPreview: compact.matches });
  } else {
    const orders = trip ? groups.find((g) => g.id === `vehicle:${trip}`)?.orders : null;
    const first = trip ? parcels.find((p) => orders?.some((o) => o.id === p.order)) : parcels[0];
    if (first) select(first.order, first.n, { openPreview: !!trip && compact.matches });
  }
}
