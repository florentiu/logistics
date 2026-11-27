import { api } from "../app/store.js";
import { delegate, refs } from "../app/dom.js";
import { actionModal } from "../app/action-modal.js";
import { html, raw } from "../app/html.js";

// Neconformități (celelalte pagini din Sosiri sunt în aplicația React): lista vine gata de pe server,
// iar lămurirea diferențelor trece printr-o fereastră.

export function mount(root, page) {
  const els = refs(root);
  if (els.modal) actions(root, page, els.modal);
}

/** Lămurirea diferențelor unui aviz (neconformitățile), prin fereastră. */
function actions(root, page, modalEl) {
  const modal = actionModal(modalEl, page, { scrollable: true });

  // acțiunile unui aviz primesc rândul lui și datele de pe el
  const onRow = (fn) => (button) => {
    const row = button.closest("[data-arrival]");
    const { arrival: id, number } = row.dataset;
    return fn(button, { row, id, number });
  };

  root.addEventListener("click", delegate({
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
