import { api } from "../app/store.js";
import { count } from "../app/format.js";
import { delegate, refs } from "../app/dom.js";
import { actionModal, step } from "../app/action-modal.js";
import { appendHtml, html, raw } from "../app/html.js";
import { fitEditorViewport } from "../app/editor-viewport.js";
import { toast } from "../app/toast.js";
import { visit } from "../navigator.js";

// Sosiri: listele vin gata de pe server. Aici: filtrele se aplică singure, pașii unei
// sosiri (a sosit, la rampă, anulare, diferențe lămurite) trec printr-o fereastră, „A plecat”
// direct, iar pe pagina de recepție diferențele se calculează pe loc.

export function mount(root, page) {
  const els = refs(root);

  // filtrele: ziua (și orice select) se aplică la schimbare
  const filters = els.filters;
  filters?.addEventListener("change", (e) => {
    if (e.target.matches('select, input[type="date"]')) filters.requestSubmit();
  });

  if (els.modal) actions(root, page, els.modal);

  const form = els.receiveForm;
  if (form && form.querySelector("input")) receiving(form, els, page);

  const receiptFilter = els.receiptFilter;
  if (receiptFilter) {
    const lines = [...root.querySelectorAll("#receipt-lines [data-line]")];
    const countLabel = els.receiptCount;
    const filterReceipt = () => {
      let visible = 0;
      for (const line of lines) {
        line.hidden = receiptFilter.checked && line.dataset.hasIssue !== "true";
        if (!line.hidden) visible++;
      }
      countLabel.textContent = visible.toLocaleString("ro-RO");
    };
    receiptFilter.addEventListener("change", filterReceipt);
    filterReceipt();
  }
}

/** Pașii din listă și din neconformități: prin fereastră, iar „A plecat” direct. */
function actions(root, page, modalEl) {
  const modal = actionModal(modalEl, page, { scrollable: root.classList.contains("issues-page") });
  const docks = (root.dataset.docks ?? "").split(",").filter(Boolean);

  // acțiunile unui aviz primesc rândul lui și datele de pe el
  const onRow = (fn) => (button) => {
    const row = button.closest("[data-arrival]");
    const { arrival: id, number, plate = "", dock = "" } = row.dataset;
    return fn(button, { row, id, number, plate, dock });
  };

  root.addEventListener("click", delegate({
    '[data-arrival] [data-action="check-in"]': onRow((button, { id, number, plate }) => {
      modal.open({
        title: `${number} a sosit la poartă`,
        body: html`<label class="form-label" for="plate">Numărul de înmatriculare</label>
         <input type="text" class="form-control mono" id="plate" name="plate" maxlength="20" value="${plate}" autocomplete="off" required>`,
        submit: "A sosit",
        from: button,
        onSubmit: (data) => modal.send(api("POST", `api/arrivals/${id}/check-in`, { plate: data.get("plate") }), `${number}: camionul e la poartă.`),
      });
    }),
    '[data-arrival] [data-action="dock"]': onRow((button, { id, number, dock }) => {
      modal.open({
        title: `${number} trage la rampă`,
        body: html`<label class="form-label" for="dock">Rampa</label>
         <select class="form-select" id="dock" name="dock">${docks.map((d) => html`<option value="${d}"${d === dock ? html` selected` : ""}>Rampa ${d}${d === dock ? " (programată)" : ""}</option>`)}</select>
         <div class="form-text">Descărcarea începe acum; recepția se face din pagina sosirii.</div>`,
        submit: "La rampă",
        from: button,
        onSubmit: (data) => modal.send(api("POST", `api/arrivals/${id}/dock`, { dock: Number(data.get("dock")) }), `${number}: la rampa ${data.get("dock")}.`),
      });
    }),
    '[data-arrival] [data-action="cancel"]': onRow((button, { id, number }) => {
      modal.open({
        title: `Anulezi avizul ${number}?`,
        body: html`<p class="mb-0">Camionul nu mai vine. Avizul rămâne în listă, anulat.</p>`,
        submit: "Anulează avizul",
        from: button,
        onSubmit: () => modal.send(api("POST", `api/arrivals/${id}/cancel`), `${number}: aviz anulat.`),
      });
    }),
    '[data-arrival] [data-action="depart"]': onRow((button, { id, number }) => {
      step(button, api("POST", `api/arrivals/${id}/depart`), `${number}: camionul a plecat.`);
    }),
    '[data-arrival] [data-action="resolve"]': onRow((button, { row, id, number }) => {
      const supplier = refs(row).issueSupplier.textContent;
      // diferențele, așa cum le-a făcut serverul în rând (escapate acolo)
      const lines = raw(row.querySelector(".issue-lines").outerHTML);
      modal.open({
        title: `Rezolvă avizul ${number}`,
        body: html`<p class="text-body-secondary mb-2">${supplier}</p>
         ${lines}
         <div class="mt-3">
           <label class="form-label" for="issue-note">Cum s-a rezolvat</label>
           <textarea class="form-control" id="issue-note" name="note" rows="3" minlength="3" maxlength="200" required></textarea>
         </div>`,
        submit: "Salvează rezolvarea",
        from: button,
        onSubmit: (data) => modal.send(api("POST", `api/arrivals/${id}/resolve`, { note: data.get("note") }), `${number}: diferențe lămurite.`),
      });
    }),
  }));
}

/** Recepția: diferența fiecărui produs, pe loc, și trimiterea cantităților. */
function receiving(form, els, page) {
  fitEditorViewport(form, page);
  const rows = [...form.querySelectorAll("[data-line]")];
  const nextIssue = els.nextIssue;
  let issues = [];
  let currentIssue = null;
  const value = (row, name) => Number(row.querySelector(`[name="${name}"]`).value || 0);
  const qty = (n) => n.toLocaleString("ro-RO", { maximumFractionDigits: 3 });

  // ca ArrivalLine::issue(): „lipsă 4 BUC, deteriorat 1 BUC”
  function difference(row) {
    const expected = Number(row.dataset.expected);
    const received = value(row, "received");
    const damaged = value(row, "damaged");
    const unit = row.dataset.unit;
    const parts = [];
    if (received < expected) parts.push(`lipsă ${qty(expected - received)} ${unit}`);
    if (received > expected) parts.push(`în plus ${qty(received - expected)} ${unit}`);
    if (damaged > 0) parts.push(`deteriorat ${qty(damaged)} ${unit}`);
    return parts;
  }

  function update() {
    issues = rows.filter((row) => {
      const parts = difference(row);
      const cell = refs(row).issue;
      cell.textContent = parts.length ? parts.join(", ") : "—";
      cell.classList.toggle("text-danger", parts.length > 0);
      cell.classList.toggle("cell-muted", parts.length === 0);
      return parts.length > 0;
    });
    nextIssue.hidden = issues.length === 0;
    els.summary.textContent = issues.length
      ? count(issues.length, "produs cu diferențe", "produse cu diferențe")
      : "Totul a venit cum s-a anunțat.";
  }

  nextIssue.addEventListener("click", () => {
    if (!issues.length) return;
    currentIssue = issues[(issues.indexOf(currentIssue) + 1) % issues.length];
    currentIssue.focus({ preventScroll: true });
    currentIssue.scrollIntoView({ block: "nearest" });
  });

  form.addEventListener("input", update);
  update();

  // „+ Alt lot”: încă un rând de lot; cu mai multe, fiecare are cantitatea lui
  form.addEventListener("click", (event) => {
    const add = event.target.closest('[data-action="add-lot"]');
    const remove = event.target.closest('[data-action="remove-lot"]');
    if (add) {
      const lots = add.closest("[data-lots]");
      const first = lots.querySelector("[data-lot]");
      const copy = first.cloneNode(true);
      for (const input of copy.querySelectorAll("input")) input.value = "";
      appendHtml(copy, html`<button type="button" class="btn btn-sm btn-outline-secondary receive-remove-lot" data-action="remove-lot" aria-label="Scoate lotul">×</button>`);
      add.before(copy);
      showQuantities(lots);
      copy.querySelector('[name="batch"]').focus();
    } else if (remove) {
      const lots = remove.closest("[data-lots]");
      remove.closest("[data-lot]").remove();
      showQuantities(lots);
    }
  });

  function showQuantities(lots) {
    const many = lots.querySelectorAll("[data-lot]").length > 1;
    for (const field of lots.querySelectorAll("[data-lot-quantity]")) field.hidden = !many;
  }

  // loturile unui produs: cele cu număr sau dată; la unul singur, fără cantitate (e toată marfa bună)
  function batches(row) {
    const lots = [...row.querySelectorAll("[data-lot]")]
      .map((lot) => ({
        number: lot.querySelector('[name="batch"]').value.trim().toUpperCase(),
        expires: lot.querySelector('[name="expires"]').value || null,
        quantity: lot.querySelector('[name="lotQuantity"]').value === "" ? null : Number(lot.querySelector('[name="lotQuantity"]').value),
      }))
      .filter((lot) => lot.number || lot.expires);
    if (lots.length === 1) lots[0].quantity = null;
    return lots;
  }

  let saved = false;
  // cantitățile scrise de mână (altele decât cele anunțate) nu se pierd fără întrebare
  page.guard(() => (!saved && rows.some((row) => difference(row).length) ? "Recepția nu e confirmată. Pleci fără să o confirmi?" : null));

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const lines = Object.fromEntries(rows.map((row) => [row.dataset.line, { received: value(row, "received"), damaged: value(row, "damaged"), batches: batches(row) }]));
    const button = form.querySelector('[type="submit"]');
    button.disabled = true;
    try {
      const { arrival } = await api("POST", `api/arrivals/${form.dataset.arrival}/receive`, { lines });
      saved = true;
      toast(arrival.issues ? `${arrival.number} recepționată, cu ${arrival.issues} ${arrival.issues === 1 ? "diferență" : "diferențe"}.` : `${arrival.number} recepționată.`, "success");
      visit(form.dataset.back);
    } catch (error) {
      toast(error.message, "danger");
      button.disabled = false;
    }
  });
}
