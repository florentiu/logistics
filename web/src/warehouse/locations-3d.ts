import type { SceneLocation, StorageClass } from '../api/generated.ts'
import type { StockState } from '../three/warehouse/view.ts'
import type { Slot } from './layout.ts'

// Locațiile în 3D: ce se calculează din scenă (GET /api/warehouse/scene) fără desen — stocul de desenat, cifrele,
// clasele de marfă, activitatea pe rânduri și locațiile din afara planului. Le folosesc pagina și panoul ei, și cu
// desenul oprit (fără WebGL).

/** Stocul de desenat: locațiile cu marfă (culoarea clasei mărfii, ocuparea: 1 = plină) și cele blocate. */
export function sceneStock(locations: SceneLocation[], classes: StorageClass[]): StockState {
  const colors = new Map(classes.map((each) => [each.id, each.color]))
  return {
    occupied: locations
      .filter(({ cell }) => cell.products.length > 0)
      .map(({ cell, class: id }) => ({ code: cell.code, color: id ? (colors.get(id) ?? null) : null, fill: cell.fill?.ratio ?? null })),
    blocked: locations.filter(({ cell }) => cell.blocked !== null).map(({ cell }) => cell.code),
  }
}

/** Câte locații sunt între codurile date: ocupate, libere (nici ocupate, nici blocate) și blocate. */
export function figures(codes: Iterable<string>, stock: StockState) {
  const occupied = new Set(stock.occupied.map(({ code }) => code))
  const blocked = new Set(stock.blocked)
  const result = { total: 0, full: 0, free: 0, blocked: 0 }
  for (const code of codes) {
    result.total++
    if (occupied.has(code)) result.full++
    if (blocked.has(code)) result.blocked++
    if (!occupied.has(code) && !blocked.has(code)) result.free++
  }
  return result
}

/** Clasele de marfă, fiecare cu câte locații ocupate are, și câte ocupate sunt fără clasă. */
export function classLegend(locations: SceneLocation[], classes: StorageClass[]) {
  const counts = new Map<string | null, number>()
  for (const { cell, class: id } of locations) {
    if (cell.products.length > 0) counts.set(id, (counts.get(id) ?? 0) + 1)
  }
  return {
    legend: classes.map((storageClass) => ({ storageClass, count: counts.get(storageClass.id) ?? 0 })),
    unclassified: counts.get(null) ?? 0,
  }
}

/** Culegerile pe locații, adunate pe raft (id) și pe rând (cod); ce nu e pe plan nu se numără. */
export function pickActivity(activity: Record<string, number>, byCode: Map<string, Slot>) {
  const racks = new Map<string, number>()
  const rows = new Map<string, number>()
  for (const [code, picks] of Object.entries(activity)) {
    const slot = byCode.get(code)
    if (!slot) continue
    racks.set(slot.rack, (racks.get(slot.rack) ?? 0) + picks)
    rows.set(slot.row, (rows.get(slot.row) ?? 0) + picks)
  }
  return { racks, rows }
}

/** Harta de căldură a activității: fiecare raft (id) față de cel mai folosit, 0…1. */
export function activityHeat(racks: Map<string, number>, rackIds: string[]) {
  const busiest = Math.max(0, ...racks.values())
  return new Map(rackIds.map((id) => [id, busiest ? (racks.get(id) ?? 0) / busiest : 0]))
}

/** Cele mai folosite rânduri, cu culegerile lor, cel mult `limit`. */
export function busiestRows(rows: Map<string, number>, limit = 5) {
  return [...rows].sort((a, b) => b[1] - a[1]).slice(0, limit)
}

/** Locațiile care nu sunt pe plan: cele cu marfă sau blocate care lipsesc din configurație și rafturile din afara ei. */
export function offPlan(stock: StockState, byCode: Map<string, Slot>, outside: string[]) {
  const missing = [...stock.occupied.map(({ code }) => code), ...stock.blocked].filter((code) => !byCode.has(code))
  return [...new Set([...missing, ...outside])]
}
