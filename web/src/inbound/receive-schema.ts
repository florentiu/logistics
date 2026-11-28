import { z } from 'zod'
import type { BatchRequest } from '../api/generated.ts'
import { exactQuantity } from '../ui/form.ts'

// Formularul recepției: regulile fiecărui câmp, ca pe server (ArrivalLine.WithReceipt), pe loc. Ce leagă câmpuri
// între ele (deteriorate cel mult cât s-a primit, loturile adunate cât marfa bună, un lot de două ori) verifică
// doar serverul, la confirmare.

const quantities = 'Cantitățile nu pot fi negative.'
const decimals = 'Cantitățile au cel mult 3 zecimale.'
const firstExpiry = '2000-01-01'
const lastExpiry = '2100-12-31'

// o cantitate golită e null
const quantity = z
  .number()
  .nullable()
  .refine((value) => value === null || value >= 0, quantities)
  .refine((value) => value === null || value < 0 || exactQuantity(value), decimals)

const lot = z.object({
  batch: z.string().trim().max(40, 'Numărul lotului are cel mult 40 de caractere.'),
  // „aaaa-ll-zz” se compară ca text
  expires: z.string().refine((day) => day === '' || (day >= firstExpiry && day <= lastExpiry), 'Data expirării nu e bună.'),
  quantity: z.number().nullable(),
})

const line = z
  .object({
    received: quantity.refine((value) => value !== null, 'Scrie cantitățile ca numere.').pipe(z.number()),
    damaged: quantity, // gol: nimic deteriorat
    lots: z.array(lot),
  })
  // cantitatea unui lot contează doar când marfa bună e împărțită pe mai multe loturi
  .superRefine(({ lots }, context) => {
    if (lots.length < 2) return
    lots.forEach(({ quantity }, index) => {
      if (quantity === null || quantity <= 0 || !exactQuantity(quantity)) {
        context.addIssue({ code: 'custom', path: ['lots', index, 'quantity'], message: 'Cantitatea unui lot e un număr pozitiv, cu cel mult 3 zecimale.' })
      }
    })
  })

/** Liniile, în ordinea avizului. */
export const receiveSchema = z.object({ lines: z.array(line) })

export type ReceiveFields = z.input<typeof receiveSchema>
export type ReceiveValues = z.output<typeof receiveSchema>
export type LotFields = ReceiveFields['lines'][number]['lots'][number]

export const blankLot: LotFields = { batch: '', expires: '', quantity: null }

/** Loturile de trimis: cele cu număr sau dată; la unul singur, fără cantitate (e toată marfa bună). */
export function batchesOf(lots: ReceiveValues['lines'][number]['lots']): BatchRequest[] {
  const written = lots
    .filter((lot) => lot.batch || lot.expires)
    .map((lot) => ({ number: lot.batch.toUpperCase(), expires: lot.expires || null, quantity: lot.quantity }))
  return written.length === 1 ? [{ ...written[0]!, quantity: null }] : written
}
