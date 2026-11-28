import { z } from 'zod'
import type { LocationProduct, OpenPickEntry, PutawayEntry } from '../api/generated.ts'
import { exactQuantity } from '../ui/form.ts'
import { formatNumber } from '../ui/format.ts'
import { rackTypes, type RackTypeKey } from './rack-types.ts'

// Ferestrele pașilor din Depozit: regulile câmpurilor, cu mesajele serverului (ProductSheet, WarehouseService,
// Pick). Raftul (dacă există, dacă e blocat, dacă încape marfa) îl verifică serverul.

const decimals = 'Cantitatea are cel mult 3 zecimale.'
// un câmp numeric golit e null
const optional = z.number().nullable()
const between = (low: number, high: number, integer: boolean) => (value: number | null) =>
  value === null || (value >= low && value <= high && (integer ? Number.isInteger(value) : exactQuantity(value)))

/** Fișa unui produs; ce rămâne gol nu se socotește. */
export const productSchema = z.object({
  name: z.string().trim().min(1, 'Scrie denumirea produsului.').max(120, 'Denumirea are cel mult 120 de caractere.'),
  unit: z.string().trim().min(1, 'Unitatea de măsură are 1–10 caractere (BUC, KG).').max(10, 'Unitatea de măsură are 1–10 caractere (BUC, KG).'),
  palletLength: optional.refine(between(1, 20_000, true), 'Laturile paletului sunt între 1 și 20.000 mm.'),
  palletWidth: optional.refine(between(1, 20_000, true), 'Laturile paletului sunt între 1 și 20.000 mm.'),
  palletHeight: optional.refine(between(1, 20_000, true), 'Laturile paletului sunt între 1 și 20.000 mm.'),
  palletWeight: optional.refine(
    (weight) => weight === null || (weight > 0 && weight <= 50_000 && exactQuantity(weight)),
    'Paletul plin cântărește între 0,001 și 50.000 kg, cu cel mult 3 zecimale.',
  ),
  perPallet: optional.refine(between(1, 1_000_000, true), 'Pe un palet intră între 1 și 1.000.000 de bucăți.'),
  stackable: z.enum(['', 'true', 'false']).transform((value) => (value === '' ? null : value === 'true')),
  rotation: z.string().transform((value) => value || null),
})

/** O cantitate de mutat: scrisă, cu cel mult 3 zecimale, pozitivă și cel mult `most` (altfel `tooMuch`). */
const quantityUpTo = (most: number, tooMuch: string) =>
  optional
    .refine((quantity) => quantity !== null, 'Scrie cantitatea.')
    .refine((quantity) => quantity === null || exactQuantity(quantity), decimals)
    .refine((quantity) => quantity === null || !exactQuantity(quantity) || (quantity > 0 && quantity <= most), tooMuch)
    .pipe(z.number())

/** Raftul, cum îl scrie omul sau scanerul: fără spații, cu litere mari. */
const rack = z.string().trim().toUpperCase().min(1, 'Scrie raftul.')

/** Depozitarea: raftul și cât se pune pe el, cel mult cât e în recepție. */
export function putawaySchema(item: PutawayEntry) {
  return z.object({
    location: rack,
    quantity: quantityUpTo(item.quantity, `Din ${item.productName} poți depozita cel mult ${formatNumber(item.quantity)} ${item.unit}.`),
  })
}

/** Mutarea între rafturi: raftul de sosire și cât se mută, cel mult cât e pe raftul de plecare. */
export function relocateSchema(product: Pick<LocationProduct, 'name' | 'quantity' | 'unit'>, from: string) {
  return z.object({
    to: rack,
    quantity: quantityUpTo(
      product.quantity,
      `De pe ${from} poți muta cel mult ${formatNumber(product.quantity)} ${product.unit} de ${product.name}.`,
    ),
  })
}

/** Blocarea unei locații: de ce (Location.Block, cel mult Location.ReasonMaxLength caractere). */
export const blockSchema = z.object({
  reason: z.string().trim().min(3, 'Scrie de ce e blocată locația (de exemplu: raft deteriorat).').max(120, 'Motivul are cel mult 120 de caractere.'),
})

/** Rândurile de cules (cele cu raft), în ordinea listei. */
export const locatedLines = (pick: OpenPickEntry) => pick.lines.filter((line) => line.location)

/** Culegerea: de pe fiecare raft, între 0 și cât e de cules. */
export function pickSchema(pick: OpenPickEntry) {
  return z.object({
    picked: z.array(optional).superRefine((picked, context) => {
      locatedLines(pick).forEach((line, index) => {
        const quantity = picked[index] ?? null
        const message =
          quantity === null
            ? 'Scrie cât ai cules (0 dacă nimic).'
            : !exactQuantity(quantity)
              ? decimals
              : quantity < 0 || quantity > line.quantity
                ? `Se culeg între 0 și ${formatNumber(line.quantity)} ${line.unit}.`
                : null
        if (message) context.addIssue({ code: 'custom', path: [index], message })
      })
    }),
  })
}

/** Un număr întreg scris, între `low` și `high`. */
const wholeBetween = (low: number, high: number, message: string) =>
  optional.refine((value) => value !== null && Number.isInteger(value) && value >= low && value <= high, message).pipe(z.number())

/** O măsură scrisă în metri, între `low` și `high`; iese în mm, întreagă, ca în configurație. */
const metresBetween = (low: number, high: number, message: string) =>
  optional
    .refine((value) => value !== null && value >= low && value <= high, message)
    .pipe(z.number())
    .transform((value) => Math.round(value * 1000))

/**
 * Rândurile de rafturi de generat (Configurație): felul, câte, coloanele, nivelurile, culoarul și colțul de unde încep,
 * cu limitele regulilor configurației (LayoutValidator); măsurile se scriu în metri și ies în mm. Așezarea (în hală,
 * fără suprapuneri) o verifică regulile, după generare.
 */
export const rowsSchema = z.object({
  type: z.enum(rackTypes as [RackTypeKey, ...RackTypeKey[]]),
  rows: wholeBetween(1, 2000, 'Între 1 și 2.000 de rânduri.'),
  bays: wholeBetween(1, 200, 'Raftul are între 1 și 200 de coloane.'),
  bayWidth: metresBetween(0.3, 10, 'O coloană are între 0,3 și 10 m.'),
  depth: metresBetween(0.3, 5, 'Adâncimea raftului e între 0,3 și 5 m.'),
  levels: wholeBetween(1, 30, 'Raftul are între 1 și 30 de niveluri.'),
  firstLevel: metresBetween(0, 50, 'Primul nivel e între 0 și 50 m de la podea.'),
  pitch: metresBetween(0.1, 50, 'Între niveluri sunt 0,1–50 m.'),
  aisle: metresBetween(0.8, 10, 'Culoarul are între 0,8 și 10 m.'),
  x: metresBetween(-1000, 2000, 'Raftul e prea departe de hală.'),
  z: metresBetween(-1000, 2000, 'Raftul e prea departe de hală.'),
  direction: z.enum(['x', 'z']),
  column01: z.enum(['start', 'end']),
  firstRow: z
    .string()
    .trim()
    .toUpperCase()
    .regex(/^[A-Z]{1,4}$/, 'Primul rând are 1–4 litere (A, AA).'),
  storageClass: z.string().transform((value) => value || null),
  backToBack: z.boolean(),
  markAisles: z.boolean(),
})
