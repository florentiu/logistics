// Configurația depozitului: documentul din care se desenează scena și din care ies locațiile.
// Funcțiile de aici sunt pure (fără three.js, fără DOM): le folosesc scena, editorul și testele.
// Aceeași formă are în server WarehouseLayout (Logistics.Domain.Warehouse.Layout), cu regulile
// în LayoutValidator; ce iese de aici trebuie să fie ce iese de acolo (codurile locațiilor).
//
// Măsurile din document sunt în milimetri, întregi. Scena e în metri (MM).
// Hala are colțul de nord-vest în originea scenei: x = lungimea (spre est), z = lățimea (spre sud),
// y = înălțimea. Pe planul văzut de sus, nordul e sus.
//
// Un raft (rack) e un rând de locații: rândul „A” are coloanele 01, 02 … și nivelurile 1, 2 …,
// deci locațiile A-01-1, A-01-2 … (codul e același cu Location.Rack din Logistics.Domain).
// Raftul e desenat în sistemul lui: coloanele de-a lungul lui x, adâncimea pe z, fața (spre
// culoar, de unde se ia marfa) spre -z. Pe hală îl așază colțul (x, z) al conturului lui și
// rotația (0, 90, 180, 270 de grade, în jurul verticalei, ca rotation.y din three.js).

/**
 * @typedef {object} Building
 * @property {number} length lungimea halei, pe x (mm)
 * @property {number} width lățimea halei, pe z (mm)
 * @property {number} height înălțimea liberă, până sub ferme (mm)
 * @property {number} [columnSpacing] distanța dintre stâlpii de pe lungime (mm)
 * @property {number} [purlinSpacing] distanța dintre panele, pe lățime (mm)
 *
 * @typedef {{ width: number }} Bay o coloană a raftului: lățimea dintre axele stâlpilor (mm)
 * @typedef {{ elevation: number, storageClass?: string, maxLoad?: number }} Level un nivel: înălțimea grinzii de la podea (mm) și, dacă sunt altele decât ale rândului, clasa lui și sarcina pe locație (kg)
 *
 * @typedef {object} Rack
 * @property {string} id
 * @property {string} row codul rândului (1–4 litere sau cifre): prima parte a codului locației
 * @property {"pallet"|"shelf"|"floor"|"cantilever"} [type] felul raftului (rack-types.js): paletizare, polițe, stivuire la sol, consolă
 * @property {number} x colțul conturului, pe x (mm)
 * @property {number} z colțul conturului, pe z (mm)
 * @property {0|90|180|270} rotation
 * @property {number} depth adâncimea (mm)
 * @property {number} height înălțimea stâlpilor (mm)
 * @property {Bay[]} bays coloanele, în ordinea din sistemul raftului
 * @property {Level[]} levels nivelurile, de jos în sus
 * @property {"forward"|"reverse"} [numbering] coloana 01 la începutul (forward) sau la capătul raftului
 * @property {string | null} [storageClass] clasa de marfă a rândului (id din storageClasses)
 * @property {number | null} [maxLoad] sarcina pe o locație (kg); fără ea, greutatea nu se verifică
 * @property {{ column: number, level: number }[]} [skip] celulele fără locație (deasupra unei uși, lângă un stâlp)
 *
 * @typedef {object} Zone o zonă marcată pe podea
 * @property {string} id
 * @property {"receiving"|"dispatch"|"staging"|"charging"|"quarantine"|"aisle"|"highway"|"storage"|"custom"} kind
 * @property {string} [name] scris pe podea
 * @property {number} x
 * @property {number} z
 * @property {number} length pe x (mm)
 * @property {number} width pe z (mm)
 * @property {{ x: number, z: number }} [label] unde stă numele (implicit: în mijlocul zonei)
 *
 * @typedef {object} Dock o rampă de încărcare, într-un perete
 * @property {string} id
 * @property {number} number numărul rampei (ca în Sosiri: rampa 1, 2 …)
 * @property {"N"|"S"|"E"|"W"} wall peretele
 * @property {number} offset unde e mijlocul ușii, de la capătul peretelui (mm, de la vest sau de la nord)
 * @property {number} width lățimea ușii (mm)
 * @property {string} [name] scris deasupra ușii (implicit „RAMPA 01”)
 * @property {string} [floorLabel] scris pe podea, afară
 *
 * @typedef {object} Equipment un echipament așezat pe hală (bandă, stație de încărcare, AGV)
 * @property {string} id
 * @property {string} kind cheia din registrul echipamentelor (equipment.js)
 * @property {number} x poziția lui (mm)
 * @property {number} z
 * @property {number} [rotation] grade
 *
 * @typedef {object} StorageClass o clasă de marfă (electronice, frig …)
 * @property {string} id
 * @property {string} name
 * @property {string} color „#2563eb”
 * @property {"preferred"|"exclusive"} [mode] rândurile clasei o preferă sau o primesc doar pe ea
 * @property {string[]} [prefixes] produsele clasei, după începutul codului
 * @property {string[]} [products] produsele clasei, după cod
 *
 * @typedef {object} WarehouseLayout
 * @property {number} version versiunea documentului (schema)
 * @property {Building} building
 * @property {number} [minAisle] culoarul liber cerut în fața rafturilor (mm, implicit 2500)
 * @property {Rack[]} racks
 * @property {Zone[]} [zones]
 * @property {Dock[]} [docks]
 * @property {Equipment[]} [equipment]
 * @property {StorageClass[]} [storageClasses]
 */

export const MM = 0.001;

export const SCHEMA_VERSION = 1;

/** Codul unei locații de raft, ca Location.Rack: rândul, coloana pe două cifre, nivelul. */
export const locationCode = (row, column, level) => `${row}-${String(column).padStart(2, "0")}-${level}`;

export const rackLength = (rack) => rack.bays.reduce((sum, bay) => sum + bay.width, 0);

const turned = (rotation) => (((rotation % 360) + 360) % 360) % 180 !== 0;

/** Conturul raftului pe hală (mm): colțul, lungimea pe x, lățimea pe z. */
export function rackFootprint(rack) {
  const length = rackLength(rack);
  const across = turned(rack.rotation);
  return { x: rack.x, z: rack.z, length: across ? rack.depth : length, width: across ? length : rack.depth };
}

/** Unde e raftul în scenă: mijlocul conturului (m) și unghiul (radiani). */
export function rackFrame(rack) {
  const f = rackFootprint(rack);
  return {
    x: (f.x + f.length / 2) * MM,
    z: (f.z + f.width / 2) * MM,
    angle: (rack.rotation * Math.PI) / 180,
  };
}

/** Un punct din sistemul raftului (m, raportat la mijlocul lui), pe hală (m). */
export function rackToWorld(frame, x, z) {
  const cos = Math.cos(frame.angle);
  const sin = Math.sin(frame.angle);
  return { x: frame.x + x * cos + z * sin, z: frame.z - x * sin + z * cos };
}

/** Coloanele raftului, în ordinea numerotării: mijlocul (m, în sistemul raftului) și lățimea (m). */
export function rackColumns(rack) {
  let start = -rackLength(rack) / 2;
  const columns = rack.bays.map((bay) => {
    const column = { center: (start + bay.width / 2) * MM, width: bay.width * MM };
    start += bay.width;
    return column;
  });
  return rack.numbering === "reverse" ? columns.reverse() : columns;
}

/**
 * Locațiile unui raft: codul, coloana și nivelul, punctul de pe grindă (mijlocul locației, la
 * înălțimea grinzii; m), unghiul raftului și spațiul locației (lățimea coloanei, adâncimea,
 * înălțimea liberă până la nivelul de deasupra).
 */
export function rackSlots(rack) {
  const frame = rackFrame(rack);
  const skip = new Set((rack.skip ?? []).map((cell) => `${cell.column}:${cell.level}`));
  const slots = [];
  rackColumns(rack).forEach((column, c) => {
    rack.levels.forEach((level, l) => {
      if (skip.has(`${c + 1}:${l + 1}`)) return;
      const above = rack.levels[l + 1]?.elevation;
      const below = rack.levels[l - 1]?.elevation;
      // ultimul nivel: cât cel de dedesubt, dacă stâlpul îl lasă
      const clearance = above !== undefined
        ? above - level.elevation
        : Math.min(rack.height - level.elevation, below !== undefined ? level.elevation - below : Infinity);
      const point = rackToWorld(frame, column.center, 0);
      slots.push({
        code: locationCode(rack.row, c + 1, l + 1),
        rack: rack.id,
        row: rack.row,
        type: rack.type ?? "pallet",
        storageClass: level.storageClass ?? rack.storageClass ?? null,
        column: c + 1,
        level: l + 1,
        x: point.x,
        y: level.elevation * MM,
        z: point.z,
        angle: frame.angle,
        width: column.width,
        depth: rack.depth * MM,
        clearance: Math.max(0.2, clearance * MM),
      });
    });
  });
  return slots;
}

/** Toate locațiile de raft ale depozitului, în ordinea rafturilor, și indexul lor după cod. */
export function layoutSlots(layout) {
  const slots = layout.racks.flatMap(rackSlots);
  return { slots, byCode: new Map(slots.map((slot) => [slot.code, slot])) };
}

/**
 * Unitatea de încărcătură dintr-o locație (m): cât lasă coloana, adâncimea și înălțimea liberă,
 * cu spațiul de manevră. Pentru o coloană de 1,8 m, adâncime de 1 m și 1,2 m între niveluri,
 * o cutie de 0,96 × 0,82 × 0,78.
 */
export function loadUnit(slot) {
  const clamp = (value, min, max) => Math.min(max, Math.max(min, value));
  return {
    w: clamp(slot.width - 0.84, 0.3, 1.3),
    h: clamp(slot.clearance - 0.38, 0.2, 1.8),
    d: clamp(slot.depth - 0.22, 0.3, 1.3),
  };
}

/**
 * Ce se vede într-o locație ocupată, după felul raftului: cutiile, în sistemul locației (m;
 * x de-a lungul raftului, z spre spate, de la mijlocul locației). Paletizare: o unitate de
 * încărcătură (loadUnit); polițe: colete unul lângă altul; stivuire la sol: paleții de pe
 * adâncimea locului, unul în spatele altuia; consolă: un pachet lung, pe brațe.
 * @returns {{ x: number, z: number, w: number, h: number, d: number }[]}
 */
export function loadPieces(slot) {
  const clamp = (value, min, max) => Math.min(max, Math.max(min, value));
  switch (slot.type) {
    case "shelf": {
      const room = Math.max(0.12, slot.width - 0.06);
      const n = clamp(Math.floor(room / 0.45), 1, 6);
      const step = room / n;
      const box = { w: step - 0.03, h: clamp(slot.clearance - 0.08, 0.08, 0.6), d: clamp(slot.depth - 0.08, 0.15, 1.2) };
      return Array.from({ length: n }, (_, i) => ({ x: -room / 2 + (i + 0.5) * step, z: 0, ...box }));
    }
    case "floor": {
      const n = clamp(Math.floor((slot.depth + 0.05) / 1.2), 1, 8); // paleți de 1,2 m, unul în spatele altuia
      const step = slot.depth / n;
      const box = { w: clamp(slot.width - 0.15, 0.3, 1.25), h: clamp(slot.clearance - 0.15, 0.2, 1.8), d: clamp(step - 0.15, 0.3, 1.25) };
      return Array.from({ length: n }, (_, i) => ({ x: 0, z: -slot.depth / 2 + (i + 0.5) * step, ...box }));
    }
    case "cantilever":
      // pe brațe, în fața stâlpilor (care stau în spate, pe ultimii 16 cm)
      return [{ x: 0, z: -0.08, w: Math.max(0.2, slot.width - 0.04), h: clamp(slot.clearance - 0.12, 0.08, 0.4), d: Math.max(0.2, slot.depth - 0.24) }];
    default:
      return [{ x: 0, z: 0, ...loadUnit(slot) }];
  }
}

/** Cutia care cuprinde ce e într-o locație (loadPieces): mijlocul (x, z), lățimea, înălțimea, adâncimea (m). */
export function piecesBounds(slot) {
  const pieces = loadPieces(slot);
  const minX = Math.min(...pieces.map((p) => p.x - p.w / 2));
  const maxX = Math.max(...pieces.map((p) => p.x + p.w / 2));
  const minZ = Math.min(...pieces.map((p) => p.z - p.d / 2));
  const maxZ = Math.max(...pieces.map((p) => p.z + p.d / 2));
  return { x: (minX + maxX) / 2, z: (minZ + maxZ) / 2, w: maxX - minX, h: Math.max(...pieces.map((p) => p.h)), d: maxZ - minZ };
}

/** Unde stă o rampă (m): mijlocul ușii pe perete, direcția spre afară și unghiul (afară = +x în sistemul rampei). */
export function dockFrame(dock, building) {
  const L = building.length * MM;
  const W = building.width * MM;
  const at = dock.offset * MM;
  switch (dock.wall) {
    case "N": return { x: at, z: 0, angle: Math.PI / 2 };
    case "S": return { x: at, z: W, angle: -Math.PI / 2 };
    case "W": return { x: 0, z: at, angle: Math.PI };
    default: return { x: L, z: at, angle: 0 };
  }
}

/** Dreptunghiul care cuprinde hala și ce iese din ea (rampele, cu loc de camion), în metri. */
export function layoutBounds(layout) {
  const L = layout.building.length * MM;
  const W = layout.building.width * MM;
  const box = { minX: 0, minZ: 0, maxX: L, maxZ: W };
  for (const dock of layout.docks ?? []) {
    const frame = dockFrame(dock, layout.building);
    const out = rackToWorld(frame, 10.5, 0); // camionul are ~10 m cu tot cu cabina
    box.minX = Math.min(box.minX, out.x);
    box.maxX = Math.max(box.maxX, out.x);
    box.minZ = Math.min(box.minZ, out.z);
    box.maxZ = Math.max(box.maxZ, out.z);
  }
  return box;
}

/** Dreptunghiul care cuprinde rafturile (m); null fără rafturi. */
export function racksBounds(layout) {
  if (layout.racks.length === 0) return null;
  const box = { minX: Infinity, minZ: Infinity, maxX: -Infinity, maxZ: -Infinity };
  for (const rack of layout.racks) {
    const f = rackFootprint(rack);
    box.minX = Math.min(box.minX, f.x * MM);
    box.minZ = Math.min(box.minZ, f.z * MM);
    box.maxX = Math.max(box.maxX, (f.x + f.length) * MM);
    box.maxZ = Math.max(box.maxZ, (f.z + f.width) * MM);
  }
  return box;
}

/** Un document întreg: ce lipsește primește valoarea implicită. */
export function normalizeLayout(layout) {
  return {
    version: layout.version ?? SCHEMA_VERSION,
    building: { columnSpacing: 7700, purlinSpacing: 9100, ...layout.building },
    minAisle: layout.minAisle ?? 2500,
    racks: (layout.racks ?? []).map((rack) => ({ type: "pallet", numbering: "forward", storageClass: null, skip: [], ...rack })),
    zones: layout.zones ?? [],
    docks: layout.docks ?? [],
    equipment: layout.equipment ?? [],
    storageClasses: layout.storageClasses ?? [],
  };
}
