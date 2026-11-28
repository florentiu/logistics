import type { LoadSceneResponse } from '../api/generated.ts'
import { packAll, type Packed } from '../load-plans/packing.ts'
import { count } from '../ui/format.ts'

// Coletele din încărcarea 3D a unei mașini: așezate în dubă (load-plans/packing.ts) și ce scrie sub ea.

/** Un colet de pus în dubă: laturile (cm), comanda lui și a câta oprire e (0: fără oprire). */
export type VanParcel = { l: number; w: number; h: number; order: string; stop: number }

const volume = ({ l, w, h }: { l: number; w: number; h: number }) => l * w * h

/**
 * Coletele așezate în spațiul de încărcare, în ordinea încărcării: comenzile vin cu ultima oprire întâi, iar din
 * fiecare comandă intră întâi coletele mari. Planul e confirmat: ce nu încape doar se arată.
 */
export function packedVan(scene: LoadSceneResponse): Packed<VanParcel> {
  const parcels = scene.orders.flatMap((order) =>
    [...order.parcels].sort((a, b) => volume(b) - volume(a)).map((parcel) => ({ ...parcel, order: order.number, stop: order.stop ?? 0 })),
  )
  return packAll(scene.vehicle.cargo, parcels)
}

/** Câte colete sunt în dubă și câte nu încap în așezarea calculată: ale comenzii alese sau, fără, ale tuturor. */
export function vanSummary(layout: Packed<VanParcel>, order: string | null) {
  const counted = ({ item }: { item: VanParcel }) => order === null || item.order === order
  const placed = layout.placed.filter(counted).length
  const rejected = layout.rejected.filter(counted).length
  return `${count(placed, 'colet în dubă', 'colete în dubă')}${rejected ? ` · ${count(rejected, 'colet nu încape', 'colete nu încap')} în așezarea calculată` : ''}`
}
