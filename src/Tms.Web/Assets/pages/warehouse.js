import { Modal } from "bootstrap";
import { api } from "../tms/store.js";
import { esc } from "../tms/format.js";
import { toast } from "../tms/toast.js";
import { visit } from "../navigator.js";

// Depozit: paginile vin gata de pe server. Aici: filtrele (ziua) se aplică singure;
// depozitarea pe un raft, culegerea unei comenzi și blocarea sau deblocarea unei
// locații trec printr-o fereastră; listele de culegere, completarea lipsurilor și
// încărcarea, direct.

const reload = () => visit(window.location.href);

export function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);

  const filters = ref("filters");
  filters?.addEventListener("change", (e) => {
    if (e.target.matches('input[type="date"]')) filters.requestSubmit();
  });

  const modalEl = ref("modal");
  if (!modalEl) return;
  const modal = new Modal(modalEl);
  page.cleanup(() => modal.dispose());
  let submit = null;

  function open(title, body, label, onSubmit) {
    ref("modal-title").textContent = title;
    ref("modal-body").innerHTML = body;
    ref("modal-submit").textContent = label;
    submit = onSubmit;
    modal.show();
    modalEl.addEventListener("shown.bs.modal", () => modalEl.querySelector("input")?.focus(), { once: true });
  }

  // după pas, pagina se ia din nou de pe server, abia după ce fereastra s-a închis de tot;
  // la fel după un 409 (altcineva a lucrat între timp pe listă), ca să se vadă ce e acum
  async function step(request, message) {
    try {
      await request;
      toast(message, "success");
      modalEl.addEventListener("hidden.bs.modal", reload, { once: true });
      modal.hide();
    } catch (error) {
      toast(error.message, "danger");
      if (error.status === 409) {
        modalEl.addEventListener("hidden.bs.modal", reload, { once: true });
        modal.hide();
      }
    }
  }

  // un pas fără fereastră refuzat: butonul merge din nou, iar după un 409 pagina se ia din nou
  function refused(error, button) {
    toast(error.message, "danger");
    if (error.status === 409) reload();
    else button.disabled = false;
  }

  ref("modal-form").addEventListener("submit", (e) => {
    e.preventDefault();
    submit?.(new FormData(e.target));
  });

  root.addEventListener("click", async (e) => {
    const button = e.target.closest("[data-action]");
    if (!button) return;

    if (button.dataset.action === "prepare") {
      button.disabled = true;
      try {
        const { prepared } = await api("POST", "api/picks/prepare");
        toast(prepared === 1 ? "O listă de culegere făcută." : `${prepared} liste de culegere făcute.`, "success");
        reload();
      } catch (error) {
        refused(error, button);
      }
    } else if (button.dataset.action === "refill-all" || button.dataset.action === "refill") {
      const row = button.closest("[data-pick]");
      button.disabled = true;
      try {
        if (row) {
          const { pick } = await api("POST", `api/picks/${row.dataset.pick}/refill`);
          toast(`${row.dataset.order}: ${pick.short ? "completată în parte, mai lipsesc produse." : "completată din stoc."}`, "success");
        } else {
          const { refilled } = await api("POST", "api/picks/refill");
          toast(refilled === 1 ? "O listă completată din stoc." : `${refilled} liste completate din stoc.`, "success");
        }
        reload();
      } catch (error) {
        refused(error, button);
      }
    } else if (button.dataset.action === "pick") {
      const row = button.closest("[data-pick]");
      const lines = JSON.parse(row.dataset.lines);
      open(
        `Culegerea comenzii ${row.dataset.order}`,
        `<table class="table table-sm align-middle mb-0 pick-form">
           <thead><tr><th>Raft</th><th>Produs</th><th class="num">Cules</th></tr></thead>
           <tbody>${lines
             .map((l, i) =>
               l.location
                 ? `<tr><td class="mono">${esc(l.location)}</td><td>${esc(l.name)}</td>
                      <td class="num"><input type="number" class="form-control form-control-sm" name="picked-${i}" value="${l.quantity}" min="0" max="${l.quantity}" step="any" aria-label="Cules: ${esc(l.name)}"> <span class="cell-muted">din ${l.quantity} ${esc(l.unit)}</span></td></tr>`
                 : `<tr class="text-danger"><td>lipsă stoc</td><td>${esc(l.name)}</td><td class="num">${l.quantity} ${esc(l.unit)}</td></tr>`,
             )
             .join("")}</tbody>
         </table>
         <div class="form-text">Marfa culeasă trece de pe raft în zona de expediere.</div>`,
        "Culeasă",
        (data) => {
          const picked = Object.fromEntries(lines.flatMap((l, i) => (l.location ? [[i, Number(data.get(`picked-${i}`))]] : [])));
          // versiunea listei văzute: pozițiile din picked sunt ale ei
          const version = Number(row.dataset.version);
          step(api("POST", `api/picks/${row.dataset.pick}/pick`, { picked, version }), `${row.dataset.order}: culeasă, la expediere.`);
        },
      );
    } else if (button.dataset.action === "load") {
      const row = button.closest("[data-pick]");
      button.disabled = true;
      try {
        await api("POST", `api/picks/${row.dataset.pick}/load`);
        toast(`${row.dataset.order}: încărcată, a ieșit din depozit.`, "success");
        reload();
      } catch (error) {
        refused(error, button);
      }
    } else if (button.dataset.action === "putaway") {
      const { product, name, quantity, unit, suggested = "" } = button.closest("[data-product]").dataset;
      open(
        `Depozitezi ${name}`,
        `<div class="row g-2">
           <div class="col-7">
             <label class="form-label" for="location">Raftul</label>
             <input type="text" class="form-control mono" id="location" name="location" list="racks" value="${esc(suggested)}" autocomplete="off" required>
             <div class="form-text">${suggested ? "Sugerat: unde e deja produsul sau primul raft liber." : "Niciun raft liber; alege unul."}</div>
           </div>
           <div class="col-5">
             <label class="form-label" for="quantity">Cantitatea (${esc(unit)})</label>
             <input type="number" class="form-control" id="quantity" name="quantity" value="${esc(quantity)}" min="0" max="${esc(quantity)}" step="any" required>
           </div>
         </div>`,
        "Depozitează",
        (data) =>
          step(
            api("POST", "api/stock/putaway", { product, quantity: Number(data.get("quantity")), location: data.get("location") }),
            `${name}: ${data.get("quantity")} ${unit} pe ${String(data.get("location")).toUpperCase()}.`,
          ),
      );
    } else if (button.dataset.action === "location") {
      const { code, reason = "" } = button.dataset;
      if (reason) {
        open(`Deblochezi ${code}?`, `<p class="mb-0">Blocată acum: ${esc(reason)}. După deblocare, se poate pune din nou marfă aici.</p>`, "Deblochează", () =>
          step(api("POST", `api/locations/${encodeURIComponent(code)}/unblock`), `${code} deblocată.`),
        );
      } else {
        open(
          `Blochezi ${code}?`,
          `<label class="form-label" for="reason">De ce</label>
           <input type="text" class="form-control" id="reason" name="reason" maxlength="120" placeholder="de exemplu: raft deteriorat, inventar în curs" required>
           <div class="form-text">În locația blocată nu se mai pune marfă; ce e deja în ea rămâne.</div>`,
          "Blochează",
          (data) => step(api("POST", `api/locations/${encodeURIComponent(code)}/block`, { reason: data.get("reason") }), `${code} blocată.`),
        );
      }
    }
  });
}
