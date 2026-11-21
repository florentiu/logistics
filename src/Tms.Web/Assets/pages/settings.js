import { api, problem, refresh } from "../tms/store.js";
import { toast } from "../tms/toast.js";
import { esc, hasModule, http, m3, num, setCarriers, url } from "../tms/format.js";

// Setări: regulile după care serverul propune transportul (GET/PUT /api/setari).

const field = (name, label, input, help = "") => `
  <div>
    <label class="form-label" for="f-${name}">${label}</label>
    ${input}
    <div class="invalid-feedback" data-error="${name}"></div>
    ${help ? `<div class="form-text">${help}</div>` : ""}
  </div>`;

const number = (name, value, step = "1") =>
  `<input type="number" class="form-control" id="f-${name}" name="${name}" value="${value}" min="0" step="${step}" required>`;

const time = (name, value) => `<input type="time" class="form-control" id="f-${name}" name="${name}" value="${value}" required>`;

// Logo-ul firmei: previzualizare + încărcare / ștergere (se salvează imediat)
function logoBlock(company) {
  const has = Boolean(company.logoFile);
  return `
    <div class="logo-preview">${has ? `<img src="${url(`company-logo?v=${company.logoVersion}`)}" alt="Logo ${esc(company.name)}">` : '<span class="text-body-secondary small">Niciun logo</span>'}</div>
    <div class="logo-controls">
      <label class="form-label mb-1" for="logo-file">Logo (apare pe dubele din Vehicule)</label>
      <input type="file" class="form-control form-control-sm" id="logo-file" accept="image/png,image/jpeg,image/webp" data-action="logo-upload">
      <div class="form-text">PNG cu fundal transparent arată cel mai bine. PNG, JPG sau WebP, cel mult 2 MB.</div>
      ${has ? '<button type="button" class="btn btn-sm btn-outline-danger mt-2" data-action="logo-remove">Șterge logo-ul</button>' : ""}
    </div>`;
}

// Transportatorii: un rând fiecare. Cheia (id) rămâne la fel când se schimbă numele;
// unul nou are o cheie de pagină („nou:1”), pe care serverul o înlocuiește.
function carrierRow(c, i, options) {
  const integrations = Object.entries(options.integrations)
    .map(([id, label]) => `<option value="${id}"${c.integration === id ? " selected" : ""}>${esc(label)}</option>`)
    .join("");
  const colors = Array.from({ length: options.colors }, (_, n) => n + 1)
    .map((n) => `<option value="${n}"${c.color === n ? " selected" : ""}>Culoarea ${n}</option>`)
    .join("");
  return `
    <tr data-carrier="${esc(c.id)}">
      <td>
        <div class="d-flex align-items-center gap-2">
          <span class="method-dot lane-carrier-${c.color}" data-ref="dot"></span>
          <input type="text" class="form-control form-control-sm" name="carriers[${i}].name" value="${esc(c.name)}" maxlength="60" aria-label="Numele transportatorului" required>
        </div>
        <div class="invalid-feedback" data-error="carriers[${i}].name"></div>
      </td>
      <td style="width: 120px">
        <input type="number" class="form-control form-control-sm" name="carriers[${i}].perParcel" value="${c.perParcel}" min="0" step="0.1" aria-label="Lei pe colet" required>
        <div class="invalid-feedback" data-error="carriers[${i}].perParcel"></div>
      </td>
      <td><select class="form-select form-select-sm" name="carriers[${i}].integration" aria-label="Integrare">${integrations}</select></td>
      <td style="width: 140px"><select class="form-select form-select-sm" name="carriers[${i}].color" aria-label="Culoare" data-action="carrier-color">${colors}</select></td>
      <td class="text-end"><button type="button" class="btn btn-sm btn-outline-danger" data-action="carrier-remove" title="Șterge transportatorul"${options.only ? " disabled" : ""}>Șterge</button></td>
    </tr>
    ${integrationRow(c, i, options)}`;
}

// Ce cere Innoship: cheia API (secretă: se trimite doar dacă o schimbi), locația din
// contul Innoship (de unde pleacă coletele) și, opțional, curierul și serviciul.
function integrationRow(c, i, options) {
  const o = c.options ?? {};
  const hasKey = Boolean(options.apiKeys?.[c.id]);
  const input = (key, label, value, attrs = "") => `
    <div>
      <label class="form-label small mb-1" for="c${i}-${key}">${label}</label>
      <input class="form-control form-control-sm" id="c${i}-${key}" name="carriers[${i}].${key}" value="${esc(value ?? "")}" ${attrs}>
      <div class="invalid-feedback" data-error="carriers[${i}].${key}"></div>
    </div>`;
  return `
    <tr class="carrier-integration" data-integration-for="${i}"${c.integration === "innoship" ? "" : " hidden"}>
      <td colspan="5">
        <div class="carrier-integration-fields">
          ${input("apiKey", "Cheia API Innoship", "", `type="password" autocomplete="new-password" placeholder="${hasKey ? "salvată; lasă gol ca să rămână" : "din contul Innoship"}"`)}
          ${input("options.location", "Locația (depozitul din Innoship)", o.location)}
          ${input("options.courierId", "Curier (opțional, id Innoship)", o.courierId, 'type="number" min="1" step="1" placeholder="Innoship alege"')}
          ${input("options.serviceId", "Serviciu", o.serviceId ?? 1, 'type="number" min="1" step="1"')}
        </div>
      </td>
    </tr>`;
}

// un câmp numeric gol pleacă null (serverul cere să fie completat), nu 0
const amount = (value) => (value === undefined || value === null || String(value).trim() === "" ? null : Number(value));
const whole = amount;

export async function mount(form, page) {
  const cards = form.querySelector('[data-ref="cards"]');
  let data;
  let fresh = 0; // cheile de pagină pentru transportatorii noi

  /** Transportatorii, cum sunt acum în formular. */
  function carriersInForm() {
    return [...form.querySelectorAll("[data-carrier]")].map((row, i) => ({
      id: row.dataset.carrier,
      name: form.querySelector(`[name="carriers[${i}].name"]`).value,
      perParcel: amount(form.querySelector(`[name="carriers[${i}].perParcel"]`).value),
      integration: form.querySelector(`[name="carriers[${i}].integration"]`).value,
      color: Number(form.querySelector(`[name="carriers[${i}].color"]`).value),
      apiKey: form.querySelector(`[name="carriers[${i}].apiKey"]`)?.value ?? "",
      options: {
        location: form.querySelector(`[name="carriers[${i}].options.location"]`)?.value ?? "",
        courierId: whole(form.querySelector(`[name="carriers[${i}].options.courierId"]`)?.value),
        serviceId: whole(form.querySelector(`[name="carriers[${i}].options.serviceId"]`)?.value),
      },
    }));
  }

  /** Adresa de webhook, de pus în contul Innoship (doar dacă un transportator folosește Innoship). */
  async function showWebhook(carriers) {
    const box = form.querySelector('[data-ref="webhook"]');
    if (!box) return;
    box.hidden = true;
    if (!hasModule("shipping") || !carriers.some((c) => c.integration === "innoship")) return;
    try {
      const { innoship } = await api("GET", "api/shipments/webhooks");
      box.innerHTML = `Stările vin singure dacă pui în contul Innoship adresa de webhook: <code class="user-select-all">${esc(innoship)}</code>`;
      box.hidden = false;
    } catch {
      // doar administratorul vede adresa
    }
  }

  /** Lista transportatorilor și alegerile din zone, după o schimbare (adăugare, ștergere, nume). */
  function renderCarriers(carriers, small) {
    const options = { ...data.carrier, only: carriers.length === 1 };
    form.querySelector('[data-ref="carriers"]').innerHTML = carriers.map((c, i) => carrierRow(c, i, options)).join("");
    for (const [id] of Object.entries(data.zones)) {
      const select = form.querySelector(`[name="smallByZone[${id}]"]`);
      const chosen = small[id] ?? select?.value;
      select.innerHTML = carriers
        .map((c) => `<option value="${esc(c.id)}"${c.id === chosen ? " selected" : ""}>${esc(c.name || "Transportator fără nume")}</option>`)
        .join("");
    }
  }

  function render() {
    const { settings: s, cities, zones, fleet } = data;

    cards.innerHTML = `
      <section class="tms-card">
        <header class="tms-card-head"><h2>Program și depozit</h2></header>
        <div class="tms-card-body settings-fields">
          ${field("cutoff", "Ora limită pentru comenzi", time("cutoff", s.cutoff), "Ce intră după, merge în planul de mâine.")}
          ${field("planningEnd", "Planul se confirmă până la", time("planningEnd", s.planningEnd), "Între cele două ore se face planificarea.")}
          ${field(
            "depot",
            "Depozit (de unde pleacă mașinile)",
            `<select class="form-select" id="f-depot" name="depot">${cities.map((c) => `<option${c === s.depot ? " selected" : ""}>${esc(c)}</option>`).join("")}</select>`,
          )}
        </div>
      </section>

      <section class="tms-card">
        <header class="tms-card-head"><h2>Flota proprie: comenzi mari + ce e pe drum</h2></header>
        <div class="tms-card-body settings-fields">
          ${field("bigParcels", "Comandă mare de la (cutii)", number("bigParcels", s.bigParcels), "Comenzile cu palet sunt mereu mari.")}
          ${field("bigM3", "… sau de la (m³)", number("bigM3", s.bigM3, "0.1"))}
          ${field("maxRouteKm", "Cursă maximă pe zi, dus-întors (km)", number("maxRouteKm", s.maxRouteKm), "Automat nu se trece de limită; mutările manuale pot trece, cu avertisment.")}
          ${field("maxDetourBigKm", "Ocol maxim pentru o comandă mare (km)", number("maxDetourBigKm", s.maxDetourBigKm), "Mai departe de cursă, pornește altă mașină sau rămâne la decizia ta.")}
          ${field("maxDetourKm", "Ocol maxim pentru colete mici (km)", number("maxDetourKm", s.maxDetourKm), "Coletele mici de pe drumul mașinii merg cu ea, nu prin curier.")}
          ${field("costPerKm", "Cost pe km (lei)", number("costPerKm", s.costPerKm, "0.1"))}
        </div>
      </section>

      <section class="tms-card">
        <header class="tms-card-head"><h2>Firma</h2><span class="small text-body-secondary">logo pe dube, expeditorul de pe foile coletelor</span></header>
        <div class="tms-card-body border-bottom logo-field" data-ref="logo">${logoBlock(s.company)}</div>
        <div class="tms-card-body settings-fields">
          ${field("company.name", "Denumirea firmei", `<input type="text" class="form-control" id="f-company.name" name="company.name" value="${esc(s.company.name)}" required>`)}
          ${field("company.cui", "CUI (fără RO)", `<input type="text" class="form-control" id="f-company.cui" name="company.cui" value="${esc(s.company.cui)}" inputmode="numeric" placeholder="ex. 12345678">`, "Apare la expeditor, pe foile coletelor.")}
          ${field("company.street", "Strada depozitului", `<input type="text" class="form-control" id="f-company.street" name="company.street" value="${esc(s.company.street)}" placeholder="ex. Str. Principală">`, `Locul de plecare: ${esc(s.depot)}.`)}
          ${field("company.number", "Număr", `<input type="text" class="form-control" id="f-company.number" name="company.number" value="${esc(s.company.number)}">`)}
          ${field("company.postalCode", "Cod poștal", `<input type="text" class="form-control" id="f-company.postalCode" name="company.postalCode" value="${esc(s.company.postalCode)}" inputmode="numeric">`)}
        </div>
      </section>

      <section class="tms-card settings-wide">
        <header class="tms-card-head">
          <h2>Transportatori</h2><span class="caps">pe unde pleacă ce nu duce flota</span>
          <button type="button" class="btn btn-sm btn-outline-secondary ms-auto" data-action="carrier-add">Adaugă transportator</button>
        </header>
        <table class="table tms-table align-middle carriers-table">
          <thead><tr><th style="min-width: 220px">Nume</th><th>Lei / colet</th><th>Integrare</th><th>Culoare</th><th></th></tr></thead>
          <tbody data-ref="carriers"></tbody>
        </table>
        <div class="invalid-feedback d-block px-3 pb-2" data-error="carriers"></div>
        <div class="form-text px-3 pb-2" data-ref="webhook" hidden></div>
        <header class="tms-card-head border-top"><h2>Comenzi mici, pe zone</h2><span class="caps">prin ce transportator pleacă</span></header>
        <table class="table tms-table align-middle">
          <tbody>
            ${Object.entries(zones)
              .map(
                ([id, name]) => `
                  <tr>
                    <td>${esc(name)}</td>
                    <td style="width: 55%">
                      <select class="form-select form-select-sm" name="smallByZone[${id}]" aria-label="Transportator pentru ${esc(name)}"></select>
                      <div class="invalid-feedback" data-error="smallByZone[${id}]"></div>
                    </td>
                  </tr>`,
              )
              .join("")}
          </tbody>
        </table>
      </section>

      <section class="tms-card">
        <header class="tms-card-head"><h2>Vehiculele flotei</h2></header>
        <table class="table tms-table">
          <thead><tr><th>Mașină</th><th>Tip</th><th class="num">Volum</th><th class="num">Spațiu (L × l × h)</th></tr></thead>
          <tbody>
            ${fleet
              .map(
                (v) => `
                  <tr>
                    <td class="fw-semibold">${esc(v.plate)}</td>
                    <td>${esc(v.type)}</td>
                    <td class="num">${m3((v.cargo.l * v.cargo.w * v.cargo.h) / 1e6)}</td>
                    <td class="num">${num(v.cargo.l / 100, 2)} × ${num(v.cargo.w / 100, 2)} × ${num(v.cargo.h / 100, 2)} m</td>
                  </tr>`,
              )
              .join("")}
          </tbody>
        </table>
      </section>`;
  }

  function renderAll() {
    render();
    renderCarriers(data.settings.carriers, data.settings.smallByZone);
    setCarriers(data.settings.carriers);
    showWebhook(data.settings.carriers);
  }

  function showErrors(fields = {}) {
    form.querySelectorAll(".is-invalid").forEach((el) => el.classList.remove("is-invalid"));
    for (const [name, message] of Object.entries(fields)) {
      form.querySelector(`[name="${name}"]`)?.classList.add("is-invalid");
      const feedback = form.querySelector(`[data-error="${name}"]`);
      if (feedback) feedback.textContent = message;
    }
  }

  async function load(request) {
    try {
      data = await request;
      renderAll();
      return true;
    } catch (error) {
      showErrors(error.fields);
      toast(error.message, "danger");
      return false;
    }
  }

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const values = new FormData(form);
    const body = {
      cutoff: values.get("cutoff"),
      planningEnd: values.get("planningEnd"),
      depot: values.get("depot"),
      bigParcels: amount(values.get("bigParcels")),
      bigM3: amount(values.get("bigM3")),
      maxRouteKm: amount(values.get("maxRouteKm")),
      maxDetourKm: amount(values.get("maxDetourKm")),
      maxDetourBigKm: amount(values.get("maxDetourBigKm")),
      costPerKm: amount(values.get("costPerKm")),
      carriers: carriersInForm(),
      company: {
        name: values.get("company.name"),
        cui: values.get("company.cui"),
        street: values.get("company.street"),
        number: values.get("company.number"),
        postalCode: values.get("company.postalCode"),
      },
      smallByZone: Object.fromEntries(Object.keys(data.zones).map((id) => [id, values.get(`smallByZone[${id}]`)])),
    };

    if (await load(api("PUT", "api/settings", body))) {
      refresh();
      toast("Setările au fost salvate. Propunerile s-au recalculat.");
    }
  });

  form.querySelector('[data-action="defaults"]').addEventListener("click", async () => {
    if (await load(api("DELETE", "api/settings"))) {
      refresh();
      toast("Am pus valorile implicite.");
    }
  });

  // ---------- Transportatori ----------

  form.addEventListener("click", (e) => {
    const add = e.target.closest('[data-action="carrier-add"]');
    const remove = e.target.closest('[data-action="carrier-remove"]');
    if (!add && !remove) return;
    const carriers = carriersInForm();
    if (add) {
      const used = new Set(carriers.map((c) => c.color));
      const color = Array.from({ length: data.carrier.colors }, (_, n) => n + 1).find((n) => !used.has(n)) ?? 1;
      fresh += 1;
      carriers.push({ id: `nou:${fresh}`, name: "", perParcel: 0, integration: "manual", color });
    } else {
      const id = remove.closest("[data-carrier]").dataset.carrier;
      carriers.splice(carriers.findIndex((c) => c.id === id), 1);
    }
    renderCarriers(carriers, {});
    if (add) form.querySelector(`[name="carriers[${carriers.length - 1}].name"]`)?.focus();
  });

  // numele și culoarea se văd pe loc (în zone și în punctul de culoare)
  form.addEventListener("input", (e) => {
    const match = e.target.name?.match(/^carriers\[(\d+)\]\.name$/);
    if (!match) return;
    const id = e.target.closest("[data-carrier]").dataset.carrier;
    form.querySelectorAll(`select[name^="smallByZone["] option[value="${CSS.escape(id)}"]`).forEach((o) => (o.textContent = e.target.value || "Transportator fără nume"));
  });
  form.addEventListener("change", (e) => {
    const integration = e.target.name?.match(/^carriers\[(\d+)\]\.integration$/);
    if (integration) {
      form.querySelector(`[data-integration-for="${integration[1]}"]`).hidden = e.target.value !== "innoship";
      showWebhook(carriersInForm());
      return;
    }
    if (!e.target.matches('[data-action="carrier-color"]')) return;
    e.target.closest("[data-carrier]").querySelector('[data-ref="dot"]').className = `method-dot lane-carrier-${e.target.value}`;
  });

  // ---------- Logo ----------

  function showLogo(settings) {
    data.settings.company.logoFile = settings.company.logoFile;
    data.settings.company.logoVersion = settings.company.logoVersion;
    const block = form.querySelector('[data-ref="logo"]');
    if (block) block.innerHTML = logoBlock(data.settings.company);
  }

  form.addEventListener("change", async (e) => {
    if (!e.target.matches('[data-action="logo-upload"]') || !e.target.files.length) return;
    const body = new FormData();
    body.append("logo", e.target.files[0]);
    try {
      const response = await http("api/settings/logo", { method: "POST", body, headers: { Accept: "application/json" } });
      const result = await response.json().catch(() => ({}));
      if (!response.ok) throw problem(response.status, result);
      showLogo(result.settings);
      refresh();
      toast("Logo-ul a fost încărcat. Îl vezi pe dube în Vehicule.");
    } catch (error) {
      e.target.value = "";
      toast(error.message, "danger");
    }
  });

  form.addEventListener("click", async (e) => {
    if (!e.target.closest('[data-action="logo-remove"]')) return;
    if (!window.confirm("Ștergi logo-ul firmei?")) return;
    try {
      showLogo((await api("DELETE", "api/settings/logo")).settings);
      refresh();
      toast("Logo-ul a fost șters.");
    } catch (error) {
      toast(error.message, "danger");
    }
  });

  await load(api("GET", "api/settings"));
}
