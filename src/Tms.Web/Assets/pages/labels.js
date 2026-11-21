import { count, esc, http, methodDot, url } from "../tms/format.js";
import { toast } from "../tms/toast.js";
import { api } from "../tms/store.js";

// Foi colete: alegi fiecare colet, îi vezi foaia din tiplă și o printezi doar pe ea.
// Foaia vine de la server (/labels/parcel/{comanda}/{n}?embed=1), într-un iframe la mărimea A6.

const A6 = { w: 396.85, h: 559.37 }; // 105 × 148 mm în pixeli CSS

// greutatea coletului, ca pe foaie: „9,5 kg”
const weight = (n) => `${Number(n).toLocaleString("ro-RO", { maximumFractionDigits: 3 })} kg`;

const tomorrow = () => {
  const d = new Date();
  d.setDate(d.getDate() + 1);
  return `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, "0")}-${String(d.getDate()).padStart(2, "0")}`;
};

export async function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = {
    list: ref("list"),
    search: ref("search"),
    date: ref("date"),
    head: ref("head"),
    stage: ref("stage"),
    wrap: ref("wrap"),
    frame: ref("frame"),
    open: ref("open"),
    orderAll: ref("order-all"),
    prev: root.querySelector('[data-action="prev"]'),
    next: root.querySelector('[data-action="next"]'),
    form: ref("form"),
  };

  const params = new URLSearchParams(location.search);
  let groups = [];
  let parcels = []; // toate coletele, în ordinea din listă (pentru Anterior / Următor)
  let selected = null; // { order, n }
  let date = params.get("date") || tomorrow();
  els.date.value = date;

  // ---------- Previzualizarea la mărimea locului ----------

  function fit() {
    const scale = Math.min((els.stage.clientWidth - 32) / A6.w, (els.stage.clientHeight - 32) / A6.h, 1.6);
    els.wrap.style.width = `${A6.w * scale}px`;
    els.wrap.style.height = `${A6.h * scale}px`;
    els.frame.style.transform = `scale(${scale})`;
  }
  const observer = new ResizeObserver(fit);
  observer.observe(els.stage);
  page.cleanup(() => observer.disconnect());

  // ---------- Lista ----------

  const matches = (o) => {
    const q = els.search.value.trim().toLowerCase();
    return !q || [o.id, o.client, o.city].some((v) => v.toLowerCase().includes(q));
  };

  function renderList() {
    const html = groups
      .map((g) => {
        const orders = g.orders.filter(matches);
        if (!orders.length) return "";
        const total = orders.reduce((t, o) => t + o.parcels.length, 0);
        return `
          <section class="labels-group" data-group="${g.id}">
            <header class="labels-group-head">${methodDot(g.method)}<strong>${esc(g.title)}</strong><span>${count(total, "colet", "colete")}</span></header>
            ${orders
              .map(
                (o) => `
                  <div class="labels-order">
                    <div class="labels-order-head">
                      ${o.stop ? `<span class="order-stop">${o.stop}</span>` : ""}
                      <span class="order-id">${o.id}</span>
                      <span class="labels-order-client">${esc(o.client)} · ${esc(o.city)}</span>
                    </div>
                    <div class="labels-chips">
                      ${o.parcels
                        .map(
                          (p) => `<button type="button" class="labels-chip${selected?.order === o.id && selected?.n === p.n ? " is-active" : ""}${p.edited ? " is-edited" : ""}"
                            data-order="${o.id}" data-n="${p.n}" title="${p.dims} · ${weight(p.kg)}" aria-label="Colet ${p.code}">${p.n}</button>`,
                        )
                        .join("")}
                    </div>
                  </div>`,
              )
              .join("")}
          </section>`;
      })
      .join("");
    els.list.innerHTML = html || '<div class="parcels-empty">Nicio comandă găsită.</div>';
  }

  // ---------- Alegerea unui colet ----------

  function select(order, n, { scroll = false } = {}) {
    if (dirty && !window.confirm("Ai modificări nesalvate la foaia asta. Le pierzi?")) return;
    dirty = false;
    selected = { order, n };
    const index = parcels.findIndex((p) => p.order === order && p.n === n);
    const p = parcels[index];
    const code = `${order}-${String(n).padStart(2, "0")}`;

    els.head.innerHTML = p
      ? `
        <div class="labels-code">Colet ${code} <span>· ${p.n} din ${p.total}</span></div>
        <div class="labels-meta">${esc(p.client)} · ${esc(p.city)} · ${esc(p.group)}</div>
        <div class="labels-meta">${p.dims} · ${weight(p.kg)}</div>`
      : `<div class="labels-code">Colet ${code}</div><div class="labels-meta">Comanda nu e în planul de azi.</div>`;

    showSaved();
    els.open.href = url(`labels/parcel/${order}/${n}?date=${date}`);
    els.orderAll.href = url(`labels/order/${order}?date=${date}`);
    els.prev.disabled = index <= 0;
    els.next.disabled = index < 0 || index >= parcels.length - 1;

    root.querySelectorAll(".labels-chip.is-active").forEach((c) => c.classList.remove("is-active"));
    const chip = root.querySelector(`.labels-chip[data-order="${order}"][data-n="${n}"]`);
    chip?.classList.add("is-active");
    if (scroll) chip?.scrollIntoView({ block: "center" });

    history.replaceState(null, "", `?parcel=${code}&date=${date}`);
    loadForm();
  }

  // Foaia salvată (de la server); după editare, previzualizarea vine din formular
  function showSaved() {
    els.frame.removeAttribute("srcdoc");
    els.frame.src = url(`labels/parcel/${selected.order}/${selected.n}?embed=1&date=${date}&t=${Date.now()}`);
  }

  // ---------- Formularul (mereu deschis, pentru corecturi de mână) ----------

  let dirty = false;
  let formData = null;
  let previewTimer = null;

  const GROUPS = [
    { title: "Destinatar", level: "comanda", keys: ["recipient.name", "recipient.street", "recipient.city", "recipient.county", "recipient.postal", "recipient.cui"] },
    { title: "Transport", level: "comanda", keys: ["date", "transport.label", "transport.plate", "transport.destination", "transport.stop", "transport.uit", "transport.awb"] },
    { title: "Acest colet", level: "colet", keys: ["content.name", "content.qty", "content.unit", "content.dims", "content.kg", "notes"] },
  ];

  async function loadForm() {
    if (!selected) return;
    els.form.innerHTML = '<div class="text-center py-4"><div class="spinner-border spinner-border-sm text-primary" role="status"><span class="visually-hidden">Se încarcă…</span></div></div>';
    try {
      formData = await api("GET", `api/parcels/${selected.order}/${selected.n}?date=${date}`);
    } catch (error) {
      els.form.innerHTML = `<div class="alert alert-danger small m-3">${esc(error.message)}</div>`;
      return;
    }
    renderForm();
  }

  function renderForm() {
    const byKey = Object.fromEntries(formData.fields.map((f) => [f.key, f]));
    const input = (f) => {
      const common = `class="form-control form-control-sm${f.value !== f.auto ? " is-edited" : ""}" id="lf-${f.key}" name="${f.key}" data-auto="${esc(f.auto)}"`;
      if (f.key === "notes") return `<textarea ${common} rows="2" placeholder="ex. Fragil">${esc(f.value)}</textarea>`;
      if (f.key === "date") return `<input type="date" ${common} value="${esc(f.value)}">`;
      return `<input type="text" ${common} value="${esc(f.value)}"${f.auto ? "" : ' placeholder="—"'}>`;
    };

    els.form.innerHTML = `
      <div class="labels-form-scroll">
        ${GROUPS.map(
          (g) => `
            <fieldset class="labels-fieldset">
              <legend>${g.title} <span>${g.level === "comanda" ? `toată comanda (${count(formData.total, "colet", "colete")})` : "doar acest colet"}</span></legend>
              ${g.keys
                .map((key) => byKey[key])
                .filter(Boolean)
                .map(
                  (f) => `
                    <div class="lf">
                      <label for="lf-${f.key}">${f.label}</label>
                      <div class="lf-row">
                        ${input(f)}
                        <button type="button" class="lf-reset" data-reset="${f.key}" title="Revino la: ${esc(f.auto || "gol")}"${f.value === f.auto ? " hidden" : ""}>↺</button>
                      </div>
                      <div class="invalid-feedback" data-error="${f.key}"></div>
                    </div>`,
                )
                .join("")}
            </fieldset>`,
        ).join("")}
      </div>
      <div class="labels-form-actions">
        <button type="submit" class="btn btn-primary btn-sm">Salvează</button>
        <button type="button" class="btn btn-outline-secondary btn-sm" data-form="cancel">Renunță</button>
        <button type="button" class="btn btn-link btn-sm text-danger ms-auto" data-form="reset">Revino la datele automate</button>
      </div>`;
    dirty = false;
  }

  const collect = () => Object.fromEntries([...els.form.querySelectorAll("[name]")].map((el) => [el.name, el.value]));

  function markField(el) {
    const changed = el.value !== el.dataset.auto;
    el.classList.toggle("is-edited", changed);
    els.form.querySelector(`[data-reset="${el.name}"]`).hidden = !changed;
  }

  function schedulePreview() {
    clearTimeout(previewTimer);
    previewTimer = setTimeout(async () => {
      try {
        const response = await http(`labels/parcel/${selected.order}/${selected.n}/preview?date=${date}`, {
          method: "POST",
          headers: { "Content-Type": "application/json", Accept: "text/html" },
          body: JSON.stringify({ fields: collect() }),
        });
        if (response.ok) els.frame.srcdoc = await response.text();
      } catch {
        // previzualizarea revine la următoarea modificare
      }
    }, 250);
  }

  async function refreshList() {
    try {
      groups = (await api("GET", "api/parcels")).groups;
      buildParcels();
      renderList();
    } catch {
      // lista rămâne cum era
    }
  }

  els.form.addEventListener("input", (e) => {
    if (!e.target.name) return;
    markField(e.target);
    e.target.classList.remove("is-invalid");
    dirty = true;
    schedulePreview();
  });

  els.form.addEventListener("click", async (e) => {
    const reset = e.target.closest("[data-reset]");
    if (reset) {
      const el = els.form.querySelector(`[name="${reset.dataset.reset}"]`);
      el.value = el.dataset.auto;
      markField(el);
      dirty = true;
      schedulePreview();
      return;
    }
    if (e.target.closest('[data-form="cancel"]')) {
      renderForm();
      showSaved();
    }
    if (e.target.closest('[data-form="reset"]')) {
      if (!window.confirm("Ștergi corecturile acestui colet și pe cele ale comenzii (destinatar, transport)?")) return;
      try {
        formData = await api("DELETE", `api/parcels/${selected.order}/${selected.n}?date=${date}`);
        renderForm();
        showSaved();
        refreshList();
        toast("Foaia a revenit la datele automate.");
      } catch (error) {
        toast(error.message, "danger");
      }
    }
  });

  els.form.addEventListener("submit", async (e) => {
    e.preventDefault();
    els.form.querySelectorAll(".is-invalid").forEach((el) => el.classList.remove("is-invalid"));
    try {
      formData = await api("PUT", `api/parcels/${selected.order}/${selected.n}?date=${date}`, { fields: collect() });
      renderForm();
      showSaved();
      refreshList();
      toast("Foaia a fost salvată.");
    } catch (error) {
      for (const [key, message] of Object.entries(error.fields ?? {})) {
        els.form.querySelector(`[name="${key}"]`)?.classList.add("is-invalid");
        const feedback = els.form.querySelector(`[data-error="${key}"]`);
        if (feedback) feedback.textContent = message;
      }
      toast(error.message, "danger");
    }
  });



  function step(delta) {
    const index = parcels.findIndex((p) => p.order === selected?.order && p.n === selected?.n);
    const next = parcels[index + delta];
    if (next) select(next.order, next.n, { scroll: true });
  }

  // ---------- Evenimente ----------

  els.list.addEventListener("click", (e) => {
    const chip = e.target.closest(".labels-chip");
    if (chip) select(chip.dataset.order, Number(chip.dataset.n));
  });
  els.search.addEventListener("input", renderList);
  els.date.addEventListener("change", () => {
    date = els.date.value || tomorrow();
    if (selected) select(selected.order, selected.n);
  });
  page.guard(() => (dirty ? "Foaia are corecturi nesalvate. Pleci fără să le salvezi?" : null));
  page.cleanup(() => clearTimeout(previewTimer));
  els.prev.addEventListener("click", () => step(-1));
  els.next.addEventListener("click", () => step(1));
  root.querySelector('[data-action="print"]').addEventListener("click", () => els.frame.contentWindow?.print());
  page.on(document, "keydown", (e) => {
    if (e.target.matches("input, textarea, select, button")) return;
    if (e.key === "ArrowRight" || e.key === "ArrowDown") step(1);
    if (e.key === "ArrowLeft" || e.key === "ArrowUp") step(-1);
  });

  // ---------- Pornire ----------

  try {
    const response = await http("api/parcels", { headers: { Accept: "application/json" } });
    if (!response.ok) throw new Error();
    groups = (await response.json()).groups;
  } catch {
    toast("Nu am putut încărca coletele.", "danger");
    return;
  }

  function buildParcels() {
    parcels = groups.flatMap((g) =>
      g.orders.flatMap((o) => o.parcels.map((p) => ({ ...p, order: o.id, client: o.client, city: o.city, group: g.title, total: o.parcels.length }))),
    );
  }
  buildParcels();
  renderList();
  fit();

  // ce colet arătăm întâi: ?parcel=CMD-30337-03, ?trip=v1 sau primul din listă
  const wanted = params.get("parcel")?.match(/^(.+)-(\d+)$/);
  const trip = params.get("trip");
  if (wanted) {
    select(wanted[1], Number(wanted[2]), { scroll: true });
  } else if (trip) {
    const first = parcels.find((p) => groups.find((g) => g.id === `vehicle:${trip}`)?.orders.some((o) => o.id === p.order));
    if (first) select(first.order, first.n, { scroll: true });
  } else if (parcels.length) {
    select(parcels[0].order, parcels[0].n);
  }
}
