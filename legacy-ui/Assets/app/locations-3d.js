import { createWarehouseView } from "../three/warehouse/view.js";
import { delegate, refs } from "./dom.js";
import { html, setHtml } from "./html.js";
import { count, url } from "./format.js";
import { mountPerfPanel, perfRequested } from "./perf-panel.js";
import { toast } from "./toast.js";
import { rackTypeOf } from "../warehouse/rack-types.js";
import { mountPickSimulation, pickChooser } from "./pick-simulation.js";
import { visit } from "../navigator.js";

// Locațiile în 3D (Views/Warehouse/Locations.cshtml, cu ?view=3d): depozitul desenat după
// configurația lui (Warehouse/LocationsScene), cu stocul pe locații și rezultatele căutării scoase
// în evidență. Alături: locația aleasă (unde e, ce e în ea, blocarea, din aceeași fereastră ca harta),
// rândul ales din plăcuța lui de sus (felul, câte locații, ocuparea; în față, cu celelalte rafturi
// aproape transparente) sau, fără nimic ales, depozitul pe scurt (ocuparea, clasele de marfă, ce
// s-a găsit). Cu ?pick=,
// simularea culegerii unei liste (app/pick-simulation.js) ține locul depozitului în panou.
// După o blocare pagina vine din nou de pe server: camera, straturile și locația aleasă rămân.
// Cu ?perf=1, în colțul desenului: cât de repede se desenează pe dispozitivul acesta (perf-panel.js).

let remembered = null; // { camera, selected, rack, layers, walk }, între încărcările paginii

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
  const layers = { structure: true, labels: true, textures: false, heat: false, activity: false, ...remembered?.layers };
  const activity = scene.activity ?? {};
  let selected = null; // codul locației alese
  let chosenRack = null; // id-ul rândului ales

  const entry = (code) => scene.locations[code] ?? { blocked: null, class: null, stock: [] };

  const measure = perfRequested();
  let view;
  try {
    view = createWarehouseView(els.viewport, {
      // pe o locație: doar ea; pe plăcuța de sus a unui rând: tot rândul
      onSelect: (hit) => (hit?.type === "rack" ? chooseRack(hit.id) : choose(hit?.type === "location" ? hit.code : null)),
      keyboard: true,
      measure,
    });
  } catch {
    els.sceneMessage.textContent = "Vederea 3D are nevoie de WebGL, pe care browserul nu-l are. Folosește harta rafturilor.";
    return;
  }
  page.cleanup(() => {
    // plimbarea continuă de unde era (pagina se ia din nou după o blocare); camera, cea de dinainte
    const walk = view.walkState();
    if (view.walking) view.walk(false);
    remembered = { camera: view.cameraState(), selected, rack: chosenRack, layers: { ...layers }, walk };
    simulation?.dispose();
    view.dispose();
  });

  if (measure) mountPerfPanel(view, els.viewport);

  const restore = remembered;
  view.setLayout(layout, { fit: !restore?.camera });
  view.restoreCamera(restore?.camera);
  const slots = new Map(view.slots.map((slot) => [slot.code, slot]));

  const occupied = [];
  const blocked = [];
  for (const [code, location] of Object.entries(scene.locations)) {
    if (location.stock.length > 0) occupied.push({ code, color: classes.get(location.class)?.color, fill: location.fill ?? null });
    if (location.blocked) blocked.push(code);
  }
  const offPlan = new Set([...view.setStock({ occupied, blocked }), ...scene.outside]);
  if (matches) {
    view.setFilter(matches);
    view.point(matches); // săgețile roșii deasupra rafturilor cu ce s-a găsit
  }
  const { activity: showActivity, ...sceneLayers } = layers;
  view.setLayers(sceneLayers);

  // activitatea pe rânduri: culegerile adunate pe raft, față de cel mai folosit
  const picksByRack = new Map();
  const picksByRow = new Map();
  for (const [code, picks] of Object.entries(activity)) {
    const slot = slots.get(code);
    if (!slot) continue;
    picksByRack.set(slot.rack, (picksByRack.get(slot.rack) ?? 0) + picks);
    picksByRow.set(slot.row, (picksByRow.get(slot.row) ?? 0) + picks);
  }
  const busiest = Math.max(0, ...picksByRack.values());
  const activityHeat = () => new Map(layout.racks.map((rack) => [rack.id, busiest ? (picksByRack.get(rack.id) ?? 0) / busiest : 0]));
  if (showActivity) view.showHeat(activityHeat());

  // ---------- simularea culegerii (?pick=) ----------
  const simulation = scene.pick ? mountPickSimulation({ view, scene, onRender: () => render() }) : null;
  const simulate = (id) => visit(url(id ? `warehouse/locations?view=3d&pick=${encodeURIComponent(id)}` : "warehouse/locations?view=3d"));

  // ---------- plimbarea, la ochii unui om ----------
  const walkButton = root.querySelector('[data-action="walk"]');
  function walking(on, state = null) {
    if (on) view.walk(true, { onExit: () => walking(false), state });
    else if (view.walking) view.walk(false);
    walkButton.classList.toggle("active", on);
    walkButton.setAttribute("aria-pressed", String(on));
    els.walkHelp.hidden = !on;
    if (on) press(perspectives, () => false);
  }
  for (const pad of root.querySelectorAll("[data-walk]")) {
    const hold = (on) => (event) => {
      event.preventDefault();
      view.walkPress(pad.dataset.walk, on);
    };
    pad.addEventListener("pointerdown", hold(true));
    for (const type of ["pointerup", "pointerleave", "pointercancel"]) pad.addEventListener(type, hold(false));
  }

  // ---------- ecranul complet: toată fereastra (mesajele și ferestrele rămân), fără barele aplicației ----------
  const fullButton = root.querySelector('[data-action="fullscreen"]');
  function showFullscreen() {
    const on = document.fullscreenElement === document.documentElement;
    fullButton.classList.toggle("active", on);
    fullButton.setAttribute("aria-pressed", String(on));
    // iconița se schimbă din CSS (aria-pressed); textul pentru cititoarele de ecran și sfatul, aici
    fullButton.setAttribute("aria-label", on ? "Ieși din ecran complet" : "Ecran complet");
    fullButton.title = on ? "Ieși din ecran complet (Esc)" : "Ecran complet: desenul și panoul pe tot ecranul (Esc iese)";
  }
  fullButton.hidden = !document.fullscreenEnabled; // pe unele telefoane nu se poate
  page.on(document, "fullscreenchange", showFullscreen);
  showFullscreen();

  // ---------- cum se folosește: panoul din iconița de info ----------
  const helpButton = root.querySelector('[data-action="help"]');
  function help(open) {
    els.help.hidden = !open;
    helpButton.setAttribute("aria-expanded", String(open));
    helpButton.classList.toggle("active", open);
  }
  // se închide la un clic în afara lui și la Esc (atunci Esc nu mai iese și din plimbare)
  page.on(document, "pointerdown", (event) => {
    if (!els.help.hidden && !event.target.closest(".locations-help")) help(false);
  });
  page.on(document, "keydown", (event) => {
    if (event.key === "Escape" && !els.help.hidden) {
      event.stopPropagation();
      help(false);
      helpButton.focus();
    }
  });

  els.sceneMessage.hidden = true;
  walkButton.disabled = false;
  fullButton.disabled = false;
  for (const button of [...perspectives, ...layerButtons]) button.disabled = false;
  for (const button of perspectives) button.hidden = !view.hasPerspective(button.dataset.perspective);
  press(layerButtons, (button) => layers[button.dataset.layer]);

  // ---------- panoul ----------

  /** Câte locații sunt, câte ocupate, libere, blocate, dintre codurile date. */
  function figures(codes) {
    const full = occupied.filter(({ code }) => codes.has(code)).length;
    const locked = blocked.filter((code) => codes.has(code)).length;
    return html`<dl class="locations-figures">
      <div><dt>Locații</dt><dd>${codes.size}</dd></div>
      <div><dt>Ocupate</dt><dd>${full}</dd></div>
      <div><dt>Libere</dt><dd>${codes.size - full - locked}</dd></div>
      <div><dt>Blocate</dt><dd>${locked}</dd></div>
    </dl>`;
  }

  function summary() {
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
      ${figures(new Set(slots.keys()))}
      ${legend.length ? html`<ul class="locations-legend" role="list" aria-label="Clasele de marfă">${legend}</ul>` : ""}
      ${picksByRow.size ? html`<section class="locations-found">
          <h3>Cele mai folosite rânduri (${scene.activityDays} de zile)</h3>
          <ol class="locations-busiest">${[...picksByRow].sort((a, b) => b[1] - a[1]).slice(0, 5).map(([row, picks]) => html`<li><span class="mono">${row}</span><span>${count(picks, "culegere", "culegeri")}</span></li>`)}</ol>
        </section>` : ""}
      <p class="locations-note">În recepție: ${count(scene.areas.receiving, "produs", "produse")} · la expediere: ${count(scene.areas.dispatch, "produs", "produse")}.</p>
      <p class="locations-note">${scene.version
        ? `Configurația publicată, versiunea ${scene.version}.`
        : "Configurația de pornire, făcută din locațiile de acum (nepublicată încă)."}</p>
      ${offPlan.size ? html`<p class="locations-note text-danger">${count(offPlan.size, "locație nu e", "locații nu sunt")} pe plan: ${[...offPlan].slice(0, 8).join(", ")}${offPlan.size > 8 ? " …" : ""}</p>` : ""}
      ${scene.picks ? html`<section class="locations-found">
          <h3>Simulează culegerea</h3>
          <p class="locations-note">Traseul stivuitorului pentru o listă de cules: pe unde merge, în ce ordine și cât durează.</p>
          ${pickChooser(scene.picks)}
        </section>` : ""}
      <p class="locations-hint">Alege o locație în desen: un clic pe ea; tot rândul, din plăcuța lui de sus.</p>`;
  }

  function location(code) {
    const slot = slots.get(code);
    const data = entry(code);
    const rack = layout.racks.find((r) => r.id === slot?.rack);
    const own = classes.get(slot?.storageClass ?? rack?.storageClass);
    const goods = classes.get(data.class);
    return html`
      <p class="locations-where mono">Rândul ${slot?.row ?? "?"} · ${rack?.type === "floor" ? "locul" : "coloana"} ${String(slot?.column ?? 0).padStart(2, "0")} · nivelul ${slot?.level ?? "?"}</p>
      ${rack && rack.type !== "pallet" ? html`<p class="locations-class">${rackTypeOf(rack).label}</p>` : ""}
      ${own ? html`<p class="locations-class"><span class="locations-swatch" style="--swatch: ${own.color}" aria-hidden="true"></span>Rând pentru ${own.name}${own.mode === "exclusive" ? " (doar ea)" : ""}</p>` : ""}
      ${goods && goods !== own && data.stock.length ? html`<p class="locations-class text-danger"><span class="locations-swatch" style="--swatch: ${goods.color}" aria-hidden="true"></span>Marfă ${goods.name}</p>` : ""}
      ${details(data.stock, Boolean(data.blocked), data.blocked ?? "", code, data.fillText ?? "", data.fill ?? null)}
      <div class="locations-actions">
        <button type="button" class="btn btn-sm btn-primary" data-action="open-location" aria-haspopup="dialog">${data.blocked ? "Deblochează raftul" : "Blochează raftul"}</button>
        <a class="btn btn-sm btn-outline-secondary" href="${url(`warehouse/locations/labels?codes=${encodeURIComponent(code)}&format=roll`)}" target="_blank">Etichetă</a>
        <button type="button" class="btn btn-sm btn-outline-secondary" data-action="deselect">${simulation ? "Înapoi la traseu" : "Înapoi la depozit"}</button>
      </div>`;
  }

  /** Rândul ales: felul raftului, coloanele și nivelurile, clasa lui, ocuparea și culegerile. */
  function rackPanel(rack) {
    const own = classes.get(rack.storageClass);
    const codes = new Set([...slots.values()].filter((slot) => slot.rack === rack.id).map((slot) => slot.code));
    const floor = rack.type === "floor";
    const picks = picksByRack.get(rack.id) ?? 0;
    return html`
      <p class="locations-where">${rackTypeOf(rack).label} · ${count(rack.bays.length, floor ? "loc" : "coloană", floor ? "locuri" : "coloane")}${floor ? "" : html` · ${count(rack.levels.length, "nivel", "niveluri")}`}</p>
      ${own ? html`<p class="locations-class"><span class="locations-swatch" style="--swatch: ${own.color}" aria-hidden="true"></span>Rând pentru ${own.name}${own.mode === "exclusive" ? " (doar ea)" : ""}</p>` : ""}
      ${figures(codes)}
      ${picks ? html`<p class="locations-note">${count(picks, "culegere", "culegeri")} în ultimele ${scene.activityDays} de zile.</p>` : ""}
      <div class="locations-actions">
        <button type="button" class="btn btn-sm btn-outline-secondary" data-action="deselect">${simulation ? "Înapoi la traseu" : "Înapoi la depozit"}</button>
      </div>`;
  }

  function render() {
    const rack = chosenRack ? layout.racks.find((item) => item.id === chosenRack) : null;
    els.inspectorTitle.textContent = selected ? `Raftul ${selected}` : rack ? `Rândul ${rack.row}` : simulation ? simulation.title : "Depozitul";
    setHtml(els.inspector, selected ? location(selected) : rack ? rackPanel(rack) : simulation ? simulation.panel() : summary());
    if (!selected && !rack) simulation?.attach(els.inspector);
  }

  /** O locație (codul) sau nimic: doar ea, scoasă în evidență; niciun rând în față. */
  function choose(code, { focus = false } = {}) {
    selected = code && slots.has(code) ? code : null;
    chosenRack = null;
    view.selectRack(null);
    view.select(selected, { focus });
    render();
    if (selected && phone()) els.inspector.scrollIntoView({ block: "nearest" });
  }

  /** Un rând (id): în față, cu datele lui în panou; nicio locație aleasă. */
  function chooseRack(id) {
    chosenRack = layout.racks.some((rack) => rack.id === id) ? id : null;
    selected = null;
    view.select(null);
    view.selectRack(chosenRack);
    render();
    if (chosenRack && phone()) els.inspector.scrollIntoView({ block: "nearest" });
  }

  root.addEventListener("click", delegate({
    "[data-perspective]": (button) => {
      press(perspectives, (b) => b === button);
      view.setPerspective(button.dataset.perspective);
    },
    "[data-layer]": (button) => {
      const layer = button.dataset.layer;
      layers[layer] = !layers[layer];
      // ocuparea și activitatea sunt două hărți de căldură: se vede cel mult una
      if (layer === "activity") {
        if (layers.activity) layers.heat = false;
        view.showHeat(layers.activity ? activityHeat() : null);
      } else {
        if (layer === "heat" && layers.heat) layers.activity = false;
        view.setLayers({ [layer]: layers[layer] });
      }
      press(layerButtons, (b) => layers[b.dataset.layer]);
      render();
    },
    "[data-select]": (button) => choose(button.dataset.select, { focus: true }),
    '[data-action="open-location"]': (button) => {
      const data = entry(selected);
      openLocation({ code: selected, blocked: Boolean(data.blocked), reason: data.blocked ?? "", stock: data.stock, fill: data.fillText ?? "", ratio: data.fill ?? null }, button);
    },
    '[data-action="deselect"]': () => choose(null),
    "[data-sim]": (button) => simulation?.act(button, { close: () => simulate(null) }),
    '[data-action="walk"]': () => walking(!view.walking),
    '[data-action="help"]': () => help(els.help.hidden),
    '[data-action="fullscreen"]': () => {
      if (document.fullscreenElement) document.exitFullscreen();
      else document.documentElement.requestFullscreen().catch(() => toast("Browserul n-a dat voie la ecran complet.", "warning"));
    },
  }));

  // altă listă de simulat
  root.addEventListener("change", (event) => {
    const chooser = event.target.closest("[data-sim-pick]");
    if (chooser?.value) simulate(chooser.value);
  });

  // după o căutare cu un singur rezultat, direct la el (camera rămâne doar dacă e aceeași locație,
  // adică pagina a venit din nou după o blocare); altfel locația aleasă înainte
  if (matches?.length === 1) choose(matches[0], { focus: restore?.selected !== matches[0] });
  else if (restore?.rack) chooseRack(restore.rack);
  else choose(restore?.selected ?? null);
  if (restore?.walk) walking(true, restore.walk);
}
