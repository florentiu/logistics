import type { PlanResponse, PlanSettingsResponse, PlannedOrderEntry } from '../api/generated.ts'

/**
 * O coloană a planului: cheia, numele coloanei și al uneia singure („Neplanificate”, „Neplanificat”), culoarea
 * temei (clasa lane-<culoare>, --app-<culoare>) și dacă e un transportator.
 */
export type Lane = { id: string; label: string; one: string; color: string; carrier: boolean }

/** Coloanele planului: Neplanificate, flota, apoi transportatorii firmei, în ordinea din Setări. */
export function lanesOf(settings: PlanSettingsResponse): Lane[] {
  return [
    { id: 'neplanificat', label: 'Neplanificate', one: 'Neplanificat', color: 'neplanificat', carrier: false },
    { id: 'flota', label: 'Flota proprie', one: 'Mașina proprie', color: 'flota', carrier: false },
    ...settings.carriers.map(({ id, name, color }) => ({ id, label: name, one: name, color: `carrier-${color}`, carrier: true })),
  ]
}

/** Coloana cu cheia dată; una necunoscută (un transportator șters între timp) se arată după cheie. */
export const laneOf = (lanes: Lane[], id: string): Lane => lanes.find((lane) => lane.id === id) ?? { id, label: id, one: id, color: 'neplanificat', carrier: false }

/** Unde stă acum comanda, în forma destinațiilor unei mutări: „vehicle:v1” la flotă, altfel coloana. */
export const placeOf = (order: PlannedOrderEntry) => (order.method === 'flota' ? `vehicle:${order.vehicleId}` : order.method)

/** Cursa unei mașini, după poziția ei în plan (0, 1, 2 …): de ea țin culoarea cursei și a opririlor. */
export const tripIndex = (plan: PlanResponse, vehicleId: string | null | undefined) => Math.max(0, plan.vehicles.findIndex((vehicle) => vehicle.id === vehicleId))

/** Grupul arătat întâi pe ecran îngust: ce cere o decizie (neplanificatele, apoi o mașină supraîncărcată), altfel primul cu comenzi. */
export function firstGroup(plan: Pick<PlanResponse, 'totals' | 'vehicles'>, lanes: Lane[]) {
  if (plan.totals.neplanificat?.count) return 'neplanificat'
  if (plan.vehicles.some((vehicle) => vehicle.overM3)) return 'flota'
  return lanes.find((lane) => plan.totals[lane.id]?.count)?.id ?? 'neplanificat'
}
