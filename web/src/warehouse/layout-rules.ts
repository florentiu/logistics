import type { WarehouseLayout } from '../api/generated.ts'
import { buildingColumns, locationCode, normalizeLayout, rackFootprint, type Area, type Layout, type LayoutRack } from './layout.ts'
import { RACK_TYPES } from './rack-types.ts'

// Regulile configurației depozitului, în browser: aceleași ca LayoutValidator din server
// (Logistics.Domain.Warehouse.Layout), cu aceleași mesaje, ca editorul să le arate pe loc. Serverul
// rămâne cel care hotărăște: o ciornă se salvează doar cu structura bună, se publică doar cu așezarea
// bună. Câmpurile sunt ca în erorile API-ului: racks[3], racks[3].row.
//
// Două trepte, ca în server:
//  - structura (regulile implicite): documentul întreg, coduri și măsuri în limite, unice, clase existente;
//  - așezarea (placement): în hală, fără suprapuneri, nu peste stâlpi sau zone libere, culoarul din față,
//    rampele pe pereți.

export const MAX_LOCATIONS = 100_000

/** Felurile de zonă: cele care lasă rafturi peste ele (depozitarea, una oarecare) și cele care nu. */
const ZONE_KINDS: Record<string, boolean> = {
  receiving: false,
  dispatch: false,
  staging: false,
  charging: false,
  quarantine: false,
  aisle: false,
  highway: false,
  storage: true,
  custom: true,
}
export const zoneKinds = Object.keys(ZONE_KINDS)
const WALLS = ['N', 'S', 'E', 'W']

/** Felul elementului unei probleme, ca editorul să-l arate (clasele de marfă și hala sunt în panoul halei). */
export type IssueKind = 'building' | 'class' | 'rack' | 'zone' | 'dock' | 'equipment'

/** O regulă încălcată: câmpul (ca în erorile API-ului), mesajul și elementul, dacă e unul. */
export type LayoutRuleIssue = { field: string; message: string; kind: IssueKind | null; id: string | null }

const TOO_LONG = (max: number) => `Cel mult ${max} de caractere.`

const metersFormat = new Intl.NumberFormat('ro-RO', { maximumFractionDigits: 2 })
const meters = (mm: number) => `${metersFormat.format(mm / 1000)} m`
const zoneName = (zone: { name: string | null; id: string }) => `„${zone.name || zone.id}”`
const between = (value: unknown, min: number, max: number) => Number.isInteger(value) && (value as number) >= min && (value as number) <= max

/** Dreptunghi pe hală (mm): x, z, lungimea pe x, lățimea pe z. */
export const area = (x: number, z: number, length: number, width: number): Area => ({ x, z, length, width })
const right = (a: Area) => a.x + a.length
const bottom = (a: Area) => a.z + a.width
export const overlaps = (a: Area, b: Area) => a.x < right(b) && b.x < right(a) && a.z < bottom(b) && b.z < bottom(a)
export const within = (a: Area, outer: Area) => a.x >= outer.x && a.z >= outer.z && right(a) <= right(outer) && bottom(a) <= bottom(outer)

/** Spațiul din fața raftului, cât culoarul: de acolo se ia marfa. */
export function rackFront(rack: LayoutRack, aisle: number) {
  const f = rackFootprint(rack)
  switch (rack.rotation) {
    case 0:
      return area(f.x, f.z - aisle, f.length, aisle)
    case 90:
      return area(f.x - aisle, f.z, aisle, f.width)
    case 180:
      return area(f.x, f.z + f.width, f.length, aisle)
    default:
      return area(f.x + f.length, f.z, aisle, f.width)
  }
}

/** Câte locații de raft are configurația. */
export function locationCount(layout: Pick<Layout, 'racks'>) {
  return layout.racks.reduce((sum, rack) => {
    const cells = new Set(
      rack.skip
        .filter((c) => c.column >= 1 && c.column <= rack.bays.length && c.level >= 1 && c.level <= rack.levels.length)
        .map((c) => `${c.column}:${c.level}`),
    )
    return sum + rack.bays.length * rack.levels.length - cells.size
  }, 0)
}

const isObject = (value: unknown): value is Record<string, unknown> => typeof value === 'object' && value !== null

/** Are documentul toate părțile (listele, elementele cu id-ul și ce le trebuie)? Un fișier importat poate să nu le aibă. */
function complete(layout: unknown): layout is WarehouseLayout {
  if (!isObject(layout) || !isObject(layout.building)) return false
  const lists = ['racks', 'zones', 'docks', 'equipment', 'storageClasses'] as const
  if (lists.some((key) => !Array.isArray(layout[key] ?? []))) return false
  const all = (key: (typeof lists)[number]) => (layout[key] ?? []) as unknown[]
  const has = (item: unknown, ...keys: string[]): item is Record<string, unknown> => isObject(item) && keys.every((key) => item[key] != null)
  return (
    all('racks').every(
      (r) =>
        has(r, 'id', 'row') &&
        Array.isArray(r.bays) &&
        Array.isArray(r.levels) &&
        r.bays.every(Boolean) &&
        r.levels.every(Boolean) &&
        ((r.skip ?? []) as unknown[]).every(Boolean),
    ) &&
    all('zones').every((z) => has(z, 'id', 'kind')) &&
    all('docks').every((d) => has(d, 'id', 'wall')) &&
    all('equipment').every((e) => has(e, 'id', 'kind')) &&
    all('storageClasses').every((c) => has(c, 'id', 'name', 'color'))
  )
}

/**
 * Ce încalcă documentul (oricare: și unul importat, și unul neîntreg): problemele, fiecare cu elementul ei, ca
 * editorul să-l arate. Cu placement: false, doar structura (ce oprește salvarea ciornei).
 */
export function validate(input: unknown, { placement = true }: { placement?: boolean } = {}): LayoutRuleIssue[] {
  const issues: LayoutRuleIssue[] = []
  const add = (field: string, message: string, kind: IssueKind | null = null, id: string | null = null) => issues.push({ field, message, kind, id })
  if (!complete(input)) {
    add('layout', 'Configurația nu e întreagă: lipsesc părți din document.')
    return issues
  }
  const layout = normalizeLayout(input)
  const { building } = layout
  const classIds = new Set(layout.storageClasses.map((c) => c.id))

  if (layout.version !== 1) add('version', 'Documentul e dintr-o versiune pe care aplicația nu o cunoaște.')
  if (!between(building.length, 5_000, 1_000_000)) add('building.length', 'Lungimea halei e între 5 și 1.000 m.', 'building')
  if (!between(building.width, 5_000, 1_000_000)) add('building.width', 'Lățimea halei e între 5 și 1.000 m.', 'building')
  if (!between(building.height, 2_500, 50_000)) add('building.height', 'Înălțimea halei e între 2,5 și 50 m.', 'building')
  if (!between(building.columnSpacing, 2_000, 100_000)) add('building.columnSpacing', 'Stâlpii sunt la 2–100 m unul de altul.', 'building')
  if (!between(building.purlinSpacing, 1_000, 100_000)) add('building.purlinSpacing', 'Panele sunt la 1–100 m una de alta.', 'building')
  if (!between(layout.minAisle, 800, 10_000)) add('minAisle', 'Culoarul are între 0,8 și 10 m.', 'building')

  // ---------- clasele de marfă ----------
  if (layout.storageClasses.length > 100) add('storageClasses', 'Cel mult 100 de clase de marfă.')
  layout.storageClasses.forEach((c, i) => {
    const at = `storageClasses[${i}]`
    const mark = (field: string, message: string) => add(field, message, 'class', c.id)
    if (!c.id) mark(`${at}.id`, 'Clasa nu are id.')
    else if (c.id.length > 40) mark(`${at}.id`, TOO_LONG(40))
    if (!c.name) mark(`${at}.name`, 'Completează numele clasei.')
    else if (c.name.length > 40) mark(`${at}.name`, TOO_LONG(40))
    if (!/^#[0-9a-fA-F]{6}$/.test(c.color)) mark(`${at}.color`, 'Culoarea e de forma #2563eb.')
    if (c.mode !== 'preferred' && c.mode !== 'exclusive') mark(`${at}.mode`, 'Alege: rândurile clasei o preferă sau o primesc doar pe ea.')
    if (c.prefixes.length > 200) mark(`${at}.prefixes`, 'Cel mult 200 de începuturi de cod.')
    c.prefixes.forEach((p, j) => {
      if (!p) mark(`${at}.prefixes[${j}]`, 'Un început de cod e gol.')
      else if (p.length > 40) mark(`${at}.prefixes[${j}]`, TOO_LONG(40))
    })
    if (c.products.length > 5000) mark(`${at}.products`, 'Cel mult 5.000 de coduri.')
    c.products.forEach((p, j) => {
      if (!p) mark(`${at}.products[${j}]`, 'Un cod e gol.')
      else if (p.length > 60) mark(`${at}.products[${j}]`, TOO_LONG(60))
    })
  })
  unique(
    layout.storageClasses,
    (c) => c.id,
    'storageClasses',
    (id) => `Două clase au același id (${id}).`,
    'class',
    add,
  )

  // ---------- rafturile ----------
  if (layout.racks.length > 2000) add('racks', 'Cel mult 2.000 de rafturi.')
  if (locationCount(layout) > MAX_LOCATIONS) add('racks', 'Cel mult 100.000 de locații într-un depozit.')
  layout.racks.forEach((r, i) => {
    const at = `racks[${i}]`
    const mark = (field: string, message: string) => add(field, message, 'rack', r.id)
    if (!r.id) mark(`${at}.id`, 'Raftul nu are id.')
    else if (r.id.length > 40) mark(`${at}.id`, TOO_LONG(40))
    if (!/^[A-Z0-9]{1,4}$/.test(r.row)) mark(`${at}.row`, 'Codul rândului are 1–4 litere mari sau cifre (A, B2, R01).')
    if (!Object.hasOwn(RACK_TYPES, r.type)) mark(`${at}.type`, 'Felul raftului nu e cunoscut.')
    if (![0, 90, 180, 270].includes(r.rotation)) mark(`${at}.rotation`, 'Raftul se rotește doar cu 0, 90, 180 sau 270 de grade.')
    if (!between(r.x, -1_000_000, 2_000_000)) mark(`${at}.x`, 'Raftul e prea departe de hală.')
    if (!between(r.z, -1_000_000, 2_000_000)) mark(`${at}.z`, 'Raftul e prea departe de hală.')
    if (!between(r.depth, 300, 5_000)) mark(`${at}.depth`, 'Adâncimea raftului e între 0,3 și 5 m.')
    if (!between(r.height, 500, 50_000)) mark(`${at}.height`, 'Înălțimea raftului e între 0,5 și 50 m.')
    if (r.numbering !== 'forward' && r.numbering !== 'reverse') mark(`${at}.numbering`, 'Coloana 01 e la început sau la capăt.')
    if (r.bays.length < 1 || r.bays.length > 200) mark(`${at}.bays`, 'Raftul are între 1 și 200 de coloane.')
    r.bays.forEach((bay, j) => {
      if (!between(bay.width, 300, 10_000)) mark(`${at}.bays[${j}]`, 'O coloană are între 0,3 și 10 m.')
    })
    if (r.levels.length < 1 || r.levels.length > 30) mark(`${at}.levels`, 'Raftul are între 1 și 30 de niveluri.')
    if (!rising(r.levels, r.height)) mark(`${at}.levels`, 'Nivelurile urcă de jos în sus și rămân sub capătul stâlpilor.')
    const load = 'Sarcina pe locație e între 1 și 100.000 kg.'
    if (r.maxLoad != null && !between(r.maxLoad, 1, 100_000)) mark(`${at}.maxLoad`, load)
    r.levels.forEach((level, j) => {
      if (level.maxLoad != null && !between(level.maxLoad, 1, 100_000)) mark(`${at}.levels[${j}]`, load)
    })
    r.skip.forEach((cell, j) => {
      if (!(cell.column >= 1 && cell.column <= r.bays.length && cell.level >= 1 && cell.level <= r.levels.length))
        mark(`${at}.skip[${j}]`, 'O celulă sărită nu e în raft.')
    })
    if (locationCode(r.row, r.bays.length, r.levels.length).length > 20) mark(`${at}.row`, 'Codul locațiilor iese prea lung.')
    // ce cere fiecare fel de raft
    if (r.type === 'shelf') {
      if (r.depth > 1_500) mark(`${at}.depth`, 'Polițele au cel mult 1,5 m adâncime.')
      r.bays.forEach((bay, j) => {
        if (bay.width > 3_000) mark(`${at}.bays[${j}]`, 'O coloană de polițe are cel mult 3 m.')
      })
    } else if (r.type === 'floor') {
      if (r.levels.length > 0 && r.levels[0].elevation !== 0) mark(`${at}.levels`, 'La stivuirea la sol, primul nivel e pe podea (0 m).')
      if (r.levels.length > 8) mark(`${at}.levels`, 'La stivuirea la sol, cel mult 8 paleți unul peste altul.')
    } else if (r.type === 'cantilever') {
      if (r.depth > 2_500) mark(`${at}.depth`, 'Brațele consolei au cel mult 2,5 m.')
      r.bays.forEach((bay, j) => {
        if (bay.width > 3_000) mark(`${at}.bays[${j}]`, 'Stâlpii consolei sunt la cel mult 3 m unul de altul.')
      })
    }
  })
  unique(
    layout.racks,
    (r) => r.id,
    'racks',
    (id) => `Două rafturi au același id (${id}).`,
    'rack',
    add,
  )
  unique(
    layout.racks,
    (r) => r.row,
    'racks',
    (row) => `Rândul ${row} apare de două ori.`,
    'rack',
    add,
  )
  layout.racks.forEach((r, i) => {
    if (r.storageClass != null && !classIds.has(r.storageClass))
      add(`racks[${i}].storageClass`, `Rândul ${r.row} are o clasă de marfă care nu mai există.`, 'rack', r.id)
    if (r.levels.some((l) => l.storageClass != null && !classIds.has(l.storageClass)))
      add(`racks[${i}].levels`, `Un nivel din rândul ${r.row} are o clasă de marfă care nu mai există.`, 'rack', r.id)
  })

  // ---------- zonele, rampele, echipamentele ----------
  if (layout.zones.length > 1000) add('zones', 'Cel mult 1.000 de zone.')
  layout.zones.forEach((z, i) => {
    const at = `zones[${i}]`
    const mark = (field: string, message: string) => add(field, message, 'zone', z.id)
    if (!z.id) mark(`${at}.id`, 'Zona nu are id.')
    else if (z.id.length > 40) mark(`${at}.id`, TOO_LONG(40))
    if (!Object.hasOwn(ZONE_KINDS, z.kind)) mark(`${at}.kind`, 'Felul zonei nu e cunoscut.')
    if ((z.name ?? '').length > 60) mark(`${at}.name`, TOO_LONG(60))
    if (!between(z.length, 100, 1_000_000)) mark(`${at}.length`, 'Zona are între 0,1 și 1.000 m.')
    if (!between(z.width, 100, 1_000_000)) mark(`${at}.width`, 'Zona are între 0,1 și 1.000 m.')
    if (!between(z.x, -1_000_000, 2_000_000)) mark(`${at}.x`, 'Zona e prea departe de hală.')
    if (!between(z.z, -1_000_000, 2_000_000)) mark(`${at}.z`, 'Zona e prea departe de hală.')
  })
  unique(
    layout.zones,
    (z) => z.id,
    'zones',
    (id) => `Două zone au același id (${id}).`,
    'zone',
    add,
  )

  if (layout.docks.length > 200) add('docks', 'Cel mult 200 de rampe.')
  layout.docks.forEach((d, i) => {
    const at = `docks[${i}]`
    const mark = (field: string, message: string) => add(field, message, 'dock', d.id)
    if (!d.id) mark(`${at}.id`, 'Rampa nu are id.')
    else if (d.id.length > 40) mark(`${at}.id`, TOO_LONG(40))
    if (!between(d.number, 1, 999)) mark(`${at}.number`, 'Numărul rampei e între 1 și 999.')
    if (!WALLS.includes(d.wall)) mark(`${at}.wall`, 'Alege peretele: N, S, E sau W.')
    if (!between(d.width, 1_000, 10_000)) mark(`${at}.width`, 'Ușa rampei are între 1 și 10 m.')
    if ((d.name ?? '').length > 30) mark(`${at}.name`, TOO_LONG(30))
    if ((d.floorLabel ?? '').length > 60) mark(`${at}.floorLabel`, TOO_LONG(60))
  })
  unique(
    layout.docks,
    (d) => d.id,
    'docks',
    (id) => `Două rampe au același id (${id}).`,
    'dock',
    add,
  )
  unique(
    layout.docks,
    (d) => String(d.number),
    'docks',
    (n) => `Rampa ${n} apare de două ori.`,
    'dock',
    add,
  )

  if (layout.equipment.length > 5000) add('equipment', 'Cel mult 5.000 de echipamente.')
  layout.equipment.forEach((e, i) => {
    const at = `equipment[${i}]`
    const mark = (field: string, message: string) => add(field, message, 'equipment', e.id)
    if (!e.id) mark(`${at}.id`, 'Echipamentul nu are id.')
    else if (e.id.length > 40) mark(`${at}.id`, TOO_LONG(40))
    if (!/^[a-z0-9-]{1,40}$/.test(e.kind)) mark(`${at}.kind`, 'Felul echipamentului nu e valid.')
    if ((e.name ?? '').length > 60) mark(`${at}.name`, TOO_LONG(60))
    if (!between(e.rotation, 0, 359)) mark(`${at}.rotation`, 'Rotația e între 0 și 359 de grade.')
  })
  unique(
    layout.equipment,
    (e) => e.id,
    'equipment',
    (id) => `Două echipamente au același id (${id}).`,
    'equipment',
    add,
  )

  if (placement) place(layout, add)
  return issues
}

/** Doar structura: ce oprește salvarea ciornei. */
export const structureIssues = (layout: unknown) => validate(layout, { placement: false })

type Add = (field: string, message: string, kind?: IssueKind | null, id?: string | null) => void

function place(layout: Layout, add: Add) {
  const hall = area(0, 0, layout.building.length, layout.building.width)
  const columns = buildingColumns(layout.building)
  const blocking = layout.zones.filter((zone) => ZONE_KINDS[zone.kind] === false)
  const aisle = layout.minAisle
  const racks = layout.racks
  const prints = racks.map(rackFootprint)

  racks.forEach((rack, i) => {
    const field = `racks[${i}]`
    const mark = (message: string) => add(field, message, 'rack', rack.id)
    const footprint = prints[i]
    if (!within(footprint, hall)) {
      mark(`Rândul ${rack.row} iese din hală.`)
      return
    }
    if (rack.height > layout.building.height) mark(`Rândul ${rack.row} e mai înalt decât hala.`)
    for (let j = i + 1; j < racks.length; j++) {
      if (overlaps(footprint, prints[j])) mark(`Rândul ${rack.row} se suprapune cu rândul ${racks[j].row}.`)
    }
    if (columns.some((column) => overlaps(footprint, column))) mark(`Rândul ${rack.row} e peste un stâlp al halei.`)
    for (const zone of blocking) {
      if (overlaps(footprint, area(zone.x, zone.z, zone.length, zone.width))) mark(`Rândul ${rack.row} e peste zona ${zoneName(zone)}.`)
    }
    const front = rackFront(rack, aisle)
    const blocked = racks.filter((_, j) => j !== i && overlaps(front, prints[j])).map((other) => other.row)
    if (!within(front, hall)) mark(`În fața rândului ${rack.row} nu încape culoarul de ${meters(aisle)}: e prea aproape de perete.`)
    else if (blocked.length)
      mark(`În fața rândului ${rack.row} nu încape culoarul de ${meters(aisle)}: e prea aproape de rândul ${blocked.join(', ')}.`)
  })

  layout.zones.forEach((zone, i) => {
    if (!within(area(zone.x, zone.z, zone.length, zone.width), hall)) add(`zones[${i}]`, `Zona ${zoneName(zone)} iese din hală.`, 'zone', zone.id)
  })

  layout.docks.forEach((dock, i) => {
    const half = Math.trunc(dock.width / 2)
    const wall = dock.wall === 'N' || dock.wall === 'S' ? layout.building.length : layout.building.width
    if (dock.offset - half < 0 || dock.offset + half > wall) add(`docks[${i}]`, `Ușa rampei ${dock.number} iese din perete.`, 'dock', dock.id)
    for (let j = i + 1; j < layout.docks.length; j++) {
      const other = layout.docks[j]
      if (other.wall === dock.wall && Math.abs(other.offset - dock.offset) < half + Math.trunc(other.width / 2)) {
        add(`docks[${i}]`, `Rampele ${dock.number} și ${other.number} se suprapun.`, 'dock', dock.id)
      }
    }
  })

  layout.equipment.forEach((item, i) => {
    if (!within(area(item.x, item.z, 0, 0), hall))
      add(`equipment[${i}]`, `Echipamentul ${item.name || item.id} e în afara halei.`, 'equipment', item.id)
  })
}

function rising(levels: { elevation: number }[], height: number) {
  return levels.every(
    (level, i) => level.elevation >= 0 && level.elevation <= height - 100 && (i === 0 || level.elevation - levels[i - 1].elevation >= 100),
  )
}

function unique<T extends { id: string }>(
  items: T[],
  key: (item: T) => string,
  list: string,
  message: (value: string) => string,
  kind: IssueKind,
  add: Add,
) {
  const seen = new Set<string>()
  items.forEach((item, i) => {
    const value = key(item)
    if (value === '' || value == null) return
    if (seen.has(value)) add(`${list}[${i}]`, message(value), kind, item.id)
    else seen.add(value)
  })
}
