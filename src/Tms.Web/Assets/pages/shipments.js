import { Modal } from "bootstrap";
import { api } from "../tms/store.js";
import { esc } from "../tms/format.js";
import { toast } from "../tms/toast.js";

// Expedieri: lista și meniul de stări vin gata de pe server. Aici: filtrele se aplică
// singure, iar acțiunile unui rând (AWB, altă stare, lămurirea, pașii) trec printr-o fereastră.
// Când transportatorul n-a dat un răspuns clar (răspunsul are `unanswered`), pagina se ia din
// nou: rândul arată cererea rămasă, cu „Lămurește”.

export function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const filters = ref("filters");
  const modalEl = ref("modal");
  const modal = new Modal(modalEl);
  page.cleanup(() => modal.dispose());
  let submit = null; // ce face „Salvează” pentru fereastra deschisă

  filters.addEventListener("change", (e) => {
    if (e.target.matches("select")) filters.requestSubmit();
  });

  function open(title, body, onSubmit) {
    ref("modal-title").textContent = title;
    ref("modal-body").innerHTML = body;
    ref("modal-footer").hidden = !onSubmit;
    submit = onSubmit;
    modal.show();
    modalEl.addEventListener("shown.bs.modal", () => modalEl.querySelector("input, textarea")?.focus(), { once: true });
  }

  async function save(request, message) {
    try {
      await request;
      modal.hide();
      toast(message, "success");
      window.location.reload(); // meniul de stări și lista se recalculează pe server
    } catch (error) {
      toast(error.message, "danger");
      if (error.data?.unanswered) window.location.reload();
    }
  }

  ref("modal-form").addEventListener("submit", (e) => {
    e.preventDefault();
    submit?.(new FormData(e.target));
  });

  root.addEventListener("click", async (e) => {
    const action = e.target.closest('[data-action="track"]');
    if (action) {
      action.disabled = true;
      try {
        const { changed } = await api("POST", "api/shipments/track");
        toast(changed ? `${changed} ${changed === 1 ? "expediere și-a" : "expedieri și-au"} schimbat starea.` : "Nicio stare nouă de la transportatori.", "success");
        if (changed) window.location.reload();
      } catch (error) {
        toast(error.message, "danger");
      } finally {
        action.disabled = false;
      }
      return;
    }
    const button = e.target.closest("[data-action]");
    const row = button?.closest("[data-shipment]");
    if (!button || !row) return;
    const id = row.dataset.shipment;
    const order = row.dataset.order;

    if (button.dataset.action === "generate") {
      button.disabled = true;
      button.textContent = "Se generează…";
      try {
        const { shipment } = await api("POST", `api/shipments/${id}/generate`);
        toast(`AWB ${shipment.awb} generat pentru ${order}.`, "success");
        window.location.reload();
      } catch (error) {
        toast(error.message, "danger");
        if (error.data?.unanswered) {
          window.location.reload();
          return;
        }
        button.disabled = false;
        button.textContent = "Generează AWB";
      }
    } else if (button.dataset.action === "resolve") {
      const book = button.dataset.kind === "book";
      open(
        book ? `Generarea AWB-ului pentru ${order}` : `Anularea AWB-ului pentru ${order}`,
        `<p class="small">Transportatorul n-a dat un răspuns clar. Verifică în contul lui ce s-a întâmplat cu
           ${book ? "AWB-ul acestei comenzi" : "AWB-ul acesta"}, apoi spune aici.</p>
         <div class="form-check">
           <input class="form-check-input" type="radio" name="done" id="done-yes" value="yes" required>
           <label class="form-check-label" for="done-yes">${book ? "S-a generat, cu AWB-ul:" : "S-a anulat"}</label>
         </div>
         ${book ? `<input type="text" class="form-control mono my-2" name="awb" maxlength="40" autocomplete="off" aria-label="AWB-ul găsit la transportator">` : ""}
         <div class="form-check">
           <input class="form-check-input" type="radio" name="done" id="done-no" value="no">
           <label class="form-check-label" for="done-no">${book ? "Nu s-a generat" : "Nu s-a anulat"}</label>
         </div>`,
        (data) =>
          save(
            api("POST", `api/shipments/${id}/resolve`, { done: data.get("done") === "yes", awb: data.get("awb") || null }),
            `${order}: lămurită.`,
          ),
      );
    } else if (button.dataset.action === "awb") {
      open(
        `AWB pentru ${order}`,
        `<label class="form-label" for="awb">AWB-ul de la transportator</label>
         <input type="text" class="form-control mono" id="awb" name="awb" maxlength="40" autocomplete="off" required>
         <div class="form-text">Litere, cifre și liniuță. După AWB, expedierea trece în „AWB generat”.</div>`,
        (data) => save(api("PUT", `api/shipments/${id}/awb`, { awb: data.get("awb") }), `AWB salvat pentru ${order}.`),
      );
    } else if (button.dataset.action === "status") {
      const status = button.dataset.status;
      open(
        `${order} → ${button.dataset.title}`,
        `<label class="form-label" for="note">Notă (opțional)</label>
         <input type="text" class="form-control" id="note" name="note" maxlength="200" placeholder="de exemplu: adresă greșită, sună înainte">`,
        (data) => save(api("POST", `api/shipments/${id}/status`, { status, note: data.get("note") }), `${order}: ${button.dataset.title}.`),
      );
    } else if (button.dataset.action === "events") {
      try {
        const { events } = await api("GET", `api/shipments/${id}/events`);
        const source = { manual: "de mână", plan: "din plan", carrier: "de la transportator" };
        open(
          `Pașii expedierii ${order}`,
          `<ol class="ship-events">${events
            .map((ev) => `<li><span class="mono">${esc(new Date(ev.at).toLocaleString("ro-RO", { timeZone: "Europe/Bucharest", day: "2-digit", month: "2-digit", year: "numeric", hour: "2-digit", minute: "2-digit" }))}</span> <strong>${esc(ev.status)}</strong>${ev.note ? ` · ${esc(ev.note)}` : ""} <span class="cell-muted">(${source[ev.source] ?? esc(ev.source)})</span></li>`)
            .join("")}</ol>`,
          null,
        );
      } catch (error) {
        toast(error.message, "danger");
      }
    }
  });
}
