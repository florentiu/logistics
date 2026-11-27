import { api } from "../app/store.js";
import { delegate, refs } from "../app/dom.js";
import { html } from "../app/html.js";
import { actionModal } from "../app/action-modal.js";

// Locațiile (celelalte pagini din Depozit sunt în aplicația React): pagina vine gata de pe server. Aici:
// mutarea între rafturi și blocarea sau deblocarea unei locații trec printr-o fereastră. Locațiile în 3D
// (cu ?view=3d) le desenează app/locations-3d.js, încărcat doar atunci (three.js e mare).

// ce e într-un raft; cu `location`, fiecare produs are „Mută” (pe alt raft); `fill`: ocuparea, pentru om,
// și `ratio` (1 = plină)
function rackDetails(items, blocked, reason, location = null, fill = "", ratio = null) {
  const over = ratio != null && ratio > 1 + 1e-9;
  const full = ratio != null && ratio >= 1 - 1e-9;
  const state = blocked ? "Blocată" : over ? "Peste capacitate" : full ? "Plină" : items.length ? "Ocupată" : "Liberă";
  const tone = blocked || over ? "is-danger" : full ? "is-warning" : items.length ? "is-accent" : "";
  const status = html`<p class="rack-status">
    <strong class="status-chip ${tone}"><span class="statusbar-dot" aria-hidden="true"></span>${state}</strong>
    ${reason ? html`<span>${reason}</span>` : ""}
  </p>
  ${fill ? html`<p class="rack-fill-text">${fill}</p>` : ""}`;
  if (items.length === 0) return html`${status}<p class="text-body-secondary">Niciun produs în raft.</p>`;

  // loturile produsului: numărul, data expirării (expirat în roșu, curând în galben) și cât
  const lotLine = (lot) => html`<span class="${lot.state === "expired" ? "text-danger" : lot.state === "soon" ? "text-warning" : ""}">${lot.title} · ${lot.quantity}${lot.state === "expired" ? " · expirat" : ""}</span>`;
  const rows = items.map(({ code, name, quantity, amount, unit, lots = [] }) => html`<li class="quantity-line">
    <div class="quantity-product"><strong>${name}</strong><span class="quantity-meta mono">${code}</span>${lots.length ? html`<span class="quantity-meta rack-lots">${lots.map(lotLine)}</span>` : ""}</div>
    <span class="stock-quantity">${quantity} ${unit}</span>
    ${location ? html`<button type="button" class="btn btn-sm btn-outline-secondary" data-action="relocate" data-from="${location}"
      data-product="${code}" data-name="${name}" data-amount="${amount}" data-unit="${unit}" aria-haspopup="dialog" aria-label="Mută ${name} de pe ${location}">Mută</button>` : ""}
  </li>`);
  return html`${status}<ul class="quantity-lines rack-stock-list" role="list" aria-label="Produse în raft">${rows}</ul>`;
}

export function mount(root, page) {
  const els = refs(root);
  if (!els.modal) return;
  const modal = actionModal(els.modal, page, { scrollable: root.matches(".locations-page") });

  // o locație: ce e în ea, motivul blocării și blocarea sau deblocarea (din hartă sau din 3D)
  function openLocation({ code, blocked, reason = "", stock = [], fill = "", ratio = null }, from) {
    const details = rackDetails(stock, blocked, reason, code, fill, ratio);
    const editor = blocked ? "" : html`<div class="mt-3">
      <label class="form-label" for="rack-reason">Motivul blocării</label>
      <input type="text" class="form-control" id="rack-reason" name="reason" minlength="3" maxlength="120"
             aria-describedby="rack-reason-help" required>
      <p class="form-text mb-0" id="rack-reason-help">Blocarea împiedică depozitarea și culegerea de pe acest raft.</p>
    </div>`;
    const action = blocked ? "unblock" : "block";
    modal.open({
      title: `Raftul ${code}`,
      body: html`${details}${editor}`,
      submit: blocked ? "Deblochează raftul" : "Blochează raftul",
      focus: ".btn-close", // întâi se citește ce e în raft; motivul se scrie doar dacă blochezi
      from,
      onSubmit: (data) => modal.send(
        api("POST", `api/locations/${encodeURIComponent(code)}/${action}`, blocked ? undefined : { reason: data.get("reason") }),
        `${code} ${blocked ? "deblocată" : "blocată"}.`,
      ),
    });
  }

  // mutarea unui produs de pe un raft pe altul, cu raftul sugerat (după aceleași reguli ca la depozitare)
  function openRelocate({ from, product, name, amount, unit }, button) {
    const available = Number(amount).toLocaleString("ro-RO", { maximumFractionDigits: 3 });
    modal.open({
      title: `Muți ${name}`,
      body: html`<p class="putaway-available">
          <span class="mono">${product}</span>
          <span>De pe <strong class="mono">${from}</strong>: <strong>${available} ${unit}</strong></span>
        </p>
        <div class="putaway-fields">
          <label class="quantity-field">
            <span>Pe raftul</span>
            <input type="text" class="form-control mono" name="to" autocomplete="off" autocapitalize="characters" spellcheck="false" required>
          </label>
          <label class="quantity-field">
            <span>Cantitatea (${unit})</span>
            <input type="number" inputmode="decimal" class="form-control" name="quantity" value="${amount}" min="0" max="${amount}" step="any" required>
          </label>
        </div>
        <p class="form-text mb-0" data-ref="relocate-hint">Se caută raftul potrivit…</p>`,
      submit: "Mută",
      from: () => button.isConnected ? button : null,
      onSubmit: (data) => {
        const to = String(data.get("to")).trim().toUpperCase();
        const quantity = Number(data.get("quantity"));
        modal.send(
          api("POST", "api/stock/relocate", { product, quantity, from, to }),
          `${name}: ${quantity.toLocaleString("ro-RO", { maximumFractionDigits: 3 })} ${unit} de pe ${from} pe ${to}.`,
        );
      },
    });
    const form = els.modal;
    api("GET", `api/stock/suggest?product=${encodeURIComponent(product)}&except=${encodeURIComponent(from)}&quantity=${encodeURIComponent(amount)}`)
      .then(({ location, room }) => {
        const input = form.querySelector('input[name="to"]');
        const hint = form.querySelector('[data-ref="relocate-hint"]');
        if (!input || !hint) return;
        if (location && !input.value) input.value = location;
        // nu încape tot: cât încape acolo
        const fits = room != null && room < Number(amount) ? ` Acolo încap ${Number(room).toLocaleString("ro-RO", { maximumFractionDigits: 3 })} ${unit}.` : "";
        hint.textContent = location
          ? `Raft sugerat: ${location} (după clasa de marfă, loc și distanța de la recepție).${fits} Marfa își păstrează ora recepției.`
          : "Niciun raft liber potrivit: scrie raftul. Marfa își păstrează ora recepției.";
      })
      .catch(() => {
        const hint = form.querySelector('[data-ref="relocate-hint"]');
        if (hint) hint.textContent = "Scrie raftul pe care muți. Marfa își păstrează ora recepției.";
      });
  }

  if (els.scene) {
    import("../app/locations-3d.js")
      .then(({ mountLocations3d }) => {
        if (!page.disposed) mountLocations3d(root, page, { scene: JSON.parse(els.scene.textContent), openLocation, details: rackDetails });
      })
      .catch((error) => {
        console.error(error);
        if (els.sceneMessage) els.sceneMessage.textContent = "Vederea 3D nu s-a putut încărca. Încearcă din nou sau folosește harta.";
      });
  }

  root.addEventListener("click", delegate({
    '[data-action="relocate"]': (button) => openRelocate(button.dataset, button),
    '[data-action="location"]': (button) => {
      const { code, reason, stock, fill, ratio } = button.dataset;
      openLocation({ code, reason, fill, ratio: ratio ? Number(ratio) : null, blocked: button.dataset.blocked === "true", stock: JSON.parse(stock) }, button);
    },
  }));
}
