import { api } from "../app/store.js";
import { delegate, refs } from "../app/dom.js";
import { actionModal, step } from "../app/action-modal.js";
import { html } from "../app/html.js";
import { toast } from "../app/toast.js";

// Expedieri: lista și meniul de stări vin gata de pe server. Aici: filtrele se aplică
// singure, iar acțiunile unui rând (AWB, altă stare, lămurirea, pașii) trec printr-o fereastră.
// După un pas, lista se ia din nou de pe server (stările și meniul lor se calculează acolo); la
// fel când transportatorul n-a dat un răspuns clar: rândul arată cererea rămasă, cu „Lămurește”.

export function mount(root, page) {
  const { filters, modal: modalEl } = refs(root);
  const modal = actionModal(modalEl, page);

  filters.addEventListener("change", (e) => {
    if (e.target.matches("select")) filters.requestSubmit();
  });

  // acțiunile unui rând primesc expedierea (id) și comanda ei
  const onRow = (fn) => (button) => {
    const { shipment: id, order } = button.closest("[data-shipment]").dataset;
    return fn(button, { id, order });
  };

  root.addEventListener("click", delegate({
    '[data-action="track"]': (button) => step(button, api("POST", "api/shipments/track"),
      ({ changed }) => (changed ? `${changed} ${changed === 1 ? "expediere și-a" : "expedieri și-au"} schimbat starea.` : "Nicio stare nouă de la transportatori."),
      { again: ({ changed }) => changed > 0 }),
    '[data-shipment] [data-action="generate"]': onRow((button, { id, order }) =>
      step(button, api("POST", `api/shipments/${id}/generate`), ({ shipment }) => `AWB ${shipment.awb} generat pentru ${order}.`,
        { busy: "Se generează…" })),
    '[data-shipment] [data-action="resolve"]': onRow((button, { id, order }) => {
      const book = button.dataset.kind === "book";
      modal.open({
        title: book ? `Generarea AWB-ului pentru ${order}` : `Anularea AWB-ului pentru ${order}`,
        body: html`<p class="small">Transportatorul n-a dat un răspuns clar. Verifică în contul lui ce s-a întâmplat cu
           ${book ? "AWB-ul acestei comenzi" : "AWB-ul acesta"}, apoi spune aici.</p>
         <div class="form-check">
           <input class="form-check-input" type="radio" name="done" id="done-yes" value="yes" required>
           <label class="form-check-label" for="done-yes">${book ? "S-a generat, cu AWB-ul:" : "S-a anulat"}</label>
         </div>
         ${book ? html`<input type="text" class="form-control mono my-2" name="awb" maxlength="40" autocomplete="off" aria-label="AWB-ul găsit la transportator">` : ""}
         <div class="form-check">
           <input class="form-check-input" type="radio" name="done" id="done-no" value="no">
           <label class="form-check-label" for="done-no">${book ? "Nu s-a generat" : "Nu s-a anulat"}</label>
         </div>`,
        from: button,
        onSubmit: (data) =>
          modal.send(
            api("POST", `api/shipments/${id}/resolve`, { done: data.get("done") === "yes", awb: data.get("awb") || null }),
            `${order}: lămurită.`,
          ),
      });
    }),
    '[data-shipment] [data-action="awb"]': onRow((button, { id, order }) => {
      modal.open({
        title: `AWB pentru ${order}`,
        body: html`<label class="form-label" for="awb">AWB-ul de la transportator</label>
         <input type="text" class="form-control mono" id="awb" name="awb" maxlength="40" autocomplete="off" required>
         <div class="form-text">Litere, cifre și liniuță. După AWB, expedierea trece în „AWB generat”.</div>`,
        from: button,
        onSubmit: (data) => modal.send(api("PUT", `api/shipments/${id}/awb`, { awb: data.get("awb") }), `AWB salvat pentru ${order}.`),
      });
    }),
    '[data-shipment] [data-action="status"]': onRow((button, { id, order }) => {
      const status = button.dataset.status;
      modal.open({
        title: `${order} → ${button.dataset.title}`,
        body: html`<label class="form-label" for="note">Notă (opțional)</label>
         <input type="text" class="form-control" id="note" name="note" maxlength="200" placeholder="de exemplu: adresă greșită, sună înainte">`,
        from: button,
        onSubmit: (data) => modal.send(api("POST", `api/shipments/${id}/status`, { status, note: data.get("note") }), `${order}: ${button.dataset.title}.`),
      });
    }),
    '[data-shipment] [data-action="events"]': onRow(async (button, { id, order }) => {
      try {
        const { events } = await api("GET", `api/shipments/${id}/events`);
        const source = { manual: "de mână", plan: "din plan", carrier: "de la transportator" };
        modal.open({
          title: `Pașii expedierii ${order}`,
          body: html`<ol class="ship-events">${events.map((ev) => html`<li><span class="mono">${new Date(ev.at).toLocaleString("ro-RO", { timeZone: "Europe/Bucharest", day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit" })}</span> <strong>${ev.status}</strong>${ev.note ? ` · ${ev.note}` : ""} <span class="cell-muted">(${source[ev.source] ?? ev.source})</span></li>`)}</ol>`,
          from: button,
        });
      } catch (error) {
        toast(error.message, "danger");
      }
    }),
  }));
}
