import type { RackLevel } from '../api/generated.ts'
import {
  boundsOf,
  rackFootprint,
  type Area,
  type Layout,
  type LayoutClass,
  type LayoutDock,
  type LayoutEquipment,
  type LayoutRack,
  type LayoutZone,
} from './layout.ts'
import { RACK_TYPES, heightFor } from './rack-types.ts'

// Schimbările configurației depozitului, ca funcții pure: primesc documentul (întreg, normalizeLayout) și întorc
// altul nou (cel vechi rămâne neatins, pentru anulare). Măsurile în mm, întregi. Le folosește editorul
// (layout-page.tsx); le verifică testele (tests/js).

export const FLUE = 100 // între două rafturi spate în spate (mm)
export const GRID = 100 // pasul de fixare pe plan (mm)

/** Un element al planului, cu felul lui (selecția, copierea, lipirea). */
export type Picked =
  | { kind: 'rack'; item: LayoutRack }
  | { kind: 'zone'; item: LayoutZone }
  | { kind: 'dock'; item: LayoutDock }
  | { kind: 'equipment'; item: LayoutEquipment }

export type PickedKind = Picked['kind']

/** Documentul nou și elementul făcut (null: nu s-a făcut nimic). */
export type Added = { layout: Layout; id: string | null }

const snap = (mm: number) => Math.round(mm / GRID) * GRID

/** Un id nou, cu prefixul dat, care nu e în listă. */
export function newId(prefix: string, items: { id: string }[] = []) {
  return availableId(prefix, new Set(items.map((item) => item.id)), items.length + 1)
}

function availableId(prefix: string, taken: Set<string>, start: number) {
  for (let n = start; ; n++) {
    const id = `${prefix}-${n}`
    if (!taken.has(id)) return id
  }
}

/** Codurile de rând în ordine: A … Z, AA … AZ, BA …; primul de la `from` (inclusiv). */
export function* rowCodes(from = 'A') {
  const toNumber = (code: string) => [...code].reduce((n, c) => n * 26 + (c.charCodeAt(0) - 64), 0)
  const toCode = (n: number) => {
    let code = ''
    for (; n > 0; n = Math.floor((n - 1) / 26)) code = String.fromCharCode(65 + ((n - 1) % 26)) + code
    return code
  }
  const start = /^[A-Z]{1,4}$/.test(from) ? toNumber(from) : 1
  for (let n = start; n <= toNumber('ZZZZ'); n++) yield toCode(n)
}

/** Primele `count` coduri de rând nefolosite, de la `from`. */
export function freeRows(layout: Pick<Layout, 'racks'>, count = 1, from = 'A') {
  const used = new Set(layout.racks.map((rack) => rack.row))
  const rows: string[] = []
  for (const code of rowCodes(from)) {
    if (rows.length === count) break
    if (!used.has(code)) rows.push(code)
  }
  return rows
}

/** Un nivel nou (altă înălțime) cu ce avea al lui de dinainte: clasa și sarcina, dacă erau. */
export function keepLevel(level: RackLevel, before: RackLevel | undefined): RackLevel {
  const kept = { ...level }
  if (before?.storageClass) kept.storageClass = before.storageClass
  if (before?.maxLoad != null) kept.maxLoad = before.maxLoad
  return kept
}

/** Nivelurile: primul la `first`, apoi din `pitch` în `pitch` (mm). */
export const levelsOf = (count: number, first = 150, pitch = 1500): RackLevel[] =>
  Array.from({ length: count }, (_, i) => ({ elevation: first + i * pitch }))

export const baysOf = (count: number, width = 1800) => Array.from({ length: count }, () => ({ width }))

/**
 * Coloana 01 la capătul de vest sau de nord („start”) ori la cel de est sau de sud („end”), pentru
 * rotația dată: ce numerotare îi trebuie raftului.
 */
export function numberingFor(rotation: number, column01: 'start' | 'end' = 'start') {
  const forwardAtStart = rotation === 0 || rotation === 270
  return (column01 === 'start') === forwardAtStart ? 'forward' : 'reverse'
}

const replace = <T extends { id: string }>(list: T[], id: string, change: (item: T) => Partial<T>) =>
  list.map((item) => (item.id === id ? { ...item, ...change(item) } : item))

export const updateRack = (layout: Layout, id: string, change: (rack: LayoutRack) => Partial<LayoutRack>): Layout => ({
  ...layout,
  racks: replace(layout.racks, id, change),
})
export const updateZone = (layout: Layout, id: string, change: (zone: LayoutZone) => Partial<LayoutZone>): Layout => ({
  ...layout,
  zones: replace(layout.zones, id, change),
})
export const updateDock = (layout: Layout, id: string, change: (dock: LayoutDock) => Partial<LayoutDock>): Layout => ({
  ...layout,
  docks: replace(layout.docks, id, change),
})
export const updateEquipment = (layout: Layout, id: string, change: (item: LayoutEquipment) => Partial<LayoutEquipment>): Layout => ({
  ...layout,
  equipment: replace(layout.equipment, id, change),
})

const alongX = (dock: Pick<LayoutDock, 'wall'>) => dock.wall === 'N' || dock.wall === 'S'

/** Un element așezat pe hală, mutat cu (dx, dz) mm. */
const placed = <T extends { x: number; z: number }>(item: T, dx: number, dz: number): T => ({ ...item, x: item.x + dx, z: item.z + dz })

/** O rampă mutată: alunecă pe peretele ei. */
const slid = (dock: LayoutDock, dx: number, dz: number): LayoutDock => ({ ...dock, offset: dock.offset + (alongX(dock) ? dx : dz) })

/** Un element mutat cu (dx, dz) mm; o rampă alunecă pe peretele ei. */
function shifted(picked: Picked, dx: number, dz: number): Picked {
  switch (picked.kind) {
    case 'dock':
      return { kind: 'dock', item: slid(picked.item, dx, dz) }
    case 'rack':
      return { kind: 'rack', item: placed(picked.item, dx, dz) }
    case 'zone':
      return { kind: 'zone', item: placed(picked.item, dx, dz) }
    case 'equipment':
      return { kind: 'equipment', item: placed(picked.item, dx, dz) }
  }
}

/** Scoate elementele cu id-urile date (din orice listă). */
export function remove(layout: Layout, ids: Iterable<string>): Layout {
  const gone = new Set(ids)
  const keep = <T extends { id: string }>(list: T[]) => list.filter((item) => !gone.has(item.id))
  return { ...layout, racks: keep(layout.racks), zones: keep(layout.zones), docks: keep(layout.docks), equipment: keep(layout.equipment) }
}

/** Mută elementele date cu (dx, dz) mm; rampele alunecă pe peretele lor. */
export function move(layout: Layout, ids: Iterable<string>, dx: number, dz: number): Layout {
  const moving = new Set(ids)
  const shift = <T extends { id: string; x: number; z: number }>(item: T) => (moving.has(item.id) ? placed(item, dx, dz) : item)
  return {
    ...layout,
    racks: layout.racks.map(shift),
    zones: layout.zones.map(shift),
    equipment: layout.equipment.map(shift),
    docks: layout.docks.map((dock) => (moving.has(dock.id) ? slid(dock, dx, dz) : dock)),
  }
}

/** Unde e un element, cu felul lui (ca să nu se lipească două în același loc). */
const positionKey = (picked: Picked) =>
  picked.kind === 'dock' ? `dock:${picked.item.wall}:${picked.item.offset}` : `${picked.kind}:${picked.item.x}:${picked.item.z}`

/** Dreptunghiul unui element pe plan (mm). */
function boxOf(layout: Layout, picked: Picked) {
  switch (picked.kind) {
    case 'rack':
      return boundsOf(layout, 'rack', picked.item)
    case 'zone':
      return boundsOf(layout, 'zone', picked.item)
    case 'dock':
      return boundsOf(layout, 'dock', picked.item)
    case 'equipment':
      return boundsOf(layout, 'equipment', picked.item)
  }
}

/** Elementele documentului, pe feluri. */
const listsOf = (layout: Layout) => ({ rack: [...layout.racks], zone: [...layout.zones], dock: [...layout.docks], equipment: [...layout.equipment] })
type Lists = ReturnType<typeof listsOf>

/** Lipește elementele copiate la cursor (`at`, mm) sau lângă sursă, cu identificatori, rânduri și numere libere în document. */
export function pasteItems(layout: Layout, items: Picked[], at: { x: number; z: number } | null = null): { layout: Layout; ids: string[] } {
  if (!items.length) return { layout, ids: [] }
  const lists = listsOf(layout)
  const { dx, dz } = pasteOffset(layout, lists, items, at)
  const usedIds = new Set(Object.values(lists).flatMap((list) => list.map((item) => item.id)))
  const rows = freeRows(layout, items.filter(({ kind }) => kind === 'rack').length)
  const classes = new Set(layout.storageClasses.map(({ id }) => id))
  const dockNumbers = new Set(layout.docks.map(({ number }) => number))
  let rowIndex = 0
  let dockNumber = 1

  const ids = items.map((source) => {
    const copy = shifted(structuredClone(source), dx, dz)
    const id = availableId(copy.kind, usedIds, lists[copy.kind].length + 1)
    usedIds.add(id)
    copy.item.id = id
    if (copy.kind === 'rack') {
      const rack = copy.item
      rack.row = rows[rowIndex++]
      // o clasă scoasă între timp nu mai e a raftului
      if (rack.storageClass != null && !classes.has(rack.storageClass)) rack.storageClass = null
      for (const level of rack.levels) if (level.storageClass != null && !classes.has(level.storageClass)) level.storageClass = null
      lists.rack.push(rack)
    } else if (copy.kind === 'dock') {
      while (dockNumbers.has(dockNumber)) dockNumber++
      copy.item.number = dockNumber++
      lists.dock.push(copy.item)
    } else if (copy.kind === 'zone') {
      lists.zone.push(copy.item)
    } else {
      lists.equipment.push(copy.item)
    }
    return id
  })

  return { layout: { ...layout, racks: lists.rack, zones: lists.zone, docks: lists.dock, equipment: lists.equipment }, ids }
}

/** Cu cât se mută copiile: la cursor, dacă nu e peste sursă; o lipire repetată în același loc lasă loc celei de dinainte. */
function pasteOffset(layout: Layout, lists: Lists, items: Picked[], at: { x: number; z: number } | null) {
  const boxes = items.map((picked) => boxOf(layout, picked))
  const left = Math.min(...boxes.map((b) => b.x))
  const top = Math.min(...boxes.map((b) => b.z))
  const right = Math.max(...boxes.map((b) => b.x + b.length))
  const bottom = Math.max(...boxes.map((b) => b.z + b.width))
  const overSource = at && boxes.some((b) => at.x >= b.x && at.x <= b.x + b.length && at.z >= b.z && at.z <= b.z + b.width)
  const target = overSource ? null : at
  let dx = target ? snap(target.x - (left + right) / 2) : 0
  let dz = target ? snap(target.z - (top + bottom) / 2) : 0

  const hasRack = items.some(({ kind }) => kind === 'rack')
  const docks = items.flatMap((picked) => (picked.kind === 'dock' ? [picked.item] : []))
  const first = items[0]
  const stepX = docks.length ? docks.some(alongX) : first.kind === 'rack' && first.item.rotation % 180 !== 0
  const stepZ = !stepX || docks.some((dock) => !alongX(dock))
  const gap = hasRack ? layout.minAisle : 500
  const step = (start: number, end: number, limit: number) => {
    const distance = Math.ceil((end - start + gap) / GRID) * GRID
    return limit - end >= distance || limit - end >= start ? distance : -distance
  }
  const stepDx = stepX ? step(left + dx, right + dx, layout.building.length) : 0
  const stepDz = stepZ ? step(top + dz, bottom + dz, layout.building.width) : 0
  const occupied = new Set(
    [
      ...lists.rack.map((item): Picked => ({ kind: 'rack', item })),
      ...lists.zone.map((item): Picked => ({ kind: 'zone', item })),
      ...lists.dock.map((item): Picked => ({ kind: 'dock', item })),
      ...lists.equipment.map((item): Picked => ({ kind: 'equipment', item })),
    ].map(positionKey),
  )
  const taken = () => items.some((picked) => occupied.has(positionKey(shifted(picked, dx, dz))))
  while (taken()) {
    dx += stepDx
    dz += stepDz
  }
  return { dx, dz }
}

/** Rotește un raft cu `by` grade (90, 180, 270) în jurul mijlocului lui; coloana 01 rămâne la același capăt al raftului. */
export function rotateRack(layout: Layout, id: string, by = 90): Layout {
  return updateRack(layout, id, (rack) => {
    const before = rackFootprint(rack)
    const rotation = (((rack.rotation + by) % 360) + 360) % 360
    const after = rackFootprint({ ...rack, rotation })
    const cx = before.x + before.length / 2
    const cz = before.z + before.width / 2
    return { rotation, x: Math.round(cx - after.length / 2), z: Math.round(cz - after.width / 2) }
  })
}

/**
 * Raftul trece la alt fel (rack-types.ts): primește măsurile acelui fel (adâncimea, lățimea coloanelor, nivelurile,
 * înălțimea), cu același număr de coloane și de niveluri; locul, rândul, fața, clasele și celulele sărite rămân.
 * Un fel necunoscut nu schimbă nimic.
 */
export function retypeRack(layout: Layout, id: string, type: string): Layout {
  if (!Object.hasOwn(RACK_TYPES, type)) return layout
  const kind = RACK_TYPES[type as keyof typeof RACK_TYPES]
  return updateRack(layout, id, (rack) => {
    if (rack.type === type) return {}
    const { depth, bay, firstLevel, pitch } = kind.preset
    const count = type === 'floor' ? Math.min(rack.levels.length, 8) : rack.levels.length // cel mult 8 paleți în stivă
    const levels = levelsOf(count, firstLevel, pitch).map((level, i) => keepLevel(level, rack.levels[i]))
    const skip = rack.skip.filter((cell) => cell.level <= count)
    return { type, depth, bays: baysOf(rack.bays.length, bay), levels, skip, height: heightFor(type, levels, pitch) }
  })
}

/** Un raft nou, ca ultimul (sau cu măsurile obișnuite), cu primul rând liber, la (x, z). */
export function addRack(layout: Layout, x: number, z: number): Added {
  const template = layout.racks.at(-1)
  const rack: LayoutRack = {
    id: newId('rack', layout.racks),
    row: freeRows(layout)[0],
    type: template?.type ?? 'pallet',
    x: snap(x),
    z: snap(z),
    rotation: 0,
    numbering: numberingFor(0, 'end'),
    depth: template?.depth ?? 1100,
    height: template?.height ?? 6150,
    bays: template?.bays.map(({ width }) => ({ width })) ?? baysOf(10),
    levels: template?.levels.map(({ elevation }) => ({ elevation })) ?? levelsOf(4),
    storageClass: null,
    maxLoad: null,
    skip: [],
  }
  return { layout: { ...layout, racks: [...layout.racks, rack] }, id: rack.id }
}

/** O copie a raftului, cu primul rând liber, alături (după culoar, pe partea din spate). */
export function duplicateRack(layout: Layout, id: string): Added {
  const rack = layout.racks.find((r) => r.id === id)
  if (!rack) return { layout, id: null }
  const across = rack.depth + layout.minAisle
  const offset =
    rack.rotation === 0
      ? { x: 0, z: across }
      : rack.rotation === 180
        ? { x: 0, z: -across }
        : rack.rotation === 90
          ? { x: across, z: 0 }
          : { x: -across, z: 0 }
  const copy = { ...structuredClone(rack), id: newId('rack', layout.racks), row: freeRows(layout)[0], x: rack.x + offset.x, z: rack.z + offset.z }
  return { layout: { ...layout, racks: [...layout.racks, copy] }, id: copy.id }
}

/**
 * Perechea spate în spate a raftului: aceleași măsuri, întors cu fața în partea cealaltă, lipit de
 * spatele lui (cu FLUE între ele), cu coloana 01 la același capăt.
 */
export function pairRack(layout: Layout, id: string): Added {
  const rack = layout.racks.find((r) => r.id === id)
  if (!rack) return { layout, id: null }
  const gap = rack.depth + FLUE
  const place =
    rack.rotation === 0 ? { x: 0, z: gap } : rack.rotation === 180 ? { x: 0, z: -gap } : rack.rotation === 90 ? { x: gap, z: 0 } : { x: -gap, z: 0 }
  const partner = {
    ...structuredClone(rack),
    id: newId('rack', layout.racks),
    row: freeRows(layout)[0],
    rotation: (rack.rotation + 180) % 360,
    numbering: rack.numbering === 'forward' ? 'reverse' : 'forward',
    x: rack.x + place.x,
    z: rack.z + place.z,
  }
  return { layout: { ...layout, racks: [...layout.racks, partner] }, id: partner.id }
}

/**
 * Rândurile de generat: de la colțul (x, z), `rows` rânduri de-a lungul lui x (direction „x”) sau al lui z („z”),
 * perechi spate în spate (backToBack) sau fiecare cu culoarul lui, cu culoarul `aisle` în fața fiecăruia și, dacă se
 * cere, zonele de culoar marcate pe podea. Codurile rândurilor: primele libere de la `firstRow`; `type`: felul
 * rafturilor (rack-types.ts), cu măsurile date (mm).
 */
export type RowsSpec = {
  x: number
  z: number
  rows: number
  bays: number
  bayWidth: number
  depth: number
  levels: number
  firstLevel?: number
  pitch?: number
  height?: number
  aisle?: number
  direction?: 'x' | 'z'
  backToBack?: boolean
  firstRow?: string
  column01?: 'start' | 'end'
  storageClass?: string | null
  markAisles?: boolean
  type?: string
}

/** Generează rânduri de rafturi, cum se proiectează un depozit (RowsSpec): documentul nou și rafturile făcute. */
export function generateRows(layout: Layout, spec: RowsSpec): { layout: Layout; ids: string[] } {
  const {
    x,
    z,
    rows,
    bays,
    bayWidth,
    depth,
    levels,
    firstLevel = 150,
    pitch = 1500,
    height,
    aisle = layout.minAisle,
    direction = 'x',
    backToBack = true,
    firstRow = 'A',
    column01 = 'end',
    storageClass = null,
    markAisles = true,
    type = 'pallet',
  } = spec
  const codes = freeRows(layout, rows, firstRow)
  const along = direction === 'x'
  const racks: LayoutRack[] = []
  const used: { id: string }[] = [...layout.racks]
  let cursor = along ? z : x
  for (let i = 0; i < codes.length; i++) {
    // fața spre început (nord / vest) la primul din pereche, spre capăt la al doilea
    const facingStart = !backToBack || i % 2 === 0
    const rotation = along ? (facingStart ? 0 : 180) : facingStart ? 90 : 270
    const rack: LayoutRack = {
      id: newId('rack', used),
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
      maxLoad: null,
      skip: [],
    }
    used.push(rack)
    racks.push(rack)
    cursor += depth + (backToBack && facingStart && i + 1 < codes.length ? FLUE : aisle)
  }

  const zones: LayoutZone[] = []
  if (markAisles) {
    const seen = new Set(layout.zones.map((zone) => `${zone.x}:${zone.z}:${zone.length}:${zone.width}`))
    const zonesSoFar: { id: string }[] = [...layout.zones]
    for (const rack of racks) {
      const f = rackFootprint(rack)
      const front: Area =
        rack.rotation === 0
          ? { x: f.x, z: f.z - aisle, length: f.length, width: aisle }
          : rack.rotation === 180
            ? { x: f.x, z: f.z + f.width, length: f.length, width: aisle }
            : rack.rotation === 90
              ? { x: f.x - aisle, z: f.z, length: aisle, width: f.width }
              : { x: f.x + f.length, z: f.z, length: aisle, width: f.width }
      const key = `${front.x}:${front.z}:${front.length}:${front.width}`
      if (seen.has(key)) continue
      seen.add(key)
      const zone: LayoutZone = { id: newId('aisle', zonesSoFar), kind: 'aisle', name: null, label: null, ...front }
      zonesSoFar.push(zone)
      zones.push(zone)
    }
  }

  return {
    layout: { ...layout, racks: [...layout.racks, ...racks], zones: [...layout.zones, ...zones] },
    ids: racks.map((rack) => rack.id),
  }
}

/** O zonă nouă, la (x, z), de felul dat. */
export function addZone(layout: Layout, x: number, z: number, kind = 'staging'): Added {
  const zone: LayoutZone = { id: newId('zone', layout.zones), kind, name: '', x: snap(x), z: snap(z), length: 6000, width: 4000, label: null }
  return { layout: { ...layout, zones: [...layout.zones, zone] }, id: zone.id }
}

/** O rampă nouă, pe peretele de est, cu primul număr liber. */
export function addDock(layout: Layout): Added {
  const taken = new Set(layout.docks.map((d) => d.number))
  let number = 1
  while (taken.has(number)) number++
  const onWall = layout.docks.filter((d) => d.wall === 'E').map((d) => d.offset)
  const offset = onWall.length ? Math.min(layout.building.width - 2000, Math.max(...onWall) + 4500) : Math.round(layout.building.width / 2)
  const dock: LayoutDock = { id: newId('dock', layout.docks), number, wall: 'E', offset, width: 3500, name: null, floorLabel: null }
  return { layout: { ...layout, docks: [...layout.docks, dock] }, id: dock.id }
}

/** Ce are un echipament nou, după felul lui: numele și, la bandă, măsurile (mm). */
const EQUIPMENT_DEFAULTS: Record<string, Partial<LayoutEquipment>> = {
  conveyor: { name: 'Bandă', length: 10000, width: 1180, height: 1200 },
  charger: { name: 'Stație de încărcare' },
  agv: { name: 'AGV' },
}

/** Un echipament nou (bandă, stație de încărcare, AGV), la (x, z). */
export function addEquipment(layout: Layout, x: number, z: number, kind = 'conveyor'): Added {
  const item: LayoutEquipment = {
    id: newId(kind, layout.equipment),
    kind,
    name: null,
    x: snap(x),
    z: snap(z),
    rotation: 0,
    ...EQUIPMENT_DEFAULTS[kind],
  }
  return { layout: { ...layout, equipment: [...layout.equipment, item] }, id: item.id }
}

/** Culorile claselor de marfă noi, în ordine. */
const CLASS_COLORS = ['#2563eb', '#0d9488', '#ea580c', '#92400e', '#7c3aed', '#db2777', '#0284c7', '#65a30d', '#ca8a04', '#475569']

/** O clasă de marfă nouă, cu o culoare din paletă care nu e folosită încă. */
export function addClass(layout: Layout): Added {
  const used = new Set(layout.storageClasses.map((c) => c.color))
  const storageClass: LayoutClass = {
    id: newId('class', layout.storageClasses),
    name: `Clasa ${layout.storageClasses.length + 1}`,
    color: CLASS_COLORS.find((color) => !used.has(color)) ?? CLASS_COLORS[layout.storageClasses.length % CLASS_COLORS.length],
    mode: 'preferred',
    prefixes: [],
    products: [],
  }
  return { layout: { ...layout, storageClasses: [...layout.storageClasses, storageClass] }, id: storageClass.id }
}

/** Scoate o clasă de marfă și o ia de pe rândurile și nivelurile care o aveau. */
export function removeClass(layout: Layout, id: string): Layout {
  return {
    ...layout,
    storageClasses: layout.storageClasses.filter((c) => c.id !== id),
    racks: layout.racks.map((rack) => ({
      ...rack,
      storageClass: rack.storageClass === id ? null : rack.storageClass,
      levels: rack.levels.map((level) => (level.storageClass === id ? { elevation: level.elevation } : level)),
    })),
  }
}
