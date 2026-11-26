// Schimbările configurației depozitului, ca funcții pure: primesc documentul și întorc altul nou
// (cel vechi rămâne neatins, pentru anulare). Măsurile în mm, întregi. Le folosește editorul
// (pages/layout.js); le verifică testele (tests/js).

import { rackFootprint, rackLength } from "./layout.js";
import { RACK_TYPES, heightFor } from "./rack-types.js";
import { aisleOf } from "./rules.js";

export const FLUE = 100; // între două rafturi spate în spate (mm)
export const GRID = 100; // pasul de fixare pe plan (mm)

/** Un id nou, cu prefixul dat, care nu e în listă. */
export function newId(prefix, items = []) {
  return availableId(prefix, new Set(items.map((item) => item.id)), items.length + 1);
}

function availableId(prefix, taken, start) {
  for (let n = start; ; n++) {
    const id = `${prefix}-${n}`;
    if (!taken.has(id)) return id;
  }
}

/** Codurile de rând în ordine: A … Z, AA … AZ, BA …; primul liber de la `from` (inclusiv). */
export function* rowCodes(from = "A") {
  const toNumber = (code) => [...code].reduce((n, c) => n * 26 + (c.charCodeAt(0) - 64), 0);
  const toCode = (n) => {
    let code = "";
    for (; n > 0; n = Math.floor((n - 1) / 26)) code = String.fromCharCode(65 + ((n - 1) % 26)) + code;
    return code;
  };
  const start = /^[A-Z]{1,4}$/.test(from) ? toNumber(from) : 1;
  for (let n = start; n <= toNumber("ZZZZ"); n++) yield toCode(n);
}

/** Primele `count` coduri de rând nefolosite. */
export function freeRows(layout, count = 1, from = "A") {
  const used = new Set(layout.racks.map((rack) => rack.row));
  const rows = [];
  for (const code of rowCodes(from)) {
    if (rows.length === count) break;
    if (!used.has(code)) rows.push(code);
  }
  return rows;
}

/** Un nivel nou (altă înălțime) cu ce avea al lui de dinainte: clasa și sarcina, dacă erau. */
export function keepLevel(level, before) {
  const kept = { ...level };
  if (before?.storageClass) kept.storageClass = before.storageClass;
  if (before?.maxLoad != null) kept.maxLoad = before.maxLoad;
  return kept;
}

/** Nivelurile: primul la `first`, apoi din `pitch` în `pitch` (mm). */
export const levelsOf = (count, first = 150, pitch = 1500) =>
  Array.from({ length: count }, (_, i) => ({ elevation: first + i * pitch }));

export const baysOf = (count, width = 1800) => Array.from({ length: count }, () => ({ width }));

/**
 * Coloana 01 la capătul de vest sau de nord ("start") ori la cel de est sau de sud ("end"), pentru
 * rotația dată: ce numerotare îi trebuie raftului.
 */
export function numberingFor(rotation, column01 = "start") {
  const forwardAtStart = rotation === 0 || rotation === 270;
  return (column01 === "start") === forwardAtStart ? "forward" : "reverse";
}

const replace = (list, id, change) => list.map((item) => (item.id === id ? { ...item, ...change(item) } : item));

export const updateRack = (layout, id, change) => ({ ...layout, racks: replace(layout.racks, id, change) });
export const updateZone = (layout, id, change) => ({ ...layout, zones: replace(layout.zones, id, change) });
export const updateDock = (layout, id, change) => ({ ...layout, docks: replace(layout.docks, id, change) });
export const updateEquipment = (layout, id, change) => ({ ...layout, equipment: replace(layout.equipment, id, change) });

const alongX = (dock) => dock.wall === "N" || dock.wall === "S";

function shifted(kind, item, dx, dz) {
  return kind === "dock"
    ? { ...item, offset: item.offset + (alongX(item) ? dx : dz) }
    : { ...item, x: item.x + dx, z: item.z + dz };
}

/** Scoate elementele cu id-urile date (din orice listă). */
export function remove(layout, ids) {
  const gone = new Set(ids);
  const keep = (list) => list.filter((item) => !gone.has(item.id));
  return { ...layout, racks: keep(layout.racks), zones: keep(layout.zones), docks: keep(layout.docks), equipment: keep(layout.equipment) };
}

/** Mută elementele date cu (dx, dz) mm; rampele alunecă pe peretele lor. */
export function move(layout, ids, dx, dz) {
  const moving = new Set(ids);
  const shift = (kind) => (item) => moving.has(item.id) ? shifted(kind, item, dx, dz) : item;
  return {
    ...layout,
    racks: layout.racks.map(shift("rack")),
    zones: layout.zones.map(shift("zone")),
    equipment: layout.equipment.map(shift("equipment")),
    docks: layout.docks.map(shift("dock")),
  };
}

const positionKey = (kind, item) => kind === "dock" ? `${item.wall}:${item.offset}` : `${item.x}:${item.z}`;

/** Lipește selecția la cursor sau lângă sursă, cu identificatori liberi în document. */
export function pasteItems(layout, items, at = null) {
  if (!items.length) return { layout, ids: [] };
  const lists = { rack: [...layout.racks], zone: [...layout.zones], dock: [...layout.docks], equipment: [...layout.equipment] };
  const { dx, dz } = pasteOffset(layout, lists, items, at);
  const usedIds = new Set(Object.values(lists).flatMap((list) => list.map((item) => item.id)));
  const rows = freeRows(layout, items.filter(({ kind }) => kind === "rack").length);
  const classes = new Set(layout.storageClasses.map(({ id }) => id));
  const dockNumbers = new Set(layout.docks.map(({ number }) => number));
  let rowIndex = 0;
  let dockNumber = 1;

  const ids = items.map(({ kind, item }) => {
    const list = lists[kind];
    const copy = shifted(kind, structuredClone(item), dx, dz);
    copy.id = availableId(kind, usedIds, list.length + 1);
    usedIds.add(copy.id);
    if (kind === "rack") {
      copy.row = rows[rowIndex++];
      for (const part of [copy, ...copy.levels]) {
        if (part.storageClass != null && !classes.has(part.storageClass)) part.storageClass = null;
      }
    }
    if (kind === "dock") {
      while (dockNumbers.has(dockNumber)) dockNumber++;
      copy.number = dockNumber++;
    }
    list.push(copy);
    return copy.id;
  });

  return { layout: { ...layout, racks: lists.rack, zones: lists.zone, docks: lists.dock, equipment: lists.equipment }, ids };
}

function pasteOffset(layout, lists, items, at) {
  const boxes = items.map(({ kind, item }) => boundsOf(layout, kind, item));
  const left = Math.min(...boxes.map((b) => b.x));
  const top = Math.min(...boxes.map((b) => b.z));
  const right = Math.max(...boxes.map((b) => b.x + b.length));
  const bottom = Math.max(...boxes.map((b) => b.z + b.width));
  const overSource = at && boxes.some((b) => at.x >= b.x && at.x <= b.x + b.length && at.z >= b.z && at.z <= b.z + b.width);
  const target = overSource ? null : at;
  const snap = (mm) => Math.round(mm / GRID) * GRID;
  let dx = target ? snap(target.x - (left + right) / 2) : 0;
  let dz = target ? snap(target.z - (top + bottom) / 2) : 0;

  // O lipire repetată în același loc lasă loc pentru exemplarul anterior.
  const hasRack = items.some(({ kind }) => kind === "rack");
  const docks = items.filter(({ kind }) => kind === "dock").map(({ item }) => item);
  const stepX = docks.length ? docks.some(alongX) : items[0].kind === "rack" && items[0].item.rotation % 180 !== 0;
  const stepZ = !stepX || docks.some((dock) => !alongX(dock));
  const gap = hasRack ? aisleOf(layout) : 500;
  const step = (start, end, limit) => {
    const distance = Math.ceil((end - start + gap) / GRID) * GRID;
    return limit - end >= distance || limit - end >= start ? distance : -distance;
  };
  const stepDx = stepX ? step(left + dx, right + dx, layout.building.length) : 0;
  const stepDz = stepZ ? step(top + dz, bottom + dz, layout.building.width) : 0;
  const occupied = Object.fromEntries(Object.entries(lists).map(([kind, list]) => [kind, new Set(list.map((item) => positionKey(kind, item)))]));
  while (items.some(({ kind, item }) => occupied[kind].has(positionKey(kind, shifted(kind, item, dx, dz))))) {
    dx += stepDx;
    dz += stepDz;
  }
  return { dx, dz };
}

/** Rotește un raft cu `by` grade (90, 180, 270) în jurul mijlocului lui; coloana 01 rămâne la același capăt al raftului. */
export function rotateRack(layout, id, by = 90) {
  return updateRack(layout, id, (rack) => {
    const before = rackFootprint(rack);
    const rotation = (((rack.rotation + by) % 360) + 360) % 360;
    const after = rackFootprint({ ...rack, rotation });
    const cx = before.x + before.length / 2;
    const cz = before.z + before.width / 2;
    return { rotation, x: Math.round(cx - after.length / 2), z: Math.round(cz - after.width / 2) };
  });
}

/**
 * Raftul trece la alt fel (rack-types.js): primește măsurile acelui fel (adâncimea, lățimea
 * coloanelor, nivelurile, înălțimea), cu același număr de coloane și de niveluri; locul, rândul,
 * fața, clasele și celulele sărite rămân.
 */
export function retypeRack(layout, id, type) {
  const kind = RACK_TYPES[type];
  if (!kind) return layout;
  return updateRack(layout, id, (rack) => {
    if (rack.type === type) return {};
    const { depth, bay, firstLevel, pitch } = kind.preset;
    const count = type === "floor" ? Math.min(rack.levels.length, 8) : rack.levels.length; // cel mult 8 paleți în stivă
    const levels = levelsOf(count, firstLevel, pitch).map((level, i) => keepLevel(level, rack.levels[i]));
    const skip = (rack.skip ?? []).filter((cell) => cell.level <= count);
    return { type, depth, bays: baysOf(rack.bays.length, bay), levels, skip, height: heightFor(type, levels, pitch) };
  });
}

/** Un raft nou, ca ultimul (sau cu măsurile obișnuite), cu primul rând liber, la (x, z). */
export function addRack(layout, x, z) {
  const template = layout.racks.at(-1);
  const levels = template?.levels.map(({ elevation }) => ({ elevation })) ?? levelsOf(4);
  const rack = {
    id: newId("rack", layout.racks),
    row: freeRows(layout)[0],
    type: template?.type ?? "pallet",
    x: Math.round(x / GRID) * GRID,
    z: Math.round(z / GRID) * GRID,
    rotation: 0,
    numbering: numberingFor(0, "end"),
    depth: template?.depth ?? 1100,
    height: template?.height ?? 6150,
    bays: template?.bays.map(({ width }) => ({ width })) ?? baysOf(10),
    levels,
    storageClass: null,
    skip: [],
  };
  return { layout: { ...layout, racks: [...layout.racks, rack] }, id: rack.id };
}

/** O copie a raftului, cu primul rând liber, alături (după culoar, pe partea din spate). */
export function duplicateRack(layout, id) {
  const rack = layout.racks.find((r) => r.id === id);
  if (!rack) return { layout, id: null };
  const across = rack.depth + aisleOf(layout);
  const offset = rack.rotation === 0 ? { z: across } : rack.rotation === 180 ? { z: -across } : rack.rotation === 90 ? { x: across } : { x: -across };
  const copy = {
    ...structuredClone(rack),
    id: newId("rack", layout.racks),
    row: freeRows(layout)[0],
    x: rack.x + (offset.x ?? 0),
    z: rack.z + (offset.z ?? 0),
  };
  return { layout: { ...layout, racks: [...layout.racks, copy] }, id: copy.id };
}

/**
 * Perechea spate în spate a raftului: aceleași măsuri, întors cu fața în partea cealaltă, lipit de
 * spatele lui (cu FLUE între ele), cu coloana 01 la același capăt.
 */
export function pairRack(layout, id) {
  const rack = layout.racks.find((r) => r.id === id);
  if (!rack) return { layout, id: null };
  const gap = rack.depth + FLUE;
  const place = { 0: { z: gap }, 180: { z: -gap }, 90: { x: gap }, 270: { x: -gap } }[rack.rotation];
  const partner = {
    ...structuredClone(rack),
    id: newId("rack", layout.racks),
    row: freeRows(layout)[0],
    rotation: (rack.rotation + 180) % 360,
    numbering: rack.numbering === "forward" ? "reverse" : "forward",
    x: rack.x + (place.x ?? 0),
    z: rack.z + (place.z ?? 0),
  };
  return { layout: { ...layout, racks: [...layout.racks, partner] }, id: partner.id };
}

/**
 * Generează rânduri de rafturi, cum se proiectează un depozit: de la colțul (x, z), `rows` rânduri
 * de-a lungul lui x (direction "x") sau al lui z ("z"), perechi spate în spate (backToBack) sau
 * fiecare cu culoarul lui, cu culoarul `aisle` în fața fiecăruia și, dacă se cere, zonele de culoar
 * marcate pe podea. Codurile rândurilor: primele libere de la `firstRow`; `type`: felul rafturilor
 * (rack-types.js), cu măsurile date.
 * @returns {{ layout: object, ids: string[] }} documentul nou și rafturile făcute
 */
export function generateRows(layout, {
  x, z, rows, bays, bayWidth, depth, levels, firstLevel = 150, pitch = 1500, height,
  aisle = aisleOf(layout), direction = "x", backToBack = true, firstRow = "A", column01 = "end",
  storageClass = null, markAisles = true, type = "pallet",
}) {
  const codes = freeRows(layout, rows, firstRow);
  const along = direction === "x";
  const racks = [];
  const used = [...layout.racks];
  let cursor = along ? z : x;
  for (let i = 0; i < codes.length; i++) {
    // fața spre început (nord / vest) la primul din pereche, spre capăt la al doilea
    const facingStart = !backToBack || i % 2 === 0;
    const rotation = along ? (facingStart ? 0 : 180) : (facingStart ? 90 : 270);
    const rack = {
      id: newId("rack", used),
      row: codes[i],
      type,
      x: along ? x : cursor,
      z: along ? cursor : z,
      rotation,
      numbering: numberingFor(rotation, column01),
      depth,
      height: height ?? heightFor(type, levelsOf(levels, firstLevel, pitch), pitch),
      bays: baysOf(bays, bayWidth),
      levels: levelsOf(levels, firstLevel, pitch),
      storageClass,
      skip: [],
    };
    used.push(rack);
    racks.push(rack);
    cursor += depth + (backToBack && facingStart && i + 1 < codes.length ? FLUE : aisle);
  }

  const zones = [];
  if (markAisles) {
    const seen = new Set(layout.zones.map((zone) => `${zone.x}:${zone.z}:${zone.length}:${zone.width}`));
    const zonesSoFar = [...layout.zones];
    for (const rack of racks) {
      const f = rackFootprint(rack);
      const front = {
        0: { x: f.x, z: f.z - aisle, length: f.length, width: aisle },
        180: { x: f.x, z: f.z + f.width, length: f.length, width: aisle },
        90: { x: f.x - aisle, z: f.z, length: aisle, width: f.width },
        270: { x: f.x + f.length, z: f.z, length: aisle, width: f.width },
      }[rack.rotation];
      const key = `${front.x}:${front.z}:${front.length}:${front.width}`;
      if (seen.has(key)) continue;
      seen.add(key);
      const zone = { id: newId("aisle", zonesSoFar), kind: "aisle", ...front };
      zonesSoFar.push(zone);
      zones.push(zone);
    }
  }

  return {
    layout: { ...layout, racks: [...layout.racks, ...racks], zones: [...layout.zones, ...zones] },
    ids: racks.map((rack) => rack.id),
  };
}

/** O zonă nouă, la (x, z), de felul dat. */
export function addZone(layout, x, z, kind = "staging") {
  const zone = { id: newId("zone", layout.zones), kind, name: "", x: Math.round(x / GRID) * GRID, z: Math.round(z / GRID) * GRID, length: 6000, width: 4000 };
  return { layout: { ...layout, zones: [...layout.zones, zone] }, id: zone.id };
}

/** O rampă nouă, pe peretele de est, cu primul număr liber (de preferat dintre cele de la Sosiri). */
export function addDock(layout, numbers = []) {
  const taken = new Set(layout.docks.map((d) => d.number));
  const number = numbers.find((n) => !taken.has(n)) ?? Math.max(0, ...taken) + 1;
  const onWall = layout.docks.filter((d) => d.wall === "E").map((d) => d.offset);
  const offset = onWall.length ? Math.min(layout.building.width - 2000, Math.max(...onWall) + 4500) : Math.round(layout.building.width / 2);
  const dock = { id: newId("dock", layout.docks), number, wall: "E", offset, width: 3500 };
  return { layout: { ...layout, docks: [...layout.docks, dock] }, id: dock.id };
}

/** Un echipament nou (bandă, stație de încărcare, AGV), la (x, z). */
export function addEquipment(layout, x, z, kind = "conveyor") {
  const defaults = {
    conveyor: { name: "Bandă", length: 10000, width: 1180, height: 1200 },
    charger: { name: "Stație de încărcare" },
    agv: { name: "AGV" },
  }[kind] ?? {};
  const item = { id: newId(kind, layout.equipment), kind, x: Math.round(x / GRID) * GRID, z: Math.round(z / GRID) * GRID, rotation: 0, ...defaults };
  return { layout: { ...layout, equipment: [...layout.equipment, item] }, id: item.id };
}

/** O clasă de marfă nouă, cu o culoare din paletă care nu e folosită încă. */
export function addClass(layout) {
  const palette = ["#2563eb", "#0d9488", "#ea580c", "#92400e", "#7c3aed", "#db2777", "#0284c7", "#65a30d", "#ca8a04", "#475569"];
  const used = new Set(layout.storageClasses.map((c) => c.color));
  const storageClass = {
    id: newId("class", layout.storageClasses),
    name: `Clasa ${layout.storageClasses.length + 1}`,
    color: palette.find((color) => !used.has(color)) ?? palette[layout.storageClasses.length % palette.length],
    mode: "preferred",
    prefixes: [],
    products: [],
  };
  return { layout: { ...layout, storageClasses: [...layout.storageClasses, storageClass] }, id: storageClass.id };
}

/** Scoate o clasă de marfă și o ia de pe rândurile și nivelurile care o aveau. */
export function removeClass(layout, id) {
  return {
    ...layout,
    storageClasses: layout.storageClasses.filter((c) => c.id !== id),
    racks: layout.racks.map((rack) => ({
      ...rack,
      storageClass: rack.storageClass === id ? null : rack.storageClass,
      levels: rack.levels.map((level) => (level.storageClass === id ? { elevation: level.elevation } : level)),
    })),
  };
}

/** Dreptunghiul unui element pe plan (mm), pentru fixare și selecție. */
export function boundsOf(layout, kind, item) {
  if (kind === "rack") return rackFootprint(item);
  if (kind === "zone") return { x: item.x, z: item.z, length: item.length, width: item.width };
  if (kind === "dock") {
    const half = item.width / 2;
    const { length: L, width: W } = layout.building;
    return item.wall === "N" ? { x: item.offset - half, z: -600, length: item.width, width: 600 }
      : item.wall === "S" ? { x: item.offset - half, z: W, length: item.width, width: 600 }
      : item.wall === "W" ? { x: -600, z: item.offset - half, length: 600, width: item.width }
      : { x: L, z: item.offset - half, length: 600, width: item.width };
  }
  if (item.kind !== "conveyor") return { x: item.x - 600, z: item.z - 600, length: 1200, width: 1200 };
  // banda pleacă din (x, z) spre +x-ul ei, rotit ca rotation.y din three.js
  const size = item.length ?? 10000;
  const across = item.width ?? 1180;
  const angle = ((item.rotation ?? 0) * Math.PI) / 180;
  const dx = Math.round(Math.cos(angle)) * size;
  const dz = -Math.round(Math.sin(angle)) * size;
  const x0 = Math.min(item.x, item.x + dx);
  const z0 = Math.min(item.z, item.z + dz);
  return dx !== 0
    ? { x: x0, z: item.z - across / 2, length: Math.abs(dx), width: across }
    : { x: item.x - across / 2, z: z0, length: across, width: Math.abs(dz) };
}

export { rackLength };
