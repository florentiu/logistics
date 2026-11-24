import { api } from "../app/store.js";
import { delegate, refs } from "../app/dom.js";
import { html } from "../app/html.js";
import { actionModal, step } from "../app/action-modal.js";

// Depozit: paginile vin gata de pe server. Aici: filtrele (ziua) se aplică singure;
// depozitarea pe un raft, culegerea unei comenzi și blocarea sau deblocarea unei
// locații trec printr-o fereastră; listele de culegere, completarea lipsurilor și
// încărcarea, direct. Locațiile în 3D (cu ?view=3d) le desenează app/locations-3d.js,
// încărcat doar atunci (three.js e mare).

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

  const filters = els.filters;
  filters?.addEventListener("change", (e) => {
    if (e.target.matches('select, input[type="date"]')) filters.requestSubmit();
  });

  if (!els.modal) return;
  const modal = actionModal(els.modal, page, { scrollable: root.matches(".locations-page, .picking-page, .putaway-page") });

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
    '[data-action="prepare"]': (button) => step(button, api("POST", "api/picks/prepare"),
      ({ prepared }) => (prepared === 1 ? "O listă de culegere făcută." : `${prepared} liste de culegere făcute.`)),
    '[data-action="refill-all"], [data-action="refill"]': (button) => {
      const row = button.closest("[data-pick]");
      if (row) {
        step(button, api("POST", `api/picks/${row.dataset.pick}/refill`),
          ({ pick }) => `${row.dataset.order}: ${pick.short ? "completată în parte, mai lipsesc produse." : "completată din stoc."}`);
      } else {
        step(button, api("POST", "api/picks/refill"),
          ({ refilled }) => (refilled === 1 ? "O listă completată din stoc." : `${refilled} liste completate din stoc.`));
      }
    },
    '[data-action="pick"]': (button) => {
      const row = button.closest("[data-pick]");
      const lines = JSON.parse(row.dataset.lines);
      const items = lines.map((line, i) => {
        const quantity = Number(line.quantity).toLocaleString("ro-RO", { maximumFractionDigits: 3 });
        const expected = `${quantity} ${line.unit}`;
        if (!line.location) {
          return html`<li class="quantity-line">
            <div class="quantity-product"><strong>${line.name}</strong><span class="quantity-meta mono">${line.sku}</span></div>
            <span class="text-danger">Lipsă stoc · ${expected}</span>
          </li>`;
        }

        return html`<li class="quantity-line">
          <div class="quantity-product">
            <strong>${line.name}</strong>
            <span class="quantity-meta">Raft <span class="mono">${line.location}</span> · De cules ${expected}</span>
          </div>
          <label class="quantity-field">
            <span>Cules</span>
            <input type="number" inputmode="decimal" class="form-control" name="picked-${i}" value="${line.quantity}" min="0" max="${line.quantity}" step="any" aria-label="Cules: ${line.name}, raft ${line.location}">
          </label>
        </li>`;
      });
      modal.open({
        title: `Culegerea comenzii ${row.dataset.order}`,
        body: html`<ul class="quantity-lines" role="list" aria-label="Produse de cules">${items}</ul>
         <p class="form-text pick-note">Marfa culeasă trece de pe raft în zona de expediere.</p>`,
        submit: "Culeasă",
        from: button,
        onSubmit: (data) => {
          // rândurile vin în ordinea drumului de culegere; cantitatea se trimite pe poziția din listă (index)
          const picked = Object.fromEntries(lines.flatMap((l, i) => (l.location ? [[l.index ?? i, Number(data.get(`picked-${i}`))]] : [])));
          // versiunea listei văzute: pozițiile din picked sunt ale ei
          const version = Number(row.dataset.version);
          modal.send(api("POST", `api/picks/${row.dataset.pick}/pick`, { picked, version }), `${row.dataset.order}: culeasă, la expediere.`);
        },
      });
    },
    '[data-action="load"]': (button) => {
      const row = button.closest("[data-pick]");
      step(button, api("POST", `api/picks/${row.dataset.pick}/load`), `${row.dataset.order}: încărcată, a ieșit din depozit.`);
    },
    '[data-action="putaway"]': (button) => {
      const { product, name, quantity, unit, suggested = "", room = "" } = button.closest("[data-product]").dataset;
      const available = Number(quantity).toLocaleString("ro-RO", { maximumFractionDigits: 3 });
      // pe raftul sugerat nu încape tot: cât încape (restul primește apoi alt raft)
      const fits = room === "" ? null : Number(room);
      const amount = fits != null && fits > 0 ? String(fits) : quantity;
      const hint = suggested
        ? `Raft sugerat: ${suggested}.${fits != null ? ` Acolo încap ${fits.toLocaleString("ro-RO", { maximumFractionDigits: 3 })} ${unit}; restul primește alt raft după ce depozitezi.` : ""}`
        : "Alege un raft disponibil.";
      modal.open({
        title: `Depozitezi ${name}`,
        body: html`<p class="putaway-available">
           <span class="mono">${product}</span>
           <span>Disponibil în recepție <strong>${available} ${unit}</strong></span>
         </p>
         <div class="putaway-fields">
           <label class="quantity-field">
             <span>Raftul</span>
             <input type="text" class="form-control mono" name="location" list="racks" value="${suggested}"
                    autocomplete="off" autocapitalize="characters" spellcheck="false" required>
           </label>
           <label class="quantity-field">
             <span>Cantitatea (${unit})</span>
             <input type="number" inputmode="decimal" class="form-control" name="quantity"
                    value="${amount}" min="0" max="${quantity}" step="any" required>
           </label>
         </div>
         <p class="form-text mb-0">${hint}</p>`,
        submit: "Depozitează",
        from: button,
        onSubmit: (data) =>
          modal.send(
            api("POST", "api/stock/putaway", { product, quantity: Number(data.get("quantity")), location: data.get("location") }),
            `${name}: ${Number(data.get("quantity")).toLocaleString("ro-RO", { maximumFractionDigits: 3 })} ${unit} pe ${String(data.get("location")).toUpperCase()}.`,
          ),
      });
    },
    '[data-action="relocate"]': (button) => openRelocate(button.dataset, button),
    '[data-action="location"]': (button) => {
      const { code, reason, stock, fill, ratio } = button.dataset;
      openLocation({ code, reason, fill, ratio: ratio ? Number(ratio) : null, blocked: button.dataset.blocked === "true", stock: JSON.parse(stock) }, button);
    },
  }));
}
