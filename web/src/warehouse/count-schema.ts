import { z } from 'zod'
import type { CountedRequest } from '../api/generated.ts'
import { exactQuantity } from '../ui/form.ts'

// Formularul numărării unui raft: regulile fiecărui câmp, ca pe server (StockCountService.CountAsync), pe loc.
// Ce leagă câmpurile (un produs scris de două ori) refuză doar serverul, la salvare.

const required = 'Scrie cantitatea ca număr (0 dacă nu e).'

// o cantitate golită e null
const quantity = z
  .number()
  .nullable()
  .refine((value) => value === null || (value >= 0 && exactQuantity(value)), 'Cantitatea e un număr pozitiv, cu cel mult 3 zecimale.')

const extra = z
  .object({ product: z.string().trim(), name: z.string().trim(), unit: z.string().trim(), quantity })
  // un rând lăsat gol nu se trimite; unul început cere codul și cantitatea
  .superRefine(({ product, quantity }, context) => {
    if (product === '' && quantity === null) return
    if (product === '') context.addIssue({ code: 'custom', path: ['product'], message: 'Scrie codul produsului găsit.' })
    if (quantity === null) context.addIssue({ code: 'custom', path: ['quantity'], message: required })
  })

/** Cât s-a găsit din fiecare produs al raftului (în ordinea lor) și ce mai era pe el. */
export const countSchema = z.object({
  found: z.array(quantity.refine((value) => value !== null, required).pipe(z.number())),
  extras: z.array(extra),
})

export type CountFields = z.input<typeof countSchema>
export type CountValues = z.output<typeof countSchema>

export const blankExtra: CountFields['extras'][number] = { product: '', name: '', unit: '', quantity: null }

/** Ce se trimite: produsele raftului, cu cât s-a găsit, apoi rândurile „Alt produs” completate. */
export function countedOf(products: string[], { found, extras }: CountValues): CountedRequest[] {
  return [
    ...products.map((product, index) => ({ product, quantity: found[index]!, name: null, unit: null })),
    ...extras
      .filter((extra) => extra.product !== '' || extra.quantity !== null)
      .map((extra) => ({ product: extra.product, quantity: extra.quantity, name: extra.name || null, unit: extra.unit || null })),
  ]
}
