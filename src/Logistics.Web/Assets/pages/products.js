import { api } from "../app/store.js";
import { delegate, refs } from "../app/dom.js";
import { html } from "../app/html.js";
import { actionModal } from "../app/action-modal.js";

// Produsele (Views/Warehouse/Products.cshtml): fișa unui produs (laturile unei bucăți în mm,
// greutatea în kg, câte intră pe un palet), din care se socotește cât încape pe o locație, regula
// de rotație a stocului (FEFO, FIFO …; fără ea, cea din Setări) și importul din CSV (multe fișe
// deodată, toate sau niciuna). Filtrul „Doar fără măsuri” se aplică
// singur. După salvare, pagina se ia din nou de pe server.

const field = (label, name, value, { unit = "", step = "1", hint = "" } = {}) => html`<label class="quantity-field products-field">
  <span>${label}</span>
  <span class="layout-input"><input type="number" class="form-control" name="${name}" value="${value ?? ""}" min="0" step="${step}" inputmode="${step === "1" ? "numeric" : "decimal"}">${unit ? html`<span class="layout-unit">${unit}</span>` : ""}</span>
  ${hint ? html`<small class="text-body-secondary">${hint}</small>` : ""}
</label>`;

// un câmp gol: nu se știe (null), altfel numărul
const valueOf = (data, name) => {
  const text = String(data.get(name) ?? "").trim().replace(",", ".");
  return text === "" ? null : Number(text);
};

// mai multe rânduri greșite într-un import: primele, în mesaj
const withProblems = (request) => request.catch((error) => {
  const problems = error.data?.problems ?? [];
  if (problems.length > 1) error.message = `${error.message} ${problems.slice(1, 6).join(" ")}${problems.length > 6 ? " …" : ""}`;
  throw error;
});

export function mount(root, page) {
  const els = refs(root);
  const rotations = JSON.parse(root.dataset.rotations ?? "[]");
  const standard = rotations.find((rule) => rule.key === root.dataset.defaultRotation) ?? rotations[0];
  const explain = (key) => (rotations.find((rule) => rule.key === key) ?? standard)?.description ?? "";
  const modal = actionModal(els.modal, page, { scrollable: true });

  els.filters?.addEventListener("change", (event) => {
    if (event.target.matches('input[type="checkbox"]')) els.filters.requestSubmit();
  });

  function edit(button) {
    const sheet = JSON.parse(button.closest("[data-product]").dataset.product);
    modal.open({
      title: `Fișa produsului ${sheet.code}`,
      body: html`<div class="products-form">
        <label class="quantity-field products-name"><span>Denumirea</span><input type="text" class="form-control" name="name" value="${sheet.name}" maxlength="120" required></label>
        <label class="quantity-field"><span>Unitatea</span><input type="text" class="form-control mono" name="unit" value="${sheet.unit}" maxlength="10" autocapitalize="characters" required></label>
        <fieldset class="products-size"><legend>O bucată (${sheet.unit})</legend>
          <div class="products-size-fields">
            ${field("Lungimea", "length", sheet.length, { unit: "mm" })}
            ${field("Lățimea", "width", sheet.width, { unit: "mm" })}
            ${field("Înălțimea", "height", sheet.height, { unit: "mm" })}
            ${field("Greutatea", "weight", sheet.weight, { unit: "kg", step: "any" })}
          </div>
        </fieldset>
        ${field("Bucăți pe un palet", "perPallet", sheet.perPallet, { hint: "Paleții de pe o locație: un palet început e un palet." })}
        <label class="quantity-field products-rotation"><span>Rotația stocului</span>
          <select class="form-select" name="rotation" data-rotation>
            <option value="">Implicită, din Setări (${standard?.title ?? "FEFO"})</option>
            ${rotations.map((rule) => html`<option value="${rule.key}" ${rule.key === sheet.rotation ? "selected" : ""}>${rule.title}</option>`)}
          </select>
          <small class="text-body-secondary" data-rotation-help>${explain(sheet.rotation)}</small>
        </label>
      </div>
      <p class="layout-note">Ce lași gol nu se socotește. Cu laturile se vede volumul, cu bucățile pe palet câți paleți ocupă marfa, cu greutatea dacă ține raftul (unde are sarcina dată în Configurație).</p>`,
      submit: "Salvează fișa",
      from: button,
      onSubmit: (data) => modal.send(
        api("PUT", `api/products/${encodeURIComponent(sheet.code)}`, {
          name: String(data.get("name")).trim(),
          unit: String(data.get("unit")).trim(),
          length: valueOf(data, "length"),
          width: valueOf(data, "width"),
          height: valueOf(data, "height"),
          weight: valueOf(data, "weight"),
          perPallet: valueOf(data, "perPallet"),
          rotation: String(data.get("rotation") ?? "") || null,
        }),
        `Fișa produsului ${sheet.code} e salvată.`,
      ),
    });
  }

  function importCsv(button) {
    modal.open({
      title: "Importă fișe din CSV",
      body: html`<p class="layout-note">Antetul: <span class="mono products-header">cod;denumire;um;lungime_mm;latime_mm;inaltime_mm;greutate_kg;buc_pe_palet;rotatie</span> (coloanele, în orice ordine; trebuie doar „cod”). Cu „;” și virgula zecimală, cum salvează Excel. O celulă goală lasă ce era în fișă. La „rotatie”: <span class="mono">${rotations.map((rule) => rule.key).join(", ")}</span> sau <span class="mono">implicit</span> (regula din Setări). „Exportă CSV” dă toate produsele, de completat.</p>
        <input type="file" class="form-control" name="file" accept=".csv,.txt,text/csv" aria-label="Fișierul CSV">
        <label class="quantity-field products-paste"><span>Sau lipește rândurile</span><textarea class="form-control mono" name="text" rows="6" spellcheck="false"></textarea></label>`,
      submit: "Importă",
      from: button,
      focus: 'input[name="file"]',
      onSubmit: async (data) => {
        const file = data.get("file");
        const csv = file && file.size > 0 ? await file.text() : String(data.get("text") ?? "");
        await modal.send(withProblems(api("POST", "api/products/import", { csv })), "Fișele sunt importate.");
      },
    });
  }

  root.addEventListener("click", delegate({
    '[data-action="edit"]': edit,
  }));
  // ce face regula aleasă, sub listă (fereastra e în pagină)
  root.addEventListener("change", (event) => {
    const select = event.target.closest("[data-rotation]");
    if (select) select.parentElement.querySelector("[data-rotation-help]").textContent = explain(select.value);
  });
  // butonul din bara de titlu e în afara paginii (în antet)
  page.on(document, "click", delegate({ '[data-action="import"]': importCsv }));
}
