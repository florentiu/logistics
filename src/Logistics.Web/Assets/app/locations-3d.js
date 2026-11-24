import { createWarehouseView } from "../three/warehouse/view.js";
import { delegate, refs } from "./dom.js";
import { html, setHtml } from "./html.js";
import { count } from "./format.js";

// Locațiile în 3D (Views/Warehouse/Locations.cshtml, cu ?view=3d): depozitul desenat după
// configurația lui (Warehouse/LocationsScene), cu stocul pe locații și rezultatele căutării scoase
// în evidență. Alături: locația aleasă (unde e, ce e în ea, blocarea, din aceeași fereastră ca harta)
// sau, fără una aleasă, depozitul pe scurt (ocuparea, clasele de marfă, ce s-a găsit).
// După o blocare pagina vine din nou de pe server: camera, straturile și locația aleasă rămân.

let remembered = null; // { camera, selected, layers }, între încărcările paginii

const phone = () => window.matchMedia("(max-width: 767.98px)").matches;

function press(buttons, active) {
  for (const button of buttons) {
    const on = active(button);
    button.classList.toggle("active", on);
    button.setAttribute("aria-pressed", on);
  }
}

/**
 * @param {HTMLElement} root pagina (.locations-page)
 * @param {object} page ciclul de viață al paginii (navigator.js)
 * @param {{ scene: object, openLocation: Function, details: Function }} options JSON-ul scenei,
 *        fereastra unei locații și ce e în ea (din pages/warehouse.js)
 */
export function mountLocations3d(root, page, { scene, openLocation, details }) {
  const els = refs(root);
  const layout = scene.layout;
  const classes = new Map((layout.storageClasses ?? []).map((c) => [c.id, c]));
  const perspectives = [...root.querySelectorAll("[data-perspective]")];
  const layerButtons = [...root.querySelectorAll("[data-layer]")];
  const matches = scene.matches ?? null;
  const layers = { structure: true, labels: true, heat: false, ...remembered?.layers };
  let selected = null;

  const entry = (code) => scene.locations[code] ?? { blocked: null, class: null, stock: [] };

  let view;
  try {
    view = createWarehouseView(els.viewport, { onSelect: (hit) => choose(hit?.type === "location" ? hit.code : null) });
  } catch {
    els.sceneMessage.textContent = "Vederea 3D are nevoie de WebGL, pe care browserul nu-l are. Folosește harta rafturilor.";
    return;
  }
  page.cleanup(() => {
    remembered = { camera: view.cameraState(), selected, layers: { ...layers } };
    view.dispose();
  });

  const restore = remembered;
  view.setLayout(layout, { fit: !restore?.camera });
  view.restoreCamera(restore?.camera);
  const slots = new Map(view.slots.map((slot) => [slot.code, slot]));

  const occupied = [];
  const blocked = [];
  for (const [code, location] of Object.entries(scene.locations)) {
    if (location.stock.length > 0) occupied.push({ code, color: classes.get(location.class)?.color });
    if (location.blocked) blocked.push(code);
  }
  const offPlan = new Set([...view.setStock({ occupied, blocked }), ...scene.outside]);
  if (matches) view.setFilter(matches);
  view.setLayers(layers);

  els.sceneMessage.hidden = true;
  for (const button of [...perspectives, ...layerButtons]) button.disabled = false;
  for (const button of perspectives) button.hidden = !view.hasPerspective(button.dataset.perspective);
  press(layerButtons, (button) => layers[button.dataset.layer]);

  // ---------- panoul ----------

  function summary() {
    const total = slots.size;
    const full = occupied.filter(({ code }) => slots.has(code)).length;
    const locked = blocked.filter((code) => slots.has(code)).length;
    const byClass = new Map();
    for (const { code } of occupied) {
      const id = scene.locations[code].class ?? "";
      byClass.set(id, (byClass.get(id) ?? 0) + 1);
    }
    const legend = [...classes.values()].map((c) => html`<li>
      <span class="locations-swatch" style="--swatch: ${c.color}" aria-hidden="true"></span>
      <span>${c.name}${c.mode === "exclusive" ? html` <span class="text-body-secondary">· doar ea</span>` : ""}</span>
      <span class="mono">${byClass.get(c.id) ?? 0}</span>
    </li>`);
    if (byClass.has("")) {
      legend.push(html`<li><span class="locations-swatch" aria-hidden="true"></span><span>Fără clasă</span><span class="mono">${byClass.get("")}</span></li>`);
    }
    const found = matches
      ? html`<section class="locations-found">
          <h3>${matches.length ? count(matches.length, "locație găsită", "locații găsite") : "Nicio locație găsită"}</h3>
          ${matches.length ? html`<div class="locations-codes">${matches.slice(0, 60).map((code) => html`<button type="button" class="stock-place mono" data-select="${code}">${code}</button>`)}</div>` : ""}
        </section>`
      : "";

    return html`
      ${found}
      <dl class="locations-figures">
        <div><dt>Locații</dt><dd>${total}</dd></div>
        <div><dt>Ocupate</dt><dd>${full}</dd></div>
        <div><dt>Libere</dt><dd>${total - full - locked}</dd></div>
        <div><dt>Blocate</dt><dd>${locked}</dd></div>
      </dl>
      ${legend.length ? html`<ul class="locations-legend" role="list" aria-label="Clasele de marfă">${legend}</ul>` : ""}
      <p class="locations-note">În recepție: ${count(scene.areas.receiving, "produs", "produse")} · la expediere: ${count(scene.areas.dispatch, "produs", "produse")}.</p>
      <p class="locations-note">${scene.version
        ? `Configurația publicată, versiunea ${scene.version}.`
        : "Configurația de pornire, făcută din locațiile de acum (nepublicată încă)."}</p>
      ${offPlan.size ? html`<p class="locations-note text-danger">${count(offPlan.size, "locație nu e", "locații nu sunt")} pe plan: ${[...offPlan].slice(0, 8).join(", ")}${offPlan.size > 8 ? " …" : ""}</p>` : ""}
      <p class="locations-hint">Alege o locație în desen: un clic pe raft.</p>`;
  }

  function location(code) {
    const slot = slots.get(code);
    const data = entry(code);
    const rack = layout.racks.find((r) => r.id === slot?.rack);
    const own = classes.get(slot?.storageClass ?? rack?.storageClass);
    const goods = classes.get(data.class);
    return html`
      <p class="locations-where mono">Rândul ${slot?.row ?? "?"} · coloana ${String(slot?.column ?? 0).padStart(2, "0")} · nivelul ${slot?.level ?? "?"}</p>
      ${own ? html`<p class="locations-class"><span class="locations-swatch" style="--swatch: ${own.color}" aria-hidden="true"></span>Rând pentru ${own.name}${own.mode === "exclusive" ? " (doar ea)" : ""}</p>` : ""}
      ${goods && goods !== own && data.stock.length ? html`<p class="locations-class text-danger"><span class="locations-swatch" style="--swatch: ${goods.color}" aria-hidden="true"></span>Marfă ${goods.name}</p>` : ""}
      ${details(data.stock, Boolean(data.blocked), data.blocked ?? "")}
      <div class="locations-actions">
        <button type="button" class="btn btn-sm btn-primary" data-action="open-location" aria-haspopup="dialog">${data.blocked ? "Deblochează raftul" : "Blochează raftul"}</button>
        <button type="button" class="btn btn-sm btn-outline-secondary" data-action="deselect">Înapoi la depozit</button>
      </div>`;
  }

  function render() {
    els.inspectorTitle.textContent = selected ? `Raftul ${selected}` : "Depozitul";
    setHtml(els.inspector, selected ? location(selected) : summary());
  }

  function choose(code, { focus = false } = {}) {
    selected = code && slots.has(code) ? code : null;
    view.select(selected, { focus });
    render();
    if (selected && phone()) els.inspector.scrollIntoView({ block: "nearest" });
  }

  root.addEventListener("click", delegate({
    "[data-perspective]": (button) => {
      press(perspectives, (b) => b === button);
      view.setPerspective(button.dataset.perspective);
    },
    "[data-layer]": (button) => {
      layers[button.dataset.layer] = !layers[button.dataset.layer];
      view.setLayers({ [button.dataset.layer]: layers[button.dataset.layer] });
      press(layerButtons, (b) => layers[b.dataset.layer]);
    },
    "[data-select]": (button) => choose(button.dataset.select, { focus: true }),
    '[data-action="open-location"]': (button) => {
      const data = entry(selected);
      openLocation({ code: selected, blocked: Boolean(data.blocked), reason: data.blocked ?? "", stock: data.stock }, button);
    },
    '[data-action="deselect"]': () => choose(null),
  }));

  // după o căutare cu un singur rezultat, direct la el (camera rămâne doar dacă e aceeași locație,
  // adică pagina a venit din nou după o blocare); altfel locația aleasă înainte
  if (matches?.length === 1) choose(matches[0], { focus: restore?.selected !== matches[0] });
  else choose(restore?.selected ?? null);
}
