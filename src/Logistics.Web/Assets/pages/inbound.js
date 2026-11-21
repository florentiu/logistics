import { Modal } from "bootstrap";
import { api } from "../app/store.js";
import { count, esc } from "../app/format.js";
import { fitEditorViewport } from "../app/editor-viewport.js";
import { toast } from "../app/toast.js";
import { visit } from "../navigator.js";

// Sosiri: listele vin gata de pe server. Aici: filtrele se aplică singure, pașii unei
// sosiri (a sosit, la rampă, a plecat, anulare, diferențe lămurite) trec printr-o
// fereastră, iar pe pagina de recepție diferențele se calculează pe loc.

const reload = () => visit(window.location.href);

export function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);

  // filtrele: ziua (și orice select) se aplică la schimbare
  const filters = ref("filters");
  filters?.addEventListener("change", (e) => {
    if (e.target.matches('select, input[type="date"]')) filters.requestSubmit();
  });

  const modalEl = ref("modal");
  if (modalEl) actions(root, page, modalEl, ref);

  const form = ref("receive-form");
  if (form && form.querySelector("input")) receiving(form, ref, page);

  const receiptFilter = ref("receipt-filter");
  if (receiptFilter) {
    const lines = [...root.querySelectorAll("#receipt-lines [data-line]")];
    const countLabel = ref("receipt-count");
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

/** Pașii din listă și din neconformități, printr-o fereastră. */
function actions(root, page, modalEl, ref) {
  if (root.classList.contains("issues-page")) {
    modalEl.querySelector(".modal-dialog").classList.add("modal-dialog-scrollable");
    fitEditorViewport(modalEl, page);
  }
  const modal = new Modal(modalEl);
  page.cleanup(() => modal.dispose());
  const docks = (root.dataset.docks ?? "").split(",").filter(Boolean);
  let submit = null;

  function open(title, body, label, onSubmit) {
    ref("modal-title").textContent = title;
    ref("modal-body").innerHTML = body;
    ref("modal-submit").textContent = label;
    ref("modal-submit").disabled = false;
    submit = onSubmit;
    modal.show();
    modalEl.addEventListener("shown.bs.modal", () => modalEl.querySelector("input, select, textarea")?.focus(), { once: true });
  }

  // după pas, lista se ia din nou de pe server; cu fereastra deschisă, abia după ce s-a
  // închis de tot (altfel fundalul ei ar rămâne în pagină)
  async function step(request, message) {
    const feedback = ref("modal-error");
    const button = ref("modal-submit");
    if (feedback) {
      feedback.hidden = true;
      button.disabled = true;
    }
    try {
      await request;
      toast(message, "success");
      if (modalEl.classList.contains("show")) {
        modalEl.addEventListener("hidden.bs.modal", reload, { once: true });
        modal.hide();
      } else {
        reload();
      }
    } catch (error) {
      if (feedback) {
        feedback.textContent = error.message;
        feedback.hidden = false;
        feedback.scrollIntoView({ block: "nearest" });
        button.disabled = false;
      } else {
        toast(error.message, "danger");
      }
    }
  }

  ref("modal-form").addEventListener("submit", (e) => {
    e.preventDefault();
    if (!ref("modal-submit").disabled) submit?.(new FormData(e.target));
  });

  root.addEventListener("click", (e) => {
    const button = e.target.closest("[data-action]");
    const row = button?.closest("[data-arrival]");
    if (!button || !row) return;
    const { arrival: id, number, plate = "", dock = "" } = row.dataset;

    switch (button.dataset.action) {
      case "check-in":
        open(
          `${number} a sosit la poartă`,
          `<label class="form-label" for="plate">Numărul de înmatriculare</label>
           <input type="text" class="form-control mono" id="plate" name="plate" maxlength="20" value="${esc(plate)}" autocomplete="off" required>`,
          "A sosit",
          (data) => step(api("POST", `api/arrivals/${id}/check-in`, { plate: data.get("plate") }), `${number}: camionul e la poartă.`),
        );
        break;
      case "dock":
        open(
          `${number} trage la rampă`,
          `<label class="form-label" for="dock">Rampa</label>
           <select class="form-select" id="dock" name="dock">${docks.map((d) => `<option value="${d}"${d === dock ? " selected" : ""}>Rampa ${d}${d === dock ? " (programată)" : ""}</option>`).join("")}</select>
           <div class="form-text">Descărcarea începe acum; recepția se face din pagina sosirii.</div>`,
          "La rampă",
          (data) => step(api("POST", `api/arrivals/${id}/dock`, { dock: Number(data.get("dock")) }), `${number}: la rampa ${data.get("dock")}.`),
        );
        break;
      case "cancel":
        open(`Anulezi avizul ${number}?`, "<p class=\"mb-0\">Camionul nu mai vine. Avizul rămâne în listă, anulat.</p>", "Anulează avizul", () =>
          step(api("POST", `api/arrivals/${id}/cancel`), `${number}: aviz anulat.`),
        );
        break;
      case "depart":
        step(api("POST", `api/arrivals/${id}/depart`), `${number}: camionul a plecat.`);
        break;
      case "resolve": {
        const supplier = row.querySelector('[data-ref="issue-supplier"]').textContent;
        const lines = row.querySelector(".issue-lines").outerHTML;
        modalEl.addEventListener("hidden.bs.modal", () => button.focus({ preventScroll: true }), { once: true });
        open(
          `Rezolvă avizul ${number}`,
          `<p class="text-body-secondary mb-2">${esc(supplier)}</p>
           ${lines}
           <div class="mt-3">
             <label class="form-label" for="issue-note">Cum s-a rezolvat</label>
             <textarea class="form-control" id="issue-note" name="note" rows="3" minlength="3" maxlength="200" required></textarea>
           </div>
           <p class="alert alert-danger mt-3 mb-0" role="alert" data-ref="modal-error" hidden></p>`,
          "Salvează rezolvarea",
          (data) => step(api("POST", `api/arrivals/${id}/resolve`, { note: data.get("note") }), `${number}: diferențe lămurite.`),
        );
        break;
      }
    }
  });
}

/** Recepția: diferența fiecărui produs, pe loc, și trimiterea cantităților. */
function receiving(form, ref, page) {
  fitEditorViewport(form, page);
  const rows = [...form.querySelectorAll("[data-line]")];
  const nextIssue = ref("next-issue");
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
      const cell = row.querySelector('[data-ref="issue"]');
      cell.textContent = parts.length ? parts.join(", ") : "—";
      cell.classList.toggle("text-danger", parts.length > 0);
      cell.classList.toggle("cell-muted", parts.length === 0);
      return parts.length > 0;
    });
    nextIssue.hidden = issues.length === 0;
    ref("summary").textContent = issues.length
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

  let saved = false;
  // cantitățile scrise de mână (altele decât cele anunțate) nu se pierd fără întrebare
  page.guard(() => (!saved && rows.some((row) => difference(row).length) ? "Recepția nu e confirmată. Pleci fără să o confirmi?" : null));

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const lines = Object.fromEntries(rows.map((row) => [row.dataset.line, { received: value(row, "received"), damaged: value(row, "damaged") }]));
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
