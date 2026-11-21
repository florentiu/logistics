import { Modal } from "bootstrap";
import { api } from "../app/store.js";
import { esc } from "../app/format.js";
import { fitEditorViewport } from "../app/editor-viewport.js";
import { toast } from "../app/toast.js";
import { visit } from "../navigator.js";

// Depozit: paginile vin gata de pe server. Aici: filtrele (ziua) se aplică singure;
// depozitarea pe un raft, culegerea unei comenzi și blocarea sau deblocarea unei
// locații trec printr-o fereastră; listele de culegere, completarea lipsurilor și
// încărcarea, direct.

const reload = () => visit(window.location.href);

function rackDetails(items, blocked, reason) {
  const state = blocked ? "Blocată" : items.length ? "Ocupată" : "Liberă";
  const tone = blocked ? "is-danger" : items.length ? "is-accent" : "";
  const status = `<p class="rack-status">
    <strong class="status-chip ${tone}"><span class="statusbar-dot" aria-hidden="true"></span>${state}</strong>
    ${reason ? `<span>${esc(reason)}</span>` : ""}
  </p>`;
  if (items.length === 0) return `${status}<p class="text-body-secondary">Niciun produs în raft.</p>`;

  const rows = items.map(({ code, name, quantity, unit }) => `<li class="quantity-line">
    <div class="quantity-product"><strong>${esc(name)}</strong><span class="quantity-meta mono">${esc(code)}</span></div>
    <span class="stock-quantity">${esc(quantity)} ${esc(unit)}</span>
  </li>`);
  return `${status}<ul class="quantity-lines rack-stock-list" role="list" aria-label="Produse în raft">${rows.join("")}</ul>`;
}

export function mount(root, page) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);

  const filters = ref("filters");
  filters?.addEventListener("change", (e) => {
    if (e.target.matches('select, input[type="date"]')) filters.requestSubmit();
  });

  const modalEl = ref("modal");
  if (!modalEl) return;
  if (root.matches(".locations-page, .picking-page, .putaway-page")) {
    modalEl.querySelector(".modal-dialog").classList.add("modal-dialog-scrollable");
    fitEditorViewport(modalEl, page);
  }
  const modal = new Modal(modalEl);
  page.cleanup(() => modal.dispose());
  let submit = null;

  function open(title, body, label, onSubmit, focus = "input") {
    ref("modal-title").textContent = title;
    ref("modal-body").innerHTML = body;
    ref("modal-submit").textContent = label;
    ref("modal-submit").disabled = false;
    submit = onSubmit;
    modal.show();
    modalEl.addEventListener("shown.bs.modal", () => modalEl.querySelector(focus)?.focus(), { once: true });
  }

  // după pas, pagina se ia din nou de pe server, abia după ce fereastra s-a închis de tot;
  // la fel după un 409 (altcineva a lucrat între timp pe listă), ca să se vadă ce e acum
  async function step(request, message) {
    const button = ref("modal-submit");
    const feedback = ref("modal-error");
    button.disabled = true;
    if (feedback) feedback.hidden = true;

    try {
      await request;
      toast(message, "success");
      modalEl.addEventListener("hidden.bs.modal", reload, { once: true });
      modal.hide();
    } catch (error) {
      if (error.status === 409) {
        toast(error.message, "danger");
        modalEl.addEventListener("hidden.bs.modal", reload, { once: true });
        modal.hide();
      } else {
        button.disabled = false;
        if (feedback) {
          feedback.textContent = error.message;
          feedback.hidden = false;
          feedback.scrollIntoView({ block: "nearest" });
        } else {
          toast(error.message, "danger");
        }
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
    if (!ref("modal-submit").disabled) submit?.(new FormData(e.target));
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
      modalEl.addEventListener("hidden.bs.modal", () => button.focus({ preventScroll: true }), { once: true });
      const items = lines.map((line, i) => {
        const name = esc(line.name);
        const quantity = Number(line.quantity).toLocaleString("ro-RO", { maximumFractionDigits: 3 });
        const expected = `${quantity} ${esc(line.unit)}`;
        if (!line.location) {
          return `<li class="quantity-line">
            <div class="quantity-product"><strong>${name}</strong><span class="quantity-meta mono">${esc(line.sku)}</span></div>
            <span class="text-danger">Lipsă stoc · ${expected}</span>
          </li>`;
        }

        const location = esc(line.location);
        return `<li class="quantity-line">
          <div class="quantity-product">
            <strong>${name}</strong>
            <span class="quantity-meta">Raft <span class="mono">${location}</span> · De cules ${expected}</span>
          </div>
          <label class="quantity-field">
            <span>Cules</span>
            <input type="number" inputmode="decimal" class="form-control" name="picked-${i}" value="${line.quantity}" min="0" max="${line.quantity}" step="any" aria-label="Cules: ${name}, raft ${location}">
          </label>
        </li>`;
      }).join("");
      open(
        `Culegerea comenzii ${row.dataset.order}`,
        `<ul class="quantity-lines" role="list" aria-label="Produse de cules">${items}</ul>
         <p class="form-text pick-note">Marfa culeasă trece de pe raft în zona de expediere.</p>`,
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
      const available = Number(quantity).toLocaleString("ro-RO", { maximumFractionDigits: 3 });
      modalEl.addEventListener("hidden.bs.modal", () => button.focus({ preventScroll: true }), { once: true });
      open(
        `Depozitezi ${name}`,
        `<p class="putaway-available">
           <span class="mono">${esc(product)}</span>
           <span>Disponibil în recepție <strong>${available} ${esc(unit)}</strong></span>
         </p>
         <div class="putaway-fields">
           <label class="quantity-field">
             <span>Raftul</span>
             <input type="text" class="form-control mono" name="location" list="racks" value="${esc(suggested)}"
                    autocomplete="off" autocapitalize="characters" spellcheck="false" required>
           </label>
           <label class="quantity-field">
             <span>Cantitatea (${esc(unit)})</span>
             <input type="number" inputmode="decimal" class="form-control" name="quantity"
                    value="${esc(quantity)}" min="0" max="${esc(quantity)}" step="any" required>
           </label>
         </div>
         <p class="form-text mb-0">${suggested ? `Raft sugerat: ${esc(suggested)}.` : "Alege un raft disponibil."}</p>
         <p class="alert alert-danger mt-3 mb-0" role="alert" data-ref="modal-error" hidden></p>`,
        "Depozitează",
        (data) =>
          step(
            api("POST", "api/stock/putaway", { product, quantity: Number(data.get("quantity")), location: data.get("location") }),
            `${name}: ${Number(data.get("quantity")).toLocaleString("ro-RO", { maximumFractionDigits: 3 })} ${unit} pe ${String(data.get("location")).toUpperCase()}.`,
          ),
      );
    } else if (button.dataset.action === "location") {
      const { code, reason, stock } = button.dataset;
      const blocked = button.dataset.blocked === "true";
      const details = rackDetails(JSON.parse(stock), blocked, reason);
      const editor = blocked ? "" : `<div class="mt-3">
        <label class="form-label" for="rack-reason">Motivul blocării</label>
        <input type="text" class="form-control" id="rack-reason" name="reason" minlength="3" maxlength="120"
               aria-describedby="rack-reason-help" required>
        <p class="form-text mb-0" id="rack-reason-help">Blocarea împiedică depozitarea și culegerea de pe acest raft.</p>
      </div>`;
      const feedback = '<p class="alert alert-danger mt-3 mb-0" role="alert" data-ref="modal-error" hidden></p>';
      const action = blocked ? "unblock" : "block";
      modalEl.addEventListener("hidden.bs.modal", () => button.focus({ preventScroll: true }), { once: true });
      open(
        `Raftul ${code}`,
        details + editor + feedback,
        blocked ? "Deblochează raftul" : "Blochează raftul",
        (data) => step(
          api("POST", `api/locations/${encodeURIComponent(code)}/${action}`, blocked ? undefined : { reason: data.get("reason") }),
          `${code} ${blocked ? "deblocată" : "blocată"}.`,
        ),
        ".btn-close",
      );
    }
  });
}
