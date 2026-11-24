import { api } from "../app/store.js";
import { delegate, refs } from "../app/dom.js";
import { appendHtml, html, setHtml } from "../app/html.js";
import { count as plural, url } from "../app/format.js";
import { toast } from "../app/toast.js";
import { actionModal, reload } from "../app/action-modal.js";
import { visit } from "../navigator.js";

// Inventarul (Views/Warehouse/Counts.cshtml și Count.cshtml). Pe lista inventarelor: „Inventar nou”
// (rândurile, sau toate, și numărătoarea oarbă). Pe foaia unui inventar: rafturile, în ordinea
// drumului, fiecare cu produsele lui și cantitățile găsite, trimise raft cu raft
// (StockCountsApiController); câmpul de sus duce la raftul scanat; „Închide inventarul” arată întâi
// diferențele. O numărare salvată se desenează pe loc, fără să se ia pagina din nou.

const number = (value) => Number(value).toLocaleString("ro-RO", { maximumFractionDigits: 3 });
const time = (iso) =>
  new Date(iso).toLocaleString("ro-RO", { timeZone: "Europe/Bucharest", day: "2-digit", month: "2-digit", hour: "2-digit", minute: "2-digit" });

export function mount(root, page) {
  const els = refs(root);
  if (root.dataset.rows) mountList(root, page, els);
  else mountSheet(root, page, els);
}

// ---------- lista: inventar nou ----------

function mountList(root, page, els) {
  const rows = JSON.parse(root.dataset.rows);
  let started = null; // inventarul pornit din fereastră: după ce ea s-a închis, se deschide foaia lui
  const modal = actionModal(els.modal, page, {
    scrollable: true,
    reload: () => (started ? visit(url(`warehouse/locations/counts/${started.id}`)) : reload()),
  });
  // „Pornește” merge după ce s-a ales ceva; „Tot depozitul” acoperă rândurile
  page.on(els.modal, "change", () => {
    const all = els.modal.querySelector('[name="all"]');
    if (!all) return;
    for (const box of els.modal.querySelectorAll('[name="rows"]')) box.closest("label").classList.toggle("is-covered", all.checked);
    modal.ready(all.checked || els.modal.querySelector('[name="rows"]:checked') != null);
  });
  root.addEventListener("click", delegate({
    '[data-action="start-count"]': (button) => {
      modal.open({
        title: "Inventar nou",
        body: rows.length
          ? html`<p class="layout-note">Rafturile alese se blochează cât se numără: nu se depozitează, nu se culege și nu se mută marfă pe ele sau de pe ele. Un raft cu marfă promisă unei liste de culegere nu poate intra: culege-o întâi. Rafturile deja la alt inventar rămân la el.</p>
            <div class="form-check count-all"><input class="form-check-input" type="checkbox" name="all" id="count-all"><label class="form-check-label" for="count-all">Tot depozitul (${plural(rows.reduce((sum, row) => sum + row.racks, 0), "raft", "rafturi")})</label></div>
            <fieldset class="count-rows"><legend class="layout-note">Sau rândurile:</legend>
              ${rows.map((row) => html`<label class="count-row${row.counting ? " is-busy" : ""}">
                <input type="checkbox" class="form-check-input" name="rows" value="${row.row}"${row.counting === row.racks ? html` disabled` : ""}>
                <span class="mono">${row.row}</span>
                <span class="layout-note">${plural(row.racks, "raft", "rafturi")}${row.counting ? ` · ${row.counting} la inventar` : ""}</span>
              </label>`)}
            </fieldset>
            <div class="form-check"><input class="form-check-input" type="checkbox" name="blind" id="count-blind"><label class="form-check-label" for="count-blind">Numărătoare oarbă: cine numără nu vede cât ar trebui să fie</label></div>`
          : html`<p>Depozitul nu are încă rafturi.</p>`,
        submit: "Pornește inventarul",
        from: button,
        ready: false,
        onSubmit: async (data) => {
          await modal.send(
            api("POST", "api/counts", { all: data.has("all"), rows: data.getAll("rows"), blind: data.has("blind") }).then((answer) => {
              started = answer.count;
            }),
            "Inventarul a pornit: rafturile sunt blocate.",
          );
        },
      });
    },
  }));
}

// ---------- foaia unui inventar ----------

function mountSheet(root, page, els) {
  const modal = actionModal(els.modal, page, { scrollable: true });
  const data = JSON.parse(els.countData.textContent);
  const open = root.dataset.open === "true";
  const id = data.id;

  function line(location, item, i) {
    const counted = item.counted;
    const expected = item.expected;
    const diff = counted != null && expected != null ? counted - expected : null;
    return html`<li class="quantity-line">
      <div class="quantity-product">
        <strong>${item.name}</strong>
        <span class="quantity-meta"><span class="mono">${item.product}</span>${expected != null ? html` · era ${number(expected)} ${item.unit}` : ""}</span>
      </div>
      ${open
        ? html`<label class="quantity-field">
            <span>Găsit (${item.unit})</span>
            <input type="number" inputmode="decimal" class="form-control" name="q-${i}" data-product="${item.product}" value="${counted ?? ""}" min="0" step="any" required aria-label="Găsit: ${item.name} pe ${location.code}">
          </label>`
        : html`<span class="stock-quantity">${counted != null ? `${number(counted)} ${item.unit}` : "nenumărat"}</span>`}
      ${diff ? html`<span class="${diff > 0 ? "count-plus" : "count-minus"}">${diff > 0 ? "+" : "−"}${number(Math.abs(diff))}</span>` : ""}
    </li>`;
  }

  function card(location) {
    const counted = Boolean(location.countedAt);
    return html`<section class="app-card count-location${counted ? " is-counted" : ""}" data-location="${location.code}" aria-labelledby="count-${location.code}">
      <header class="app-card-head">
        <h2 id="count-${location.code}" class="mono">${location.code}</h2>
        <span class="status-chip${counted ? " is-success" : ""}"><span class="statusbar-dot" aria-hidden="true"></span>${counted ? `Numărat · ${location.countedBy}, ${time(location.countedAt)}` : "De numărat"}</span>
      </header>
      <form class="count-form" data-count-form novalidate>
        ${location.lines.length
          ? html`<ul class="quantity-lines" role="list">${location.lines.map((item, i) => line(location, item, i))}</ul>`
          : html`<p class="count-empty">${open ? "Gol la pornirea inventarului. Dacă găsești ceva, adaugă cu „+ Alt produs”." : "Gol."}</p>`}
        ${open ? html`<div class="count-extras" data-extras></div>
          <div class="count-buttons">
            <button type="button" class="btn btn-sm btn-outline-secondary" data-action="add-extra">+ Alt produs</button>
            <button type="button" class="btn btn-sm btn-outline-secondary" data-action="empty">Gol</button>
            <button type="submit" class="btn btn-sm btn-primary">${counted ? "Salvează din nou" : "Salvează"}</button>
          </div>` : ""}
      </form>
    </section>`;
  }

  // toate fișele, o dată; după o numărare se schimbă doar fișa raftului, ca să nu se piardă ce e
  // scris și nesalvat pe alte rafturi; „Doar ce e de numărat” doar ascunde fișele gata
  function render() {
    setHtml(els.locations, html`${data.locations.map(card)}
      <p class="app-card text-center cell-muted p-4 m-0 count-done" data-done hidden>Toate rafturile sunt numărate: închide inventarul.</p>`);
    update();
  }

  function update() {
    const onlyLeft = Boolean(els.left?.checked);
    for (const section of els.locations.querySelectorAll("[data-location]")) section.hidden = onlyLeft && section.classList.contains("is-counted");
    const counted = data.locations.filter((l) => l.countedAt).length;
    els.locations.querySelector("[data-done]").hidden = !(onlyLeft && counted === data.locations.length);
    if (els.progress) els.progress.textContent = `${counted} / ${data.locations.length}`;
  }

  function replaceCard(location) {
    const fresh = document.createElement("div");
    setHtml(fresh, card(location));
    els.locations.querySelector(`[data-location="${CSS.escape(location.code)}"]`).replaceWith(fresh.firstElementChild);
  }

  function focusLocation(code) {
    const target = els.locations.querySelector(`[data-location="${CSS.escape(code)}"]`);
    if (!target) return false;
    if (target.hidden) {
      els.left.checked = false;
      update();
    }
    target.scrollIntoView({ block: "start", behavior: "smooth" });
    target.classList.add("is-scanned");
    setTimeout(() => target.classList.remove("is-scanned"), 1600);
    (target.querySelector("input") ?? target.querySelector("button"))?.focus({ preventScroll: true });
    return true;
  }

  async function save(form, { empty = false } = {}) {
    const section = form.closest("[data-location]");
    const code = section.dataset.location;
    const products = [];
    for (const input of form.querySelectorAll("input[data-product]")) {
      if (empty) input.value = "0";
      if (input.value === "") {
        input.focus();
        toast(`${code}: scrie cât ai găsit din fiecare produs (0 dacă nu e).`, "warning");
        return;
      }
      products.push({ product: input.dataset.product, quantity: Number(input.value) });
    }
    for (const extra of empty ? [] : form.querySelectorAll("[data-extra]")) {
      const product = extra.querySelector('[name="extra-product"]').value.trim();
      const quantity = extra.querySelector('[name="extra-quantity"]').value;
      if (!product && !quantity) continue;
      products.push({
        product,
        quantity: quantity === "" ? null : Number(quantity),
        name: extra.querySelector('[name="extra-name"]').value.trim() || null,
        unit: extra.querySelector('[name="extra-unit"]').value.trim() || null,
      });
    }
    const button = form.querySelector('[type="submit"]');
    button.disabled = true;
    try {
      const answer = await api("POST", `api/counts/${id}/locations/${encodeURIComponent(code)}`, { products });
      const index = data.locations.findIndex((l) => l.code === code);
      data.locations[index] = answer.location;
      replaceCard(answer.location);
      update();
      toast(`${code}: numărat (${answer.counted} din ${answer.total}).`, "success");
      // următorul raft de numărat
      const next = data.locations.slice(index + 1).find((l) => !l.countedAt) ?? data.locations.find((l) => !l.countedAt);
      if (next) focusLocation(next.code);
      else els.scan?.querySelector("input")?.focus();
    } catch (error) {
      button.disabled = false;
      toast(error.message, "danger");
    }
  }

  function extraRow() {
    return html`<div class="count-extra" data-extra>
      <label class="quantity-field"><span>Cod produs</span><input type="text" class="form-control mono" name="extra-product" autocapitalize="characters" spellcheck="false"></label>
      <label class="quantity-field"><span>Nume (dacă nu e știut)</span><input type="text" class="form-control" name="extra-name" maxlength="120"></label>
      <label class="quantity-field"><span>Unitate</span><input type="text" class="form-control" name="extra-unit" maxlength="10" placeholder="BUC"></label>
      <label class="quantity-field"><span>Găsit</span><input type="number" inputmode="decimal" class="form-control" name="extra-quantity" min="0" step="any"></label>
    </div>`;
  }

  async function closeCount(button) {
    let answer;
    try {
      answer = await api("GET", `api/counts/${id}/differences`);
    } catch (error) {
      toast(error.message, "danger");
      return;
    }
    const { differences, uncounted } = answer;
    modal.open({
      title: `Închizi inventarul ${data.number}`,
      body: html`
        ${uncounted.length ? html`<div class="alert alert-warning small">Mai ${uncounted.length === 1 ? "e de numărat raftul" : `sunt de numărat ${uncounted.length} rafturi:`} <span class="mono">${uncounted.slice(0, 12).join(", ")}${uncounted.length > 12 ? " …" : ""}</span>.</div>` : ""}
        ${differences.length
          ? html`<p>Diferențele intră în stoc (ajustări, cu numărul inventarului), apoi rafturile se deblochează.</p>
            <ul class="quantity-lines" role="list">${differences.map((d) => html`<li class="quantity-line">
              <div class="quantity-product"><strong>${d.name}</strong><span class="quantity-meta"><span class="mono">${d.location} · ${d.product}</span> · era ${number(d.expected)}, găsit ${number(d.counted)} ${d.unit}</span></div>
              <span class="${d.difference > 0 ? "count-plus" : "count-minus"}">${d.difference > 0 ? "+" : "−"}${number(Math.abs(d.difference))} ${d.unit}</span>
            </li>`)}</ul>`
          : html`<p>Nicio diferență: stocul rămâne cum e, rafturile se deblochează.</p>`}`,
      submit: "Închide inventarul",
      from: button,
      ready: uncounted.length === 0,
      focus: ".btn-close",
      onSubmit: () => modal.send(api("POST", `api/counts/${id}/close`), `Inventarul ${data.number} e închis: ${plural(differences.length, "diferență", "diferențe")} în stoc.`),
    });
  }

  function cancelCount(button) {
    modal.open({
      title: `Anulezi inventarul ${data.number}`,
      body: html`<p>Ce s-a numărat se pierde, stocul rămâne cum e, iar rafturile se deblochează (cele blocate dinainte rămân blocate).</p>`,
      submit: "Anulează inventarul",
      from: button,
      focus: ".btn-close",
      onSubmit: () => modal.send(api("POST", `api/counts/${id}/cancel`), `Inventarul ${data.number} e anulat.`),
    });
  }

  root.addEventListener("submit", (event) => {
    const form = event.target.closest("[data-count-form]");
    if (form) {
      event.preventDefault();
      save(form);
    }
  });
  els.scan?.addEventListener("submit", (event) => {
    event.preventDefault();
    const input = els.scan.querySelector("input");
    const code = input.value.trim().toUpperCase();
    if (!code) return;
    if (focusLocation(code)) input.value = "";
    else toast(`Raftul ${code} nu e în inventarul ${data.number}.`, "warning");
  });
  els.left?.addEventListener("change", update);
  root.addEventListener("click", delegate({
    '[data-action="add-extra"]': (button) => {
      const extras = button.closest("form").querySelector("[data-extras]");
      appendHtml(extras, extraRow());
      extras.lastElementChild.querySelector("input").focus();
    },
    '[data-action="empty"]': (button) => save(button.closest("form"), { empty: true }),
    '[data-action="close-count"]': closeCount,
    '[data-action="cancel-count"]': cancelCount,
  }));

  // ce e salvat nu se pierde; doar o numărare scrisă și nesalvată
  page.guard(() => {
    const dirty = [...els.locations.querySelectorAll("[data-count-form]")].some((form) =>
      [...form.querySelectorAll("input")].some((input) => input.value !== input.defaultValue));
    return dirty ? "Ai cantități scrise și nesalvate. Pleci oricum?" : null;
  });

  render();
  if (open) {
    const first = data.locations.find((l) => !l.countedAt);
    if (!first) els.scan?.querySelector("input")?.focus();
  }
}
