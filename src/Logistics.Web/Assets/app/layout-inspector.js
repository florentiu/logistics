import { html } from "./html.js";
import { count, url } from "./format.js";
import { locationCode } from "../three/warehouse/layout.js";
import { aisleOf, locationCount, zoneKinds } from "../three/warehouse/rules.js";
import {
  baysOf, keepLevel, levelsOf, numberingFor, retypeRack, rotateRack, updateDock, updateEquipment, updateRack, updateZone,
} from "../three/warehouse/edit.js";
import { RACK_TYPES, heightFor, rackTypeOf, rackTypes } from "../three/warehouse/rack-types.js";

// Panoul de proprietăți al editorului (pages/layout.js): ce se vede pentru elementul ales (un raft,
// o zonă, o rampă, un echipament, mai multe) sau, fără niciunul, hala, clasele de marfă și ce
// oprește publicarea. Câmpurile au data-field; ce scrie omul devine un document nou (fieldChange).
// Măsurile se scriu în metri, documentul le ține în mm.

export const ZONE_LABELS = {
  receiving: "Recepție",
  dispatch: "Expediere",
  staging: "Pregătire",
  charging: "Încărcare AGV",
  quarantine: "Carantină",
  aisle: "Culoar",
  highway: "Cale principală",
  storage: "Zona rafturilor",
  custom: "Altă zonă",
};

export const EQUIPMENT_LABELS = { conveyor: "Bandă transportoare", charger: "Stație de încărcare AGV", agv: "AGV" };

const WALLS = { N: "Nord", S: "Sud", E: "Est", W: "Vest" };
const FACING = { 0: "nord", 90: "vest", 180: "sud", 270: "est" };

const meters = (mm) => (mm == null ? "" : String(Math.round(mm) / 1000));
const mmOf = (input) => {
  const value = Number(String(input.value).replace(",", "."));
  return input.value === "" || !Number.isFinite(value) ? null : Math.round(value * 1000);
};
const intOf = (input) => {
  const value = Number(input.value);
  return input.value === "" || !Number.isInteger(value) ? null : value;
};

function number(label, field, mm, { min = 0, step = 0.01, unit = "m", hint = "" } = {}) {
  return html`<label class="layout-field">
    <span>${label}</span>
    <span class="layout-input"><input type="number" class="form-control form-control-sm" data-field="${field}" value="${meters(mm)}" min="${min}" step="${step}" inputmode="decimal"><span class="layout-unit">${unit}</span></span>
    ${hint ? html`<small>${hint}</small>` : ""}
  </label>`;
}

function whole(label, field, value, { min = 1, max = 999 } = {}) {
  return html`<label class="layout-field">
    <span>${label}</span>
    <input type="number" class="form-control form-control-sm" data-field="${field}" value="${value}" min="${min}" max="${max}" step="1" inputmode="numeric">
  </label>`;
}

// sarcina pe locație, în kg (gol: nu se știe, sau ca rândul)
function kilograms(label, field, value, placeholder) {
  return html`<label class="layout-field">
    <span>${label}</span>
    <span class="layout-input"><input type="number" class="form-control form-control-sm" data-field="${field}" value="${value ?? ""}" min="1" max="100000" step="1" inputmode="numeric" placeholder="${placeholder}"><span class="layout-unit">kg</span></span>
  </label>`;
}

function text(label, field, value, { max = 60, upper = false, placeholder = "" } = {}) {
  return html`<label class="layout-field">
    <span>${label}</span>
    <input type="text" class="form-control form-control-sm${upper ? " mono" : ""}" data-field="${field}" value="${value ?? ""}" maxlength="${max}" placeholder="${placeholder}"${upper ? html` autocapitalize="characters" spellcheck="false"` : ""}>
  </label>`;
}

function select(label, field, value, options) {
  return html`<label class="layout-field">
    <span>${label}</span>
    <select class="form-select form-select-sm" data-field="${field}">
      ${options.map(([key, title]) => html`<option value="${key}"${String(key) === String(value) ? html` selected` : ""}>${title}</option>`)}
    </select>
  </label>`;
}

const classOptions = (layout, none = "Orice marfă") => [["", none], ...layout.storageClasses.map((c) => [c.id, c.name])];

/** Măsurile egale ale unei liste (lățimea coloanelor), sau null dacă diferă. */
const same = (values) => (values.every((v) => v === values[0]) ? values[0] : null);

function rackForm(layout, rack) {
  const widths = rack.bays.map((bay) => bay.width);
  const width = same(widths);
  const elevations = rack.levels.map((level) => level.elevation);
  const pitches = elevations.slice(1).map((e, i) => e - elevations[i]);
  const pitch = pitches.length ? same(pitches) : 1500;
  const skip = new Set((rack.skip ?? []).map((cell) => `${cell.column}:${cell.level}`));
  const along = rack.rotation % 180 === 0;
  const startEnd = along ? ["vest", "est"] : ["nord", "sud"];
  const column01 = numberingFor(rack.rotation, "start") === rack.numbering ? "start" : "end";
  const locations = rack.bays.length * rack.levels.length - skip.size;
  const last = locationCode(rack.row, rack.bays.length, rack.levels.length);
  const type = rackTypeOf(rack);
  const label = type.fields;
  const floor = rack.type === "floor";

  return html`
    <p class="layout-summary"><span class="mono">${locationCode(rack.row, 1, 1)} … ${last}</span> · ${count(locations, "locație", "locații")}</p>
    <div class="layout-grid">
      ${select("Felul", "type", rack.type ?? "pallet", rackTypes.map((key) => [key, RACK_TYPES[key].label]))}
      ${text("Rândul", "row", rack.row, { max: 4, upper: true })}
      ${select("Clasa de marfă", "storageClass", rack.storageClass ?? "", classOptions(layout))}
      ${number("De la vest (x)", "x", rack.x)}
      ${number("De la nord (z)", "z", rack.z)}
      ${select("Fața spre", "rotation", rack.rotation, [[0, "nord (0°)"], [90, "vest (90°)"], [180, "sud (180°)"], [270, "est (270°)"]])}
      ${select(floor ? "Locul 01 la" : "Coloana 01 la", "column01", column01, [["start", startEnd[0]], ["end", startEnd[1]]])}
      ${number(label.depth, "depth", rack.depth)}
      ${number(label.height, "height", rack.height)}
      ${whole(label.bays, "bays", rack.bays.length, { max: 200 })}
      ${number(label.bayWidth, "bayWidth", width, { hint: width == null ? "Diferite: vezi mai jos." : "" })}
      ${whole(label.levels, "levels", rack.levels.length, { max: floor ? 8 : 30 })}
      ${number(label.pitch, "pitch", pitch, { hint: pitch == null ? "Diferit: vezi mai jos." : "" })}
      ${label.firstLevel ? number(label.firstLevel, "firstLevel", elevations[0] ?? 0) : ""}
      ${kilograms("Sarcina pe locație", "maxLoad", rack.maxLoad, "Nu se știe")}
    </div>
    <p class="layout-note">${type.note}</p>
    <details class="layout-details">
      <summary>${floor ? "Locurile, unul câte unul" : "Coloanele, una câte una"}</summary>
      <div class="layout-list">${rack.bays.map((bay, i) => number(`${floor ? "Locul" : "Coloana"} ${String(i + 1).padStart(2, "0")}`, `bay.${i}`, bay.width))}</div>
    </details>
    <details class="layout-details">
      <summary>Nivelurile, unul câte unul</summary>
      <div class="layout-list">${rack.levels.map((level, i) => html`<div class="layout-level">
        ${number(`Nivelul ${i + 1}`, `level.${i}`, level.elevation)}
        ${select("Clasa", `levelClass.${i}`, level.storageClass ?? "", classOptions(layout, "Ca rândul"))}
        ${kilograms("Sarcina", `levelLoad.${i}`, level.maxLoad, "Ca rândul")}
      </div>`)}</div>
    </details>
    <details class="layout-details"${skip.size ? html` open` : ""}>
      <summary>Celule fără locație (${skip.size})</summary>
      <p class="layout-note">Apasă o celulă ca să nu mai fie locație (deasupra unei uși, lângă un stâlp). Sus e ultimul nivel.</p>
      <div class="layout-cells" style="--columns: ${rack.bays.length}" role="group" aria-label="Celulele rândului ${rack.row}">
        ${[...rack.levels].map((_, l) => rack.levels.length - l).map((level) => rack.bays.map((_, c) => {
          const off = skip.has(`${c + 1}:${level}`);
          const code = locationCode(rack.row, c + 1, level);
          return html`<button type="button" class="layout-cell${off ? " is-off" : ""}" data-cell="${c + 1}:${level}" aria-pressed="${off}" title="${code}${off ? " · fără locație" : ""}"><span class="visually-hidden">${code}</span></button>`;
        }))}
      </div>
    </details>
    <div class="layout-actions">
      <button type="button" class="btn btn-sm btn-outline-secondary" data-action="rotate">Rotește 90°</button>
      <button type="button" class="btn btn-sm btn-outline-secondary" data-action="duplicate">Duplică</button>
      <button type="button" class="btn btn-sm btn-outline-secondary" data-action="pair">Pereche spate în spate</button>
      <button type="button" class="btn btn-sm btn-outline-danger" data-action="delete">Șterge</button>
      <a class="btn btn-sm btn-outline-secondary" href="${url(`warehouse/labels?rows=${encodeURIComponent(rack.row)}`)}" target="_blank" title="Etichetele locațiilor publicate ale rândului">Etichete</a>
    </div>
    <p class="layout-note">Fața raftului (linia groasă) e spre ${FACING[rack.rotation]}: acolo trebuie să rămână culoarul de ${meters(aisleOf(layout))} m.</p>`;
}

function zoneForm(zone) {
  return html`
    <div class="layout-grid">
      ${select("Felul", "kind", zone.kind, zoneKinds.map((kind) => [kind, ZONE_LABELS[kind] ?? kind]))}
      ${text("Numele, scris pe podea", "name", zone.name, { max: 60 })}
      ${number("De la vest (x)", "x", zone.x)}
      ${number("De la nord (z)", "z", zone.z)}
      ${number("Lungimea (est–vest)", "length", zone.length)}
      ${number("Lățimea (nord–sud)", "width", zone.width)}
    </div>
    <div class="layout-actions"><button type="button" class="btn btn-sm btn-outline-danger" data-action="delete">Șterge</button></div>`;
}

function dockForm(dock, layout, numbers) {
  const wall = dock.wall === "N" || dock.wall === "S" ? "de la colțul de vest" : "de la colțul de nord";
  const known = numbers.length ? `Rampele de la Sosiri: ${numbers.join(", ")}.` : "";
  return html`
    <div class="layout-grid">
      ${whole("Numărul", "number", dock.number, { max: 999 })}
      ${select("Peretele", "wall", dock.wall, Object.entries(WALLS))}
      ${number(`Mijlocul ușii, ${wall}`, "offset", dock.offset)}
      ${number("Lățimea ușii", "width", dock.width)}
      ${text("Scris deasupra ușii", "name", dock.name, { max: 30, placeholder: `RAMPA ${String(dock.number).padStart(2, "0")}` })}
      ${text("Scris pe asfalt", "floorLabel", dock.floorLabel, { max: 60 })}
    </div>
    ${known ? html`<p class="layout-note">${known}</p>` : ""}
    <div class="layout-actions"><button type="button" class="btn btn-sm btn-outline-danger" data-action="delete">Șterge</button></div>`;
}

function equipmentForm(item) {
  return html`
    <div class="layout-grid">
      ${select("Felul", "kind", item.kind, Object.entries(EQUIPMENT_LABELS))}
      ${text("Numele", "name", item.name, { max: 60 })}
      ${number("De la vest (x)", "x", item.x)}
      ${number("De la nord (z)", "z", item.z)}
      ${select("Rotația", "rotation", item.rotation ?? 0, [[0, "0°"], [90, "90°"], [180, "180°"], [270, "270°"]])}
      ${item.kind === "conveyor" ? number("Lungimea benzii", "length", item.length ?? 10000) : ""}
    </div>
    <div class="layout-actions"><button type="button" class="btn btn-sm btn-outline-danger" data-action="delete">Șterge</button></div>`;
}

function classesForm(layout) {
  const used = new Map();
  for (const rack of layout.racks) if (rack.storageClass) used.set(rack.storageClass, (used.get(rack.storageClass) ?? 0) + 1);
  return html`
    <section class="layout-section" aria-labelledby="layout-classes-title">
      <h3 id="layout-classes-title">Clasele de marfă</h3>
      <p class="layout-note">Ce marfă stă pe un rând: după începutul codului (EL-, PH-) sau după cod. „Doar ea”: rândurile clasei nu primesc altă marfă.</p>
      ${layout.storageClasses.map((c) => html`<fieldset class="layout-class" data-class="${c.id}">
        <legend class="visually-hidden">${c.name}</legend>
        <div class="layout-class-head">
          <input type="color" class="form-control form-control-color form-control-sm" data-field="class.color" value="${c.color}" aria-label="Culoarea clasei ${c.name}">
          <input type="text" class="form-control form-control-sm" data-field="class.name" value="${c.name}" maxlength="40" aria-label="Numele clasei">
          <button type="button" class="btn btn-sm btn-outline-danger" data-action="remove-class" aria-label="Șterge clasa ${c.name}">×</button>
        </div>
        <div class="layout-grid">
          ${select("Rândurile ei", "class.mode", c.mode ?? "preferred", [["preferred", "o preferă"], ["exclusive", "doar ea"]])}
          ${text("Începutul codului", "class.prefixes", (c.prefixes ?? []).join(", "), { max: 2000, placeholder: "EL-, TV-" })}
        </div>
        <label class="layout-field"><span>Coduri (câte unul pe rând)</span>
          <textarea class="form-control form-control-sm mono" rows="2" data-field="class.products">${(c.products ?? []).join("\n")}</textarea>
        </label>
        <p class="layout-note">${used.get(c.id) ? count(used.get(c.id), "rând", "rânduri") : "Pe niciun rând încă."}</p>
      </fieldset>`)}
      <button type="button" class="btn btn-sm btn-outline-secondary" data-action="add-class">+ Clasă de marfă</button>
    </section>`;
}

function issuesList(issues) {
  if (!issues.length) return html`<p class="layout-ok">Gata de publicat: nicio regulă încălcată.</p>`;
  return html`<section class="layout-section" aria-labelledby="layout-issues-title">
    <h3 id="layout-issues-title" class="text-danger">De rezolvat înainte de publicare (${issues.length})</h3>
    <ul class="layout-issues" role="list">${issues.slice(0, 40).map((issue) => html`<li>
      ${issue.id ? html`<button type="button" class="btn btn-link btn-sm p-0" data-pick="${issue.kind}:${issue.id}">${issue.message}</button>` : issue.message}
    </li>`)}</ul>
  </section>`;
}

/**
 * Ce arată panoul: titlul și formularul.
 * @param {{ layout: object, picked: { kind: string, item: object }[], issues: object[], docks: number[] }} state
 */
export function inspector({ layout, picked, issues, docks }) {
  if (picked.length === 1) {
    const [{ kind, item }] = picked;
    if (kind === "rack") return { title: `Rândul ${item.row}`, body: rackForm(layout, item) };
    if (kind === "zone") return { title: item.name || ZONE_LABELS[item.kind] || "Zona", body: zoneForm(item) };
    if (kind === "dock") return { title: `Rampa ${item.number}`, body: dockForm(item, layout, docks) };
    return { title: item.name || EQUIPMENT_LABELS[item.kind] || "Echipament", body: equipmentForm(item) };
  }
  if (picked.length > 1) {
    const racks = picked.filter((p) => p.kind === "rack");
    return {
      title: `${picked.length} elemente alese`,
      body: html`
        <p class="layout-summary">${racks.length ? count(racks.length, "raft", "rafturi") : ""}${racks.length && racks.length < picked.length ? " și " : ""}${racks.length < picked.length ? count(picked.length - racks.length, "alt element", "alte elemente") : ""}. Trage-le pe plan ca să le muți împreună.</p>
        ${racks.length ? select("Clasa de marfă a rândurilor", "bulkClass", same(racks.map((r) => r.item.storageClass ?? "")) ?? "*", [["*", "—"], ...classOptions(layout)]) : ""}
        <div class="layout-actions"><button type="button" class="btn btn-sm btn-outline-danger" data-action="delete">Șterge tot ce e ales</button></div>`,
    };
  }
  const { building } = layout;
  return {
    title: "Hala",
    body: html`
      <p class="layout-summary">${count(layout.racks.length, "rând", "rânduri")} · ${count(locationCount(layout), "locație", "locații")} · ${count(layout.zones.length, "zonă", "zone")} · ${count(layout.docks.length, "rampă", "rampe")}</p>
      <div class="layout-grid">
        ${number("Lungimea (est–vest)", "building.length", building.length)}
        ${number("Lățimea (nord–sud)", "building.width", building.width)}
        ${number("Înălțimea liberă", "building.height", building.height)}
        ${number("Între stâlpi", "building.columnSpacing", building.columnSpacing ?? 7700, { hint: "Pe pereții de nord și de sud." })}
        ${number("Culoarul din fața rafturilor", "minAisle", aisleOf(layout), { hint: "Cât lasă stivuitorul: frontal ~3,5 m, retractabil ~2,8 m." })}
      </div>
      ${issuesList(issues)}
      ${classesForm(layout)}`,
  };
}

// fără cheia dată, dacă `drop` (un nivel fără clasă sau sarcină proprie e „ca rândul”)
function without(object, key, drop) {
  if (!drop) return object;
  const { [key]: _, ...rest } = object;
  return rest;
}

/**
 * Documentul după ce omul a scris în câmpul `input` (data-field), pentru elementul ales; null dacă
 * valoarea nu e de folosit (gol, nu e număr).
 */
export function fieldChange(layout, picked, input) {
  const field = input.dataset.field;

  if (field.startsWith("building.") || field === "minAisle") {
    const value = mmOf(input);
    if (value === null) return null;
    return field === "minAisle" ? { ...layout, minAisle: value } : { ...layout, building: { ...layout.building, [field.slice(9)]: value } };
  }

  if (field.startsWith("class.")) {
    const id = input.closest("[data-class]").dataset.class;
    const key = field.slice(6);
    const list = (value) => value.split(key === "products" ? /\n/ : /[,;\s]+/).map((s) => s.trim()).filter(Boolean);
    const value = key === "prefixes" || key === "products" ? list(input.value) : input.value;
    return { ...layout, storageClasses: layout.storageClasses.map((c) => (c.id === id ? { ...c, [key]: value } : c)) };
  }

  if (field === "bulkClass") {
    if (input.value === "*") return null;
    const ids = new Set(picked.filter((p) => p.kind === "rack").map((p) => p.item.id));
    return { ...layout, racks: layout.racks.map((rack) => (ids.has(rack.id) ? { ...rack, storageClass: input.value || null } : rack)) };
  }

  if (picked.length !== 1) return null;
  const [{ kind, item }] = picked;

  if (kind === "rack") {
    const set = (change) => updateRack(layout, item.id, () => change);
    switch (field) {
      case "type": return retypeRack(layout, item.id, input.value);
      case "maxLoad": {
        if (input.value === "") return set({ maxLoad: null });
        const kg = intOf(input);
        return kg === null ? null : set({ maxLoad: kg });
      }
      case "row": return set({ row: input.value.trim().toUpperCase() });
      case "storageClass": return set({ storageClass: input.value || null });
      case "rotation": return rotateRack(layout, item.id, Number(input.value) - item.rotation);
      case "column01": return set({ numbering: numberingFor(item.rotation, input.value) });
      case "bays": {
        const n = intOf(input);
        if (n === null || n < 1) return null;
        const width = item.bays.at(-1)?.width ?? 1800;
        return set({ bays: Array.from({ length: n }, (_, i) => item.bays[i] ?? { width }) });
      }
      case "bayWidth": {
        const width = mmOf(input);
        return width === null ? null : set({ bays: baysOf(item.bays.length, width) });
      }
      case "levels": case "pitch": case "firstLevel": {
        const n = field === "levels" ? intOf(input) : item.levels.length;
        const elevations = item.levels.map((l) => l.elevation);
        // la stivuirea la sol, primul palet e pe podea
        const first = item.type === "floor" ? 0 : field === "firstLevel" ? mmOf(input) : elevations[0] ?? 150;
        const pitch = field === "pitch" ? mmOf(input) : (elevations.length > 1 ? elevations[1] - elevations[0] : rackTypeOf(item).preset.pitch);
        if (n === null || n < 1 || first === null || pitch === null) return null;
        const levels = levelsOf(n, first, pitch).map((level, i) => keepLevel(level, item.levels[i]));
        // stâlpii (stiva) cresc dacă nivelurile trec de ei; la sol, stiva e cât paleții
        const top = heightFor(item.type, levels, pitch);
        return set({ levels, height: item.type === "floor" ? top : Math.max(item.height, top) });
      }
      default: {
        const [name, index] = field.split(".");
        const i = Number(index);
        if (name === "bay") {
          const width = mmOf(input);
          return width === null ? null : set({ bays: item.bays.map((bay, j) => (j === i ? { width } : bay)) });
        }
        if (name === "level") {
          const elevation = mmOf(input);
          return elevation === null ? null : set({ levels: item.levels.map((level, j) => (j === i ? { ...level, elevation } : level)) });
        }
        if (name === "levelClass") {
          return set({ levels: item.levels.map((level, j) => (j === i ? without({ ...level, storageClass: input.value }, "storageClass", !input.value) : level)) });
        }
        if (name === "levelLoad") {
          const kg = input.value === "" ? null : intOf(input);
          if (input.value !== "" && kg === null) return null;
          return set({ levels: item.levels.map((level, j) => (j === i ? without({ ...level, maxLoad: kg }, "maxLoad", kg === null) : level)) });
        }
        const value = mmOf(input);
        return value === null ? null : set({ [field]: value });
      }
    }
  }

  if (kind === "zone") {
    if (field === "kind" || field === "name") return updateZone(layout, item.id, () => ({ [field]: input.value }));
    const value = mmOf(input);
    return value === null ? null : updateZone(layout, item.id, () => ({ [field]: value }));
  }

  if (kind === "dock") {
    if (field === "number") {
      const value = intOf(input);
      return value === null ? null : updateDock(layout, item.id, () => ({ number: value }));
    }
    if (field === "wall" || field === "name" || field === "floorLabel") {
      return updateDock(layout, item.id, () => ({ [field]: input.value || undefined }));
    }
    const value = mmOf(input);
    return value === null ? null : updateDock(layout, item.id, () => ({ [field]: value }));
  }

  if (field === "kind" || field === "name") return updateEquipment(layout, item.id, () => ({ [field]: input.value }));
  if (field === "rotation") return updateEquipment(layout, item.id, () => ({ rotation: Number(input.value) }));
  const value = mmOf(input);
  return value === null ? null : updateEquipment(layout, item.id, () => ({ [field]: value }));
}

/** Celula (coloana:nivelul) apăsată: locație sau nu. */
export function toggleCell(layout, rackId, cell) {
  const [column, level] = cell.split(":").map(Number);
  return updateRack(layout, rackId, (rack) => {
    const skip = rack.skip ?? [];
    const off = skip.some((c) => c.column === column && c.level === level);
    return { skip: off ? skip.filter((c) => !(c.column === column && c.level === level)) : [...skip, { column, level }] };
  });
}
