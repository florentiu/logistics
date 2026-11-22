import { api, problem, refresh } from "../app/store.js";
import { fitEditorViewport } from "../app/editor-viewport.js";
import { toast } from "../app/toast.js";
import { count, hasModule, http, m3, num, setCarriers, url } from "../app/format.js";
import { delegate, refs } from "../app/dom.js";
import { html, setHtml } from "../app/html.js";

// Câmpurile formularului. `input` e un fragment html`…`; `attrs`, atributele în plus ale unui câmp
// (tot html`…`, de exemplu html`maxlength="60" required`).
const field = (name, label, input, help = "") => html`
  <div>
    <label class="form-label" for="f-${name}">${label}</label>
    ${input}
    <div class="invalid-feedback" id="err-${name}" data-error="${name}"></div>
    ${help ? html`<div class="form-text">${help}</div>` : ""}
  </div>`;

const number = (name, value, step = "1") =>
  html`<input type="number" class="form-control" id="f-${name}" name="${name}" value="${value}" min="0" step="${step}" required>`;

const time = (name, value) => html`<input type="time" class="form-control" id="f-${name}" name="${name}" value="${value}" required>`;

const text = (name, value, attrs = "") =>
  html`<input type="text" class="form-control" id="f-${name}" name="${name}" value="${value}" ${attrs}>`;

const section = (id, title, content, action = "") => html`
  <section class="app-card" id="settings-${id}" data-settings-section="${id}" aria-labelledby="heading-${id}" hidden>
    <header class="app-card-head">
      <h2 id="heading-${id}" tabindex="-1">${title}</h2>
      ${action}
    </header>
    ${content}
  </section>`;

// Logo-ul se actualizează imediat, separat de celelalte câmpuri din secțiune.
function logoBlock(company, canEdit) {
  const hasLogo = Boolean(company.logoFile);
  return html`
    <div class="logo-preview">${hasLogo ? html`<img src="${url(`company-logo?v=${company.logoVersion}`)}" alt="Logo ${company.name}">` : html`<span class="text-body-secondary small">Niciun logo</span>`}</div>
    ${canEdit ? html`<div class="logo-controls">
      <label class="form-label" for="logo-file">Logo pentru autentificare și vehicule</label>
      <input type="file" class="form-control form-control-sm" id="logo-file" accept="image/png,image/jpeg,image/webp" data-action="logo-upload">
      <div class="form-text">PNG, JPG sau WebP, cel mult 2 MB. Logo-ul se salvează la încărcare.</div>
      ${hasLogo ? html`<button type="button" class="btn btn-sm btn-outline-danger mt-2" data-action="logo-remove">Șterge logo-ul</button>` : ""}
    </div>` : ""}`;
}

function carrierCard(carrier, index, options, canEdit) {
  const prefix = `carriers[${index}]`;
  const integrations = Object.entries(options.integrations).map(([id, label]) =>
    html`<option value="${id}"${carrier.integration === id ? html` selected` : ""}>${label}</option>`);
  const colors = Array.from({ length: options.colors }, (_, n) => n + 1).map((n) =>
    html`<option value="${n}"${carrier.color === n ? html` selected` : ""}>Culoarea ${n}</option>`);
  return html`
    <div class="settings-carrier" data-carrier="${carrier.id}">
      <div class="settings-carrier-fields settings-fields">
        ${field(`${prefix}.name`, "Transportator", text(`${prefix}.name`, carrier.name, html`maxlength="60" required`))}
        ${field(`${prefix}.perParcel`, "Lei / colet", number(`${prefix}.perParcel`, carrier.perParcel ?? "", "0.1"))}
        <div class="settings-carrier-integration">${field(`${prefix}.integration`, "Integrare",
          html`<select class="form-select" id="f-${prefix}.integration" name="${prefix}.integration">${integrations}</select>`)}</div>
        ${field(`${prefix}.color`, "Culoare", html`<div class="settings-color">
          <span class="method-dot lane-carrier-${carrier.color}" data-ref="dot"></span>
          <select class="form-select" id="f-${prefix}.color" name="${prefix}.color" data-action="carrier-color">${colors}</select>
        </div>`)}
      </div>
      ${integrationFields(carrier, index, options, canEdit)}
      ${canEdit ? html`<div class="settings-carrier-actions"><button type="button" class="btn btn-sm btn-outline-danger" data-action="carrier-remove" aria-label="Șterge transportatorul ${carrier.name || String(index + 1)}"${options.only ? html` disabled` : ""}>Șterge</button></div>` : ""}
    </div>`;
}

function integrationFields(carrier, index, config, canEdit) {
  const values = carrier.options ?? {};
  const prefix = `carriers[${index}]`;
  const hasKey = Boolean(config.apiKeys?.[carrier.id]);
  const fieldInput = (key, label, value, attrs = "") => field(`${prefix}.${key}`, label,
    html`<input class="form-control" id="f-${prefix}.${key}" name="${prefix}.${key}" value="${value ?? ""}" ${attrs}>`);
  return html`
    <div class="settings-integration" data-integration-for="${index}"${carrier.integration === "innoship" ? "" : html` hidden`}>
      <h3>Conectare Innoship</h3>
      <div class="settings-fields">
        ${canEdit ? fieldInput("apiKey", "Cheia API Innoship", "", html`type="password" autocomplete="new-password" placeholder="${hasKey ? "Salvată" : "Din contul Innoship"}"`) : ""}
        ${fieldInput("options.location", "Locația (depozitul din Innoship)", values.location)}
        ${fieldInput("options.courierId", "Curier (opțional, id Innoship)", values.courierId, html`type="number" min="1" step="1" placeholder="Innoship alege"`)}
        ${fieldInput("options.serviceId", "Serviciu", values.serviceId ?? 1, html`type="number" min="1" step="1"`)}
      </div>
    </div>`;
}

// Câmpurile numerice goale ajung la validare ca null.
const amount = (value) => value == null || String(value).trim() === "" ? null : Number(value);

export async function mount(form, page) {
  const els = refs(form);
  const buttons = refs(form, "data-action");
  const named = (name) => form.elements.namedItem(name);
  const feedback = (name) => form.querySelector(`[data-error="${CSS.escape(name)}"]`);
  const editor = els.editor;
  const fieldset = editor.querySelector("fieldset");
  const selector = els.section;
  const nav = [...form.querySelectorAll("[data-section]")];
  const submit = form.querySelector('[type="submit"]');
  const canEdit = form.dataset.canEdit === "true";
  let active = "program";
  let data;
  let saved;
  let dirty = false;
  let pending = false;
  let fresh = 0;
  let webhookVersion = 0;
  let failure = null;

  fitEditorViewport(form, page);

  function showSection(id) {
    active = id;
    selector.value = id;
    for (const button of nav) {
      if (button.dataset.section === id) button.setAttribute("aria-current", "true");
      else button.removeAttribute("aria-current");
    }
    for (const card of els.cards.children) card.hidden = card.dataset.settingsSection !== id;
    editor.scrollTop = 0;
  }

  function carriersInForm() {
    return [...form.querySelectorAll("[data-carrier]")].map((row, i) => {
      const value = (key) => named(`carriers[${i}].${key}`)?.value;
      return {
        id: row.dataset.carrier,
        name: value("name"),
        perParcel: amount(value("perParcel")),
        integration: value("integration"),
        color: Number(value("color")),
        apiKey: value("apiKey") ?? "",
        options: {
          location: value("options.location") ?? "",
          courierId: amount(value("options.courierId")),
          serviceId: amount(value("options.serviceId")),
        },
      };
    });
  }

  function documentInForm() {
    const value = (name) => named(name).value;
    const numeric = ["bigParcels", "bigM3", "maxRouteKm", "maxDetourKm", "maxDetourBigKm", "costPerKm"];
    const company = ["name", "cui", "street", "number", "postalCode"];
    return {
      cutoff: value("cutoff"),
      planningEnd: value("planningEnd"),
      depot: value("depot"),
      ...Object.fromEntries(numeric.map((name) => [name, amount(value(name))])),
      carriers: carriersInForm(),
      company: Object.fromEntries(company.map((name) => [name, value(`company.${name}`)])),
      smallByZone: Object.fromEntries(Object.keys(data.zones).map((id) => [id, value(`smallByZone[${id}]`)])),
    };
  }

  function actions() {
    fieldset.disabled = !canEdit || pending;
    if (!canEdit) return;
    submit.disabled = !data || pending || !dirty;
    buttons.defaults.disabled = !data || pending;
  }

  function trackChanges() {
    const changed = JSON.stringify(documentInForm()) !== saved;
    if (changed !== dirty) els.status.textContent = changed ? "Modificări nesalvate" : "";
    dirty = changed;
    actions();
  }

  async function showWebhook(carriers) {
    const box = els.webhook;
    const version = ++webhookVersion;
    box.hidden = true;
    if (!canEdit || !hasModule("shipping") || !carriers.some((carrier) => carrier.integration === "innoship")) return;
    try {
      const { innoship } = await api("GET", "api/shipments/webhooks");
      if (version !== webhookVersion || page.disposed) return;
      setHtml(box, html`Adresă webhook pentru actualizarea stărilor în Innoship <code class="user-select-all">${innoship}</code>`);
      box.hidden = false;
    } catch {
      // Adresa e disponibilă separat de setările transportatorului.
    }
  }

  function renderCarriers(carriers, small = {}) {
    const options = { ...data.carrier, only: carriers.length === 1 };
    setHtml(els.carriers, html`${carriers.map((carrier, i) => carrierCard(carrier, i, options, canEdit))}`);
    for (const id of Object.keys(data.zones)) {
      const select = named(`smallByZone[${id}]`);
      const chosen = small[id] ?? select.value;
      setHtml(select, html`${carriers.map((carrier) =>
        html`<option value="${carrier.id}"${carrier.id === chosen ? html` selected` : ""}>${carrier.name || "Transportator fără nume"}</option>`)}`);
    }
    showWebhook(carriers);
  }

  function render() {
    const { settings: s, cities, zones, fleet } = data;
    const fields = (body) => html`<div class="app-card-body settings-fields">${body}</div>`;

    setHtml(els.cards, html`
      ${section("program", "Program și depozit", fields(html`
        ${field("cutoff", "Ora limită pentru comenzi", time("cutoff", s.cutoff), "Comenzile primite după această oră intră în planul de mâine.")}
        ${field("planningEnd", "Planul se confirmă până la", time("planningEnd", s.planningEnd))}
        ${field("depot", "Depozit (de unde pleacă mașinile)",
          html`<select class="form-select" id="f-depot" name="depot">${cities.map((city) => html`<option${city === s.depot ? html` selected` : ""}>${city}</option>`)}</select>`)}
      `))}
      ${section("firma", "Firmă", html`
        <div class="app-card-body border-bottom logo-field" data-ref="logo">${logoBlock(s.company, canEdit)}</div>
        ${fields(html`
          ${field("company.name", "Denumirea firmei", text("company.name", s.company.name, html`required`))}
          ${field("company.cui", "CUI (fără RO)", text("company.cui", s.company.cui, html`inputmode="numeric"`), "Apare la expeditor, pe foile coletelor.")}
          ${field("company.street", "Strada depozitului", text("company.street", s.company.street), `Locul de plecare este ${s.depot}.`)}
          ${field("company.number", "Număr", text("company.number", s.company.number))}
          ${field("company.postalCode", "Cod poștal", text("company.postalCode", s.company.postalCode, html`inputmode="numeric"`))}
        `)}
      `)}
      ${section("reguli", "Reguli de planificare", fields(html`
        ${field("bigParcels", "Comandă mare de la (cutii)", number("bigParcels", s.bigParcels), "Comenzile cu palet sunt mereu mari.")}
        ${field("bigM3", "Comandă mare de la (m³)", number("bigM3", s.bigM3, "0.1"))}
        ${field("maxRouteKm", "Cursă maximă pe zi, dus-întors (km)", number("maxRouteKm", s.maxRouteKm), "Mutările manuale pot depăși limita, cu avertisment.")}
        ${field("maxDetourBigKm", "Ocol maxim pentru o comandă mare (km)", number("maxDetourBigKm", s.maxDetourBigKm))}
        ${field("maxDetourKm", "Ocol maxim pentru colete mici (km)", number("maxDetourKm", s.maxDetourKm), "Coletele mici aflate pe traseu pot pleca cu flota proprie.")}
        ${field("costPerKm", "Cost pe km (lei)", number("costPerKm", s.costPerKm, "0.1"))}
      `))}
      ${section("transportatori", "Transportatori", html`
        <div class="app-card-body settings-carriers">
          <div class="invalid-feedback" id="err-carriers" data-error="carriers"></div>
          <div data-ref="carriers"></div>
          <div class="form-text" data-ref="webhook" hidden></div>
        </div>`, canEdit ? html`<button type="button" class="btn btn-sm btn-outline-secondary ms-auto" data-action="carrier-add">Adaugă transportator</button>` : "")}
      ${section("zone", "Transport pe zone", fields(Object.entries(zones).map(([id, name]) =>
        field(`smallByZone[${id}]`, name, html`<select class="form-select" id="f-smallByZone[${id}]" name="smallByZone[${id}]"></select>`))))}
      ${section("flota", "Vehiculele flotei", fleet.length ? html`
        <table class="table app-table settings-fleet align-middle">
          <thead><tr><th scope="col">Mașină</th><th scope="col" class="num">Volum</th><th scope="col" class="num">Spațiu (L × l × h)</th></tr></thead>
          <tbody>${fleet.map((v) => html`
            <tr>
              <td><strong class="mono">${v.plate}</strong><span class="d-block small text-body-secondary">${v.type}</span></td>
              <td class="num">${m3((v.cargo.l * v.cargo.w * v.cargo.h) / 1e6)}</td>
              <td class="num">${num(v.cargo.l / 100, 2)} × ${num(v.cargo.w / 100, 2)} × ${num(v.cargo.h / 100, 2)} m</td>
            </tr>`)}</tbody>
        </table>` : html`<p class="app-card-body mb-0">Nu sunt vehicule în flotă.</p>`)}`);
    renderCarriers(s.carriers, s.smallByZone);
    setCarriers(s.carriers);
    saved = JSON.stringify(documentInForm());
    dirty = false;
    els.loading.hidden = true;
    selector.disabled = false;
    for (const button of nav) button.disabled = false;
    showSection(active);
    actions();
  }

  function sectionFor(name) {
    return (named(name) ?? feedback(name))?.closest("[data-settings-section]")?.dataset.settingsSection;
  }

  function updateErrors() {
    const keys = Object.keys(failure?.fields ?? {});
    const counts = new Map();
    for (const key of keys) {
      const id = sectionFor(key);
      if (id) counts.set(id, (counts.get(id) ?? 0) + 1);
    }
    els.errors.hidden = !failure;
    els.errorText.textContent = failure ? `${failure.message}${keys.length > 1 ? ` ${count(keys.length, "eroare", "erori")}.` : ""}` : "";
    buttons.firstError.hidden = counts.size === 0;
    for (const button of nav) {
      const indicator = button.querySelector("[data-section-errors]");
      const number = counts.get(button.dataset.section) ?? 0;
      indicator.textContent = number ? count(number, "eroare", "erori") : "";
      indicator.hidden = !number;
    }
    for (const option of selector.options) {
      option.dataset.title ??= option.textContent;
      const number = counts.get(option.value);
      option.textContent = number ? `${option.dataset.title} · ${count(number, "eroare", "erori")}` : option.dataset.title;
    }
  }

  function clearFieldError(name) {
    const input = named(name);
    input?.classList.remove("is-invalid");
    input?.removeAttribute("aria-invalid");
    input?.removeAttribute("aria-describedby");
    const target = feedback(name);
    if (target) target.textContent = "";
    if (failure?.fields && Object.hasOwn(failure.fields, name)) {
      delete failure.fields[name];
      if (Object.keys(failure.fields).length === 0) failure = null;
    }
  }

  function firstError() {
    const name = Object.keys(failure?.fields ?? {}).find((field) => sectionFor(field));
    if (!name) return;
    const id = sectionFor(name);
    showSection(id);
    (named(name) ?? document.getElementById(`heading-${id}`))?.focus();
  }

  function showFailure(error) {
    for (const name of Object.keys(failure?.fields ?? {})) clearFieldError(name);
    failure = { message: error.message, fields: { ...error.fields } };
    for (const [name, message] of Object.entries(failure.fields)) {
      const target = feedback(name);
      const input = named(name);
      if (target) target.textContent = message;
      if (!input) continue;
      input.classList.add("is-invalid");
      input.setAttribute("aria-invalid", "true");
      if (target) input.setAttribute("aria-describedby", target.id);
    }
    updateErrors();
  }

  async function save(method) {
    if (!canEdit || pending || !data || (method === "PUT" && !dirty)) return;
    const body = method === "PUT" ? documentInForm() : undefined;
    pending = true;
    actions();
    els.status.textContent = "Se salvează…";
    let failed = false;
    try {
      const result = await api(method, "api/settings", body);
      if (page.disposed) return;
      data = result;
      failure = null;
      render();
      updateErrors();
      els.status.textContent = method === "PUT" ? "Setările au fost salvate." : "Valorile implicite au fost restaurate.";
      refresh();
    } catch (error) {
      if (page.disposed) return;
      failed = true;
      showFailure(error);
      els.status.textContent = dirty ? "Modificări nesalvate" : "";
    } finally {
      pending = false;
      if (!page.disposed) {
        actions();
        if (failed) firstError();
      }
    }
  }

  async function changeLogo(method, file) {
    if (!canEdit || !data || pending) return;
    pending = true;
    actions();
    try {
      let result;
      if (file) {
        const body = new FormData();
        body.append("logo", file);
        const response = await http("api/settings/logo", { method, body, headers: { Accept: "application/json" } });
        result = await response.json().catch(() => ({}));
        if (!response.ok) throw problem(response.status, result);
      } else {
        result = await api(method, "api/settings/logo");
      }
      if (page.disposed) return;
      const { logoFile, logoVersion } = result.settings.company;
      Object.assign(data.settings.company, { logoFile, logoVersion });
      setHtml(els.logo, logoBlock(data.settings.company, canEdit));
      refresh();
      toast(file ? "Logo-ul a fost încărcat." : "Logo-ul a fost șters.");
    } catch (error) {
      const input = els.logo.querySelector('[type="file"]');
      if (input) input.value = "";
      toast(error.message, "danger");
    } finally {
      pending = false;
      if (!page.disposed) actions();
    }
  }

  function updateCarrierList(add, remove) {
    const carriers = carriersInForm();
    if (add) {
      const used = new Set(carriers.map((carrier) => carrier.color));
      const color = Array.from({ length: data.carrier.colors }, (_, n) => n + 1).find((n) => !used.has(n)) ?? 1;
      carriers.push({ id: `nou:${++fresh}`, name: "", perParcel: 0, integration: "manual", color });
    } else {
      if (carriers.length <= 1) return;
      const id = remove.closest("[data-carrier]").dataset.carrier;
      carriers.splice(carriers.findIndex((carrier) => carrier.id === id), 1);
    }
    for (const name of Object.keys(failure?.fields ?? {})) {
      if (name.startsWith("carriers") || name.startsWith("smallByZone[")) clearFieldError(name);
    }
    renderCarriers(carriers);
    updateErrors();
    trackChanges();
    (add ? named(`carriers[${carriers.length - 1}].name`) : buttons.carrierAdd)?.focus();
  }

  form.addEventListener("submit", (event) => {
    event.preventDefault();
    save("PUT");
  });
  selector.addEventListener("change", () => showSection(selector.value));
  // acțiunile care schimbă setările: doar cu drept de editare, după încărcare, fără o salvare în curs
  const editable = (fn) => (...args) => {
    if (canEdit && data && !pending) fn(...args);
  };
  form.addEventListener("click", delegate({
    "[data-section]": (button) => {
      if (data) showSection(button.dataset.section);
    },
    '[data-action="first-error"]': () => firstError(),
    '[data-action="carrier-add"]': editable(() => updateCarrierList(true)),
    '[data-action="carrier-remove"]': editable((button) => updateCarrierList(false, button)),
    '[data-action="defaults"]': editable(() => {
      if (window.confirm("Revii la valorile implicite pentru setările firmei?")) save("DELETE");
    }),
    '[data-action="logo-remove"]': editable(() => {
      if (window.confirm("Ștergi logo-ul firmei?")) changeLogo("DELETE");
    }),
  }));
  form.addEventListener("input", (event) => {
    if (!canEdit || !data || !event.target.name) return;
    const input = event.target;
    clearFieldError(input.name);
    updateErrors();
    if (/^carriers\[\d+\]\.name$/.test(input.name)) {
      const id = input.closest("[data-carrier]").dataset.carrier;
      for (const option of form.querySelectorAll(`select[name^="smallByZone["] option[value="${CSS.escape(id)}"]`)) {
        option.textContent = input.value || "Transportator fără nume";
      }
    }
    trackChanges();
  });
  form.addEventListener("change", delegate({
    '[name^="carriers["][name$="].integration"]': editable((select) => {
      const index = select.name.match(/^carriers\[(\d+)\]/)[1];
      form.querySelector(`[data-integration-for="${index}"]`).hidden = select.value !== "innoship";
      showWebhook(carriersInForm());
    }),
    '[data-action="carrier-color"]': editable((select) => {
      refs(select.closest("[data-carrier]")).dot.className = `method-dot lane-carrier-${select.value}`;
    }),
    '[data-action="logo-upload"]': editable((input) => {
      if (input.files.length) changeLogo("POST", input.files[0]);
    }),
  }));

  page.guard(() => dirty ? "Ai modificări nesalvate la setări. Pleci fără să le salvezi?" : null);
  try {
    data = await api("GET", "api/settings");
    if (!page.disposed) render();
  } catch (error) {
    if (!page.disposed) {
      els.loading.textContent = "Setările nu s-au putut încărca.";
      showFailure(error);
    }
  }
}
