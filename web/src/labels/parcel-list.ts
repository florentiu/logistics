import type { ParcelGroup, ParcelListOrder, ParcelListParcel } from '../api/generated.ts'

// Lista coletelor din planul de azi (GET /api/parcels): codurile, căutarea și mersul de la un colet la altul.

/** Un colet: comanda și al câtelea e în ea (de la 1). */
export type ParcelRef = { order: string; n: number }

/** Un colet din listă, cu comanda și grupul (cursa sau transportatorul) lui. */
export type ParcelEntry = { group: ParcelGroup; order: ParcelListOrder; parcel: ParcelListParcel }

/** Codul coletului, ca pe foaie (ParcelCode): „CMD-1-03”. */
export const codeOf = ({ order, n }: ParcelRef) => `${order}-${String(n).padStart(2, '0')}`

/** Coletul din codul lui („CMD-1-03” → CMD-1, 3); null dacă nu e un cod. */
export function parcelOf(code: string): ParcelRef | null {
  const match = /^(.+)-(\d+)$/.exec(code)
  const n = match ? Number(match[2]) : 0
  return match && n >= 1 ? { order: match[1]!, n } : null
}

const same = (a: ParcelRef, b: ParcelRef) => a.order === b.order && a.n === b.n

/** Textul fără diacritice și cu litere mici, ca „ș” să se găsească și scriind „s”. */
const fold = (text: string) => text.normalize('NFD').replace(/\p{Diacritic}/gu, '').toLocaleLowerCase('ro-RO')

/**
 * Ce se potrivește căutării: o comandă găsită după număr, client sau localitate rămâne cu toate coletele, altfel
 * rămân coletele găsite după cod; comenzile și grupurile fără colete pleacă.
 */
export function filterGroups(groups: ParcelGroup[], query: string): ParcelGroup[] {
  const wanted = fold(query.trim())
  if (!wanted) return groups
  const matches = (text: string) => fold(text).includes(wanted)
  return groups
    .map((group) => ({
      ...group,
      orders: group.orders
        .map((order) => ([order.id, order.client, order.city].some(matches) ? order : { ...order, parcels: order.parcels.filter((parcel) => matches(parcel.code)) }))
        .filter((order) => order.parcels.length > 0),
    }))
    .filter((group) => group.orders.length > 0)
}

/** Coletele grupurilor, în ordinea din listă. */
export const parcelsIn = (groups: ParcelGroup[]): ParcelRef[] =>
  groups.flatMap((group) => group.orders.flatMap((order) => order.parcels.map(({ n }) => ({ order: order.id, n }))))

/** Coletul de lângă cel ales (−1: cel dinainte, +1: următorul); null la capete sau dacă cel ales nu e în listă. */
export function neighbourOf(list: ParcelRef[], selected: ParcelRef, delta: number): ParcelRef | null {
  const index = list.findIndex((parcel) => same(parcel, selected))
  return index < 0 ? null : (list[index + delta] ?? null)
}

/** Coletul în listă, cu comanda și grupul lui; null dacă nu e în planul de azi. */
export function entryOf(groups: ParcelGroup[], wanted: ParcelRef): ParcelEntry | null {
  for (const group of groups) {
    const order = group.orders.find(({ id }) => id === wanted.order)
    const parcel = order?.parcels.find(({ n }) => n === wanted.n)
    if (order && parcel) return { group, order, parcel }
  }
  return null
}

/**
 * Coletul ales la deschidere: primul al cursei cerute (din Curse, ?trip=), altfel primul din listă. O dubă fără
 * cursă azi nu alege nimic, ca să nu se arate foaia altui transport în locul ei.
 */
export function firstParcel(groups: ParcelGroup[], trip?: string): ParcelRef | null {
  const chosen = trip === undefined ? groups : groups.filter(({ id }) => id === `vehicle:${trip}`)
  return parcelsIn(chosen)[0] ?? null
}
