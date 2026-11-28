import type { Building, Cell, Dock, Equipment, FloorPoint, RackLevel, StorageClass, WarehouseLayout } from '../api/generated.ts'

// Configurația depozitului: documentul din care se desenează scena și din care ies locațiile. Funcțiile de aici sunt
// pure (fără three.js, fără DOM): le folosesc scena, editorul și testele. Aceeași formă are în server
// WarehouseLayout (Logistics.Domain.Warehouse.Layout), cu regulile în LayoutValidator; ce iese de aici trebuie să fie
// ce iese de acolo (codurile locațiilor).
//
// Măsurile din document sunt în milimetri, întregi. Scena e în metri (MM). Hala are colțul de nord-vest în originea
// scenei: x = lungimea (spre est), z = lățimea (spre sud), y = înălțimea. Pe planul văzut de sus, nordul e sus.
//
// Un raft (rack) e un rând de locații: rândul „A” are coloanele 01, 02 … și nivelurile 1, 2 …, deci locațiile A-01-1,
// A-01-2 … (codul e același cu Location.Rack din Logistics.Domain). Raftul e desenat în sistemul lui: coloanele de-a
// lungul lui x, adâncimea pe z, fața (spre culoar, de unde se ia marfa) spre -z. Pe hală îl așază colțul (x, z) al
// conturului lui și rotația (0, 90, 180, 270 de grade, în jurul verticalei, ca rotation.y din three.js).

/** Un raft întreg (normalizeLayout): felul, numerotarea, clasa și celulele sărite au valoarea lor implicită. */
export type LayoutRack = {
  id: string
  /** Codul rândului (1–4 litere sau cifre): prima parte a codului locației. */
  row: string
  /** Felul raftului (rack-types.ts): paletizare, polițe, stivuire la sol, consolă. */
  type: string
  /** Colțul conturului (mm). */
  x: number
  z: number
  /** 0, 90, 180 sau 270 de grade. */
  rotation: number
  depth: number
  /** Înălțimea stâlpilor (mm). */
  height: number
  /** Coloanele, în ordinea din sistemul raftului: lățimea dintre axele stâlpilor (mm). */
  bays: { width: number }[]
  /** Nivelurile, de jos în sus: înălțimea grinzii de la podea (mm) și, dacă sunt altele decât ale rândului, clasa și sarcina. */
  levels: RackLevel[]
  /** Coloana 01 la începutul („forward”) sau la capătul raftului („reverse”). */
  numbering: string
  storageClass: string | null
  maxLoad: number | null
  /** Celulele fără locație (deasupra unei uși, lângă un stâlp). */
  skip: Cell[]
}

/** O zonă marcată pe podea, întreagă: locul și mărimea (mm), numele scris pe podea și unde stă el. */
export type LayoutZone = {
  id: string
  kind: string
  name: string | null
  x: number
  z: number
  length: number
  width: number
  label: FloorPoint | null
}

/** O rampă de încărcare, într-un perete: numărul, peretele (N, S, E, W), unde e mijlocul ușii pe perete și lățimea ei (mm). */
export type LayoutDock = { id: string; number: number; wall: string; offset: number; width: number; name: string | null; floorLabel: string | null }

/**
 * Opțiunile desenului unui echipament, din document (mm). Serverul le păstrează cum au venit (Equipment.Options),
 * fără să le descrie în contract, deci forma lor e aici; le citesc desenul (three/warehouse/equipment/registry.ts) și
 * planul (boundsOf). Banda: lungimea, lățimea și înălțimea suprafeței, portalurile cu senzori și scannerul RFID
 * (unde sunt, de la începutul benzii; false: fără scanner), podul telescopic de la capăt. Camionul: podul rulant.
 */
export type EquipmentOptions = {
  length?: number
  width?: number
  height?: number
  sensors?: number[]
  rfid?: { at?: number; name?: string } | false
  bridge?: boolean
  gantry?: boolean
}

/** Un echipament așezat pe hală, întreg: locul (mm), rotația (grade) și opțiunile desenului, cum au venit. */
export type LayoutEquipment = Equipment & EquipmentOptions & { name: string | null; x: number; z: number; rotation: number }

/** O clasă de marfă întreagă: cum o primesc rândurile ei („preferred” sau „exclusive”), începuturile de cod și codurile. */
export type LayoutClass = Required<StorageClass>

/** Un document întreg (normalizeLayout): ce lipsește a primit valoarea implicită. */
export type Layout = {
  version: number
  building: Required<Building> & { columnSpacing: number; purlinSpacing: number }
  /** Culoarul liber cerut în fața rafturilor (mm). */
  minAisle: number
  racks: LayoutRack[]
  zones: LayoutZone[]
  docks: LayoutDock[]
  equipment: LayoutEquipment[]
  storageClasses: LayoutClass[]
}

/** O locație de raft, în scenă: codul, raftul și felul lui, clasa, coloana și nivelul, punctul de pe grindă (m), unghiul și spațiul ei (m). */
export type Slot = {
  code: string
  rack: string
  row: string
  type: string
  storageClass: string | null
  column: number
  level: number
  x: number
  y: number
  z: number
  angle: number
  width: number
  depth: number
  clearance: number
}

/** Unde e ceva în scenă: mijlocul (m) și unghiul (radiani). */
export type Frame = { x: number; z: number; angle: number }

/** Un dreptunghi pe plan (mm): colțul, lungimea pe x și lățimea pe z. */
export type Area = { x: number; z: number; length: number; width: number }

/** Un dreptunghi în scenă (m). */
export type Bounds = { minX: number; minZ: number; maxX: number; maxZ: number }

export const MM = 0.001

export const SCHEMA_VERSION = 1

/** Culoarul cerut în fața rafturilor, dacă documentul nu spune altul (mm). */
export const DEFAULT_MIN_AISLE = 2500

/** Codul unei locații de raft, ca Location.Rack: rândul, coloana pe două cifre, nivelul. */
export const locationCode = (row: string, column: number, level: number) => `${row}-${String(column).padStart(2, '0')}-${level}`

export const rackLength = (rack: Pick<LayoutRack, 'bays'>) => rack.bays.reduce((sum, bay) => sum + bay.width, 0)

const turned = (rotation: number) => (((rotation % 360) + 360) % 360) % 180 !== 0

/** Conturul raftului pe hală (mm): colțul, lungimea pe x, lățimea pe z. */
export function rackFootprint(rack: LayoutRack): Area {
  const length = rackLength(rack)
  const across = turned(rack.rotation)
  return { x: rack.x, z: rack.z, length: across ? rack.depth : length, width: across ? length : rack.depth }
}

/** Unde e raftul în scenă: mijlocul conturului (m) și unghiul (radiani). */
export function rackFrame(rack: LayoutRack): Frame {
  const f = rackFootprint(rack)
  return {
    x: (f.x + f.length / 2) * MM,
    z: (f.z + f.width / 2) * MM,
    angle: (rack.rotation * Math.PI) / 180,
  }
}

/** Un punct din sistemul raftului (m, raportat la mijlocul lui), pe hală (m). */
export function rackToWorld(frame: Frame, x: number, z: number) {
  const cos = Math.cos(frame.angle)
  const sin = Math.sin(frame.angle)
  return { x: frame.x + x * cos + z * sin, z: frame.z - x * sin + z * cos }
}

/** Coloanele raftului, în ordinea numerotării: mijlocul (m, în sistemul raftului) și lățimea (m). */
export function rackColumns(rack: LayoutRack) {
  let start = -rackLength(rack) / 2
  const columns = rack.bays.map((bay) => {
    const column = { center: (start + bay.width / 2) * MM, width: bay.width * MM }
    start += bay.width
    return column
  })
  return rack.numbering === 'reverse' ? columns.reverse() : columns
}

/**
 * Locațiile unui raft: codul, coloana și nivelul, punctul de pe grindă (mijlocul locației, la înălțimea grinzii; m),
 * unghiul raftului și spațiul locației (lățimea coloanei, adâncimea, înălțimea liberă până la nivelul de deasupra).
 */
export function rackSlots(rack: LayoutRack): Slot[] {
  const frame = rackFrame(rack)
  const skip = new Set(rack.skip.map((cell) => `${cell.column}:${cell.level}`))
  const slots: Slot[] = []
  rackColumns(rack).forEach((column, c) => {
    rack.levels.forEach((level, l) => {
      if (skip.has(`${c + 1}:${l + 1}`)) return
      const above = rack.levels[l + 1]?.elevation
      const below = rack.levels[l - 1]?.elevation
      // ultimul nivel: cât cel de dedesubt, dacă stâlpul îl lasă
      const clearance =
        above !== undefined
          ? above - level.elevation
          : Math.min(rack.height - level.elevation, below !== undefined ? level.elevation - below : Infinity)
      const point = rackToWorld(frame, column.center, 0)
      slots.push({
        code: locationCode(rack.row, c + 1, l + 1),
        rack: rack.id,
        row: rack.row,
        type: rack.type,
        storageClass: level.storageClass ?? rack.storageClass,
        column: c + 1,
        level: l + 1,
        x: point.x,
        y: level.elevation * MM,
        z: point.z,
        angle: frame.angle,
        width: column.width,
        depth: rack.depth * MM,
        clearance: Math.max(0.2, clearance * MM),
      })
    })
  })
  return slots
}

/** Toate locațiile de raft ale depozitului, în ordinea rafturilor, și indexul lor după cod. */
export function layoutSlots(layout: Pick<Layout, 'racks'>) {
  const slots = layout.racks.flatMap(rackSlots)
  return { slots, byCode: new Map(slots.map((slot) => [slot.code, slot])) }
}

/**
 * Paletul EUR (m): 0,8 lățime (spre culoar), 1,2 adâncime, 0,144 înălțime. Pe un raft de paletizare stă câte unul la
 * fiecare 0,9 m din lățimea coloanei, ca la capacitatea locației (LocationSpace.PalletPitch): o coloană de 1,8 m ia
 * doi.
 */
export const PALLET = { w: 0.8, d: 1.2, h: 0.144, pitch: 0.9 }

/** O cutie dintr-o locație (m; în sistemul locației), cu paletul ei dedesubt, dacă are. */
export type Piece = { x: number; y: number; z: number; w: number; h: number; d: number; pallet?: { w: number; d: number } }

/**
 * Ce se vede într-o locație ocupată, după felul raftului: cutiile, în sistemul locației (m; x de-a lungul raftului, z
 * spre spate, de la mijlocul locației; y, baza cutiei). Paletizare: paleții de pe lățimea coloanei, cu marfa pe ei;
 * polițe: colete unul lângă altul; stivuire la sol: paleții de pe adâncimea locului, unul în spatele altuia; consolă:
 * un pachet lung, pe brațe. O cutie de pe palet are paletul ei (pallet: lățimea și adâncimea), sub ea.
 */
export function loadPieces(slot: Pick<Slot, 'type' | 'width' | 'depth' | 'clearance'>): Piece[] {
  const clamp = (value: number, min: number, max: number) => Math.min(max, Math.max(min, value))
  switch (slot.type) {
    case 'shelf': {
      const room = Math.max(0.12, slot.width - 0.06)
      const n = clamp(Math.floor(room / 0.45), 1, 6)
      const step = room / n
      const box = { w: step - 0.03, h: clamp(slot.clearance - 0.08, 0.08, 0.6), d: clamp(slot.depth - 0.08, 0.15, 1.2) }
      return Array.from({ length: n }, (_, i) => ({ x: -room / 2 + (i + 0.5) * step, y: 0, z: 0, ...box }))
    }
    case 'floor': {
      // paleți de 1,2 m, unul în spatele altuia; pe lățimea locului, cât lasă (cel mult 1,2 m)
      const n = clamp(Math.floor((slot.depth + 0.05) / PALLET.d), 1, 8)
      const step = slot.depth / n
      const pallet = { w: clamp(slot.width - 0.1, 0.3, 1.2), d: clamp(step - 0.1, 0.3, PALLET.d) }
      const box = { w: pallet.w - 0.03, h: clamp(slot.clearance - PALLET.h - 0.12, 0.2, 1.8), d: pallet.d - 0.03 }
      return Array.from({ length: n }, (_, i) => ({ x: 0, y: PALLET.h, z: -slot.depth / 2 + (i + 0.5) * step, ...box, pallet }))
    }
    case 'cantilever':
      // pe brațe, în fața stâlpilor (care stau în spate, pe ultimii 16 cm)
      return [
        {
          x: 0,
          y: 0,
          z: -0.08,
          w: Math.max(0.2, slot.width - 0.04),
          h: clamp(slot.clearance - 0.12, 0.08, 0.4),
          d: Math.max(0.2, slot.depth - 0.24),
        },
      ]
    default: {
      // paleții de pe lățimea coloanei, cu latura de 0,8 m spre culoar; ies câte 5 cm în față și în spate peste
      // grinzi; deasupra, loc pentru furcile motostivuitorului
      const n = Math.max(1, Math.floor(slot.width / PALLET.pitch + 1e-9))
      const step = slot.width / n
      const pallet = { w: Math.max(0.3, Math.min(PALLET.w, step - 0.06)), d: clamp(slot.depth + 0.1, 0.3, PALLET.d) }
      const box = { w: pallet.w - 0.02, h: clamp(slot.clearance - PALLET.h - 0.25, 0.2, 1.8), d: pallet.d - 0.04 }
      return Array.from({ length: n }, (_, i) => ({ x: -slot.width / 2 + (i + 0.5) * step, y: PALLET.h, z: 0, ...box, pallet }))
    }
  }
}

/** Cutia care cuprinde ce e într-o locație (loadPieces, cu paleții): mijlocul (x, z), lățimea, înălțimea, adâncimea (m). */
export function piecesBounds(slot: Pick<Slot, 'type' | 'width' | 'depth' | 'clearance'>) {
  const pieces = loadPieces(slot)
  const halfW = (p: Piece) => Math.max(p.w, p.pallet?.w ?? 0) / 2
  const halfD = (p: Piece) => Math.max(p.d, p.pallet?.d ?? 0) / 2
  const minX = Math.min(...pieces.map((p) => p.x - halfW(p)))
  const maxX = Math.max(...pieces.map((p) => p.x + halfW(p)))
  const minZ = Math.min(...pieces.map((p) => p.z - halfD(p)))
  const maxZ = Math.max(...pieces.map((p) => p.z + halfD(p)))
  return { x: (minX + maxX) / 2, z: (minZ + maxZ) / 2, w: maxX - minX, h: Math.max(...pieces.map((p) => p.y + p.h)), d: maxZ - minZ }
}

/** Unde stă o rampă (m): mijlocul ușii pe perete, direcția spre afară și unghiul (afară = +x în sistemul rampei). */
export function dockFrame(dock: Pick<LayoutDock, 'wall' | 'offset'>, building: Pick<Building, 'length' | 'width'>): Frame {
  const L = building.length * MM
  const W = building.width * MM
  const at = dock.offset * MM
  switch (dock.wall) {
    case 'N':
      return { x: at, z: 0, angle: Math.PI / 2 }
    case 'S':
      return { x: at, z: W, angle: -Math.PI / 2 }
    case 'W':
      return { x: 0, z: at, angle: Math.PI }
    default:
      return { x: L, z: at, angle: 0 }
  }
}

/** Dreptunghiul care cuprinde hala și ce iese din ea (rampele, cu loc de camion), în metri. */
export function layoutBounds(layout: Pick<Layout, 'building' | 'docks'>): Bounds {
  const L = layout.building.length * MM
  const W = layout.building.width * MM
  const box = { minX: 0, minZ: 0, maxX: L, maxZ: W }
  for (const dock of layout.docks) {
    const frame = dockFrame(dock, layout.building)
    const out = rackToWorld(frame, 10.5, 0) // camionul are ~10 m cu tot cu cabina
    box.minX = Math.min(box.minX, out.x)
    box.maxX = Math.max(box.maxX, out.x)
    box.minZ = Math.min(box.minZ, out.z)
    box.maxZ = Math.max(box.maxZ, out.z)
  }
  return box
}

/** Dreptunghiul care cuprinde rafturile (m); null fără rafturi. */
export function racksBounds(layout: Pick<Layout, 'racks'>): Bounds | null {
  if (layout.racks.length === 0) return null
  const box = { minX: Infinity, minZ: Infinity, maxX: -Infinity, maxZ: -Infinity }
  for (const rack of layout.racks) {
    const f = rackFootprint(rack)
    box.minX = Math.min(box.minX, f.x * MM)
    box.minZ = Math.min(box.minZ, f.z * MM)
    box.maxX = Math.max(box.maxX, (f.x + f.length) * MM)
    box.maxZ = Math.max(box.maxZ, (f.z + f.width) * MM)
  }
  return box
}

/** Axa stâlpilor, de la peretele halei (mm). */
export const COLUMN_INSET = 200
/** Latura stâlpului (mm). */
export const COLUMN_SIZE = 320

/** Stâlpii halei (ca Building.Columns din server), în mm: pe pereții de nord și de sud. */
export function buildingColumns(building: Layout['building']): Area[] {
  const spacing = Math.max(1000, building.columnSpacing)
  const span = building.length - 2 * COLUMN_INSET
  const count = Math.ceil(span / spacing) + 1
  const half = COLUMN_SIZE / 2
  const columns: Area[] = []
  for (let i = 0; i < count; i++) {
    const x = count === 1 ? Math.trunc(building.length / 2) : COLUMN_INSET + Math.round((span * i) / (count - 1))
    for (const z of [COLUMN_INSET, building.width - COLUMN_INSET]) columns.push({ x: x - half, z: z - half, length: COLUMN_SIZE, width: COLUMN_SIZE })
  }
  return columns
}

/** Dreptunghiul unui element pe plan (mm), pentru fixare și selecție. */
export function boundsOf(layout: Pick<Layout, 'building'>, kind: 'rack', item: LayoutRack): Area
export function boundsOf(layout: Pick<Layout, 'building'>, kind: 'zone', item: LayoutZone): Area
export function boundsOf(layout: Pick<Layout, 'building'>, kind: 'dock', item: LayoutDock): Area
export function boundsOf(layout: Pick<Layout, 'building'>, kind: 'equipment', item: LayoutEquipment): Area
export function boundsOf(layout: Pick<Layout, 'building'>, kind: string, item: LayoutRack | LayoutZone | LayoutDock | LayoutEquipment): Area {
  if (kind === 'rack') return rackFootprint(item as LayoutRack)
  if (kind === 'zone') {
    const zone = item as LayoutZone
    return { x: zone.x, z: zone.z, length: zone.length, width: zone.width }
  }
  if (kind === 'dock') {
    const dock = item as LayoutDock
    const half = dock.width / 2
    const { length: L, width: W } = layout.building
    return dock.wall === 'N'
      ? { x: dock.offset - half, z: -600, length: dock.width, width: 600 }
      : dock.wall === 'S'
        ? { x: dock.offset - half, z: W, length: dock.width, width: 600 }
        : dock.wall === 'W'
          ? { x: -600, z: dock.offset - half, length: 600, width: dock.width }
          : { x: L, z: dock.offset - half, length: 600, width: dock.width }
  }
  const equipment = item as LayoutEquipment
  if (equipment.kind !== 'conveyor') return { x: equipment.x - 600, z: equipment.z - 600, length: 1200, width: 1200 }
  // banda pleacă din (x, z) spre +x-ul ei, rotit ca rotation.y din three.js
  const size = equipment.length ?? 10000
  const across = equipment.width ?? 1180
  const angle = (equipment.rotation * Math.PI) / 180
  const dx = Math.round(Math.cos(angle)) * size
  const dz = -Math.round(Math.sin(angle)) * size
  const x0 = Math.min(equipment.x, equipment.x + dx)
  const z0 = Math.min(equipment.z, equipment.z + dz)
  return dx !== 0
    ? { x: x0, z: equipment.z - across / 2, length: Math.abs(dx), width: across }
    : { x: equipment.x - across / 2, z: z0, length: across, width: Math.abs(dz) }
}

/**
 * Ce nu se poate traversa, în metri: rafturile (și locurile de la sol), stâlpii halei și echipamentele așezate (fără
 * AGV-uri, care se mută).
 */
export function walkObstacles(layout: Layout): Bounds[] {
  const box = (a: Area) => ({ minX: a.x * MM, minZ: a.z * MM, maxX: (a.x + a.length) * MM, maxZ: (a.z + a.width) * MM })
  return [
    ...layout.racks.map((rack) => box(rackFootprint(rack))),
    ...buildingColumns(layout.building).map(box),
    ...layout.equipment.filter((item) => item.kind !== 'agv').map((item) => box(boundsOf(layout, 'equipment', item))),
  ]
}

/** Un document întreg: ce lipsește primește valoarea implicită (ca în WarehouseLayout din server). */
export function normalizeLayout(layout: WarehouseLayout): Layout {
  return {
    version: layout.version ?? SCHEMA_VERSION,
    building: {
      ...layout.building,
      columnSpacing: layout.building.columnSpacing ?? 7700,
      purlinSpacing: layout.building.purlinSpacing ?? 9100,
    },
    minAisle: layout.minAisle ?? DEFAULT_MIN_AISLE,
    racks: (layout.racks ?? []).map((rack) => ({
      id: rack.id,
      row: rack.row,
      type: rack.type ?? 'pallet',
      x: rack.x ?? 0,
      z: rack.z ?? 0,
      rotation: rack.rotation ?? 0,
      depth: rack.depth ?? 0,
      height: rack.height ?? 0,
      bays: rack.bays ?? [],
      levels: rack.levels ?? [],
      numbering: rack.numbering ?? 'forward',
      storageClass: rack.storageClass ?? null,
      maxLoad: rack.maxLoad ?? null,
      skip: rack.skip ?? [],
    })),
    zones: (layout.zones ?? []).map((zone) => ({
      id: zone.id,
      kind: zone.kind,
      name: zone.name ?? null,
      x: zone.x ?? 0,
      z: zone.z ?? 0,
      length: zone.length ?? 0,
      width: zone.width ?? 0,
      label: zone.label ?? null,
    })),
    docks: (layout.docks ?? []).map((dock: Dock) => ({
      id: dock.id,
      number: dock.number ?? 0,
      wall: dock.wall,
      offset: dock.offset ?? 0,
      width: dock.width ?? 0,
      name: dock.name ?? null,
      floorLabel: dock.floorLabel ?? null,
    })),
    // opțiunile desenului (lungimea benzii, scannerul) rămân pe echipament, cum au venit
    equipment: (layout.equipment ?? []).map((item) => ({
      ...item,
      name: item.name ?? null,
      x: item.x ?? 0,
      z: item.z ?? 0,
      rotation: item.rotation ?? 0,
    })),
    storageClasses: (layout.storageClasses ?? []).map((storageClass) => ({
      ...storageClass,
      mode: storageClass.mode ?? 'preferred',
      prefixes: storageClass.prefixes ?? [],
      products: storageClass.products ?? [],
    })),
  }
}
