import { api, refresh } from "../tms/store.js";
import { toast } from "../tms/toast.js";
import { esc, http, m3, num, url } from "../tms/format.js";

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
    <div class="logo-preview">${has ? `<img src="${url(`logo-firma?v=${company.logoVersion}`)}" alt="Logo ${esc(company.name)}">` : '<span class="text-body-secondary small">Niciun logo</span>'}</div>
    <div class="logo-controls">
      <label class="form-label mb-1" for="logo-file">Logo (apare pe dubele din Vehicule)</label>
      <input type="file" class="form-control form-control-sm" id="logo-file" accept="image/png,image/jpeg,image/webp" data-action="logo-upload">
      <div class="form-text">PNG cu fundal transparent arată cel mai bine. PNG, JPG sau WebP, cel mult 2 MB.</div>
      ${has ? '<button type="button" class="btn btn-sm btn-outline-danger mt-2" data-action="logo-remove">Șterge logo-ul</button>' : ""}
    </div>`;
}

export async function mount(form, page) {
  const cards = form.querySelector('[data-ref="cards"]');
  let data;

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
        <header class="tms-card-head"><h2>Firma</h2><span class="small text-body-secondary">logo pe dube, date pentru RO e-Transport</span></header>
        <div class="tms-card-body border-bottom logo-field" data-ref="logo">${logoBlock(s.company)}</div>
        <div class="tms-card-body settings-fields">
          ${field("company.name", "Denumirea firmei", `<input type="text" class="form-control" id="f-company.name" name="company.name" value="${esc(s.company.name)}" required>`)}
          ${field("company.cui", "CUI (fără RO)", `<input type="text" class="form-control" id="f-company.cui" name="company.cui" value="${esc(s.company.cui)}" inputmode="numeric" placeholder="ex. 12345678">`, "Declarantul și organizatorul transportului.")}
          ${field("company.street", "Strada depozitului", `<input type="text" class="form-control" id="f-company.street" name="company.street" value="${esc(s.company.street)}" placeholder="ex. Str. Principală">`, `Locul de plecare: ${esc(s.depot)}.`)}
          ${field("company.number", "Număr", `<input type="text" class="form-control" id="f-company.number" name="company.number" value="${esc(s.company.number)}">`)}
          ${field("company.postalCode", "Cod poștal", `<input type="text" class="form-control" id="f-company.postalCode" name="company.postalCode" value="${esc(s.company.postalCode)}" inputmode="numeric">`)}
        </div>
      </section>

      <section class="tms-card">
        <header class="tms-card-head"><h2>Comenzi mici: platformă de curierat sau curier, pe zone</h2></header>
        <table class="table tms-table align-middle">
          <tbody>
            ${Object.entries(zones)
              .map(
                ([id, name]) => `
                  <tr>
                    <td>${esc(name)}</td>
                    <td style="width: 55%">
                      <select class="form-select form-select-sm" name="small:${id}" aria-label="Metodă pentru ${esc(name)}">
                        <option value="platforma"${s.smallByZone[id] === "platforma" ? " selected" : ""}>Platformă curierat</option>
                        <option value="curier"${s.smallByZone[id] === "curier" ? " selected" : ""}>Curier</option>
                      </select>
                    </td>
                  </tr>`,
              )
              .join("")}
          </tbody>
        </table>
      </section>

      <section class="tms-card">
        <header class="tms-card-head"><h2>Tarife estimate</h2></header>
        <div class="tms-card-body settings-fields">
          ${field("platforma.perParcel", "Platformă curierat: lei / colet", number("platforma.perParcel", s.rates.platforma.perParcel, "0.1"))}
          ${field("curier.perParcel", "Curier: lei / colet", number("curier.perParcel", s.rates.curier.perParcel, "0.1"))}
        </div>
        <header class="tms-card-head border-top"><h2>Vehiculele flotei</h2></header>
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
      render();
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
      bigParcels: values.get("bigParcels"),
      bigM3: values.get("bigM3"),
      maxRouteKm: values.get("maxRouteKm"),
      maxDetourKm: values.get("maxDetourKm"),
      maxDetourBigKm: values.get("maxDetourBigKm"),
      costPerKm: values.get("costPerKm"),
      rates: {
        platforma: { perParcel: values.get("platforma.perParcel") },
        curier: { perParcel: values.get("curier.perParcel") },
      },
      company: {
        name: values.get("company.name"),
        cui: values.get("company.cui"),
        street: values.get("company.street"),
        number: values.get("company.number"),
        postalCode: values.get("company.postalCode"),
      },
      smallByZone: Object.fromEntries(Object.keys(data.zones).map((id) => [id, values.get(`small:${id}`)])),
    };

    if (await load(api("PUT", "api/setari", body))) {
      refresh();
      toast("Setările au fost salvate. Propunerile s-au recalculat.");
    }
  });

  form.querySelector('[data-action="defaults"]').addEventListener("click", async () => {
    if (await load(api("DELETE", "api/setari"))) {
      refresh();
      toast("Am pus valorile implicite.");
    }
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
      const response = await http("api/setari/logo", { method: "POST", body, headers: { Accept: "application/json" } });
      const result = await response.json();
      if (!response.ok) throw new Error(result.error ?? "Nu am putut încărca logo-ul.");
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
      showLogo((await api("DELETE", "api/setari/logo")).settings);
      refresh();
      toast("Logo-ul a fost șters.");
    } catch (error) {
      toast(error.message, "danger");
    }
  });

  const resetButton = form.querySelector('[data-action="reset-demo"]');
  resetButton.addEventListener("click", async () => {
    if (!window.confirm("Regenerez datele demo (comenzi, planuri) și șterg mutările și setările?")) return;
    resetButton.disabled = true;
    try {
      await api("POST", "api/demo/reset");
      await load(api("GET", "api/setari"));
      refresh();
      toast("Datele demo au fost regenerate.");
    } catch (error) {
      toast(error.message, "danger");
    } finally {
      resetButton.disabled = false;
    }
  });

  await load(api("GET", "api/setari"));
}
