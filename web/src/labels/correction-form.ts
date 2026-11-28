import type { Path } from 'react-hook-form'
import { z } from 'zod'
import type { LabelFieldValue } from '../api/generated.ts'
import { isDay } from '../ui/search.ts'

// Formularul corecturilor unei foi. Cheia unui câmp e calea lui în foaie („recipient.name”, LabelField pe server),
// deci și calea în formular. Regulile sunt ale serverului (CorrectionForm.Submit și LabelField.Error), cu aceleași
// mesaje: textul fără spații la capete, de cel mult 150 de caractere; gol e voie, în afară de dată.

const text = z.string().trim().max(150, 'Cel mult 150 de caractere.')
// cu virgulă sau punct la zecimale („9,5”, „9.5”), fără semn și fără separator de mii
const number = text.refine((value) => /^(\d+[.,]?\d*|[.,]\d+)?$/.test(value), 'Trebuie să fie un număr.')
const whole = text.refine((value) => /^\d*$/.test(value), 'Trebuie să fie un număr întreg.')

export const correctionSchema = z.object({
  recipient: z.object({ name: text, street: text, city: text, county: text, postal: text, cui: text }),
  date: text.refine(isDay, 'Alege o dată.'),
  transport: z.object({ label: text, plate: text, destination: text, stop: whole, uit: text, awb: text }),
  content: z.object({ name: text, qty: number, unit: text, dims: text, kg: number }),
  notes: text,
})

export type CorrectionFields = z.input<typeof correctionSchema>
export type CorrectionValues = z.output<typeof correctionSchema>
export type FieldKey = Path<CorrectionFields>

/** Câmpurile formularului, pe grupuri, în ordinea de pe ecran. */
export const fieldGroups: { title: string; keys: FieldKey[] }[] = [
  { title: 'Destinatar', keys: ['recipient.name', 'recipient.street', 'recipient.city', 'recipient.county', 'recipient.postal', 'recipient.cui'] },
  { title: 'Transport', keys: ['date', 'transport.label', 'transport.plate', 'transport.destination', 'transport.stop', 'transport.uit', 'transport.awb'] },
  { title: 'Acest colet', keys: ['content.name', 'content.qty', 'content.unit', 'content.dims', 'content.kg', 'notes'] },
]

/** Valorile formularului din câmpurile foii (GET /api/parcels/{comanda}/{n}): ce scrie acum pe ea. */
export function valuesOf(fields: LabelFieldValue[]): CorrectionFields {
  const values: Record<string, string | Record<string, string>> = {}
  for (const { key, value } of fields) {
    const [head, part] = key.split('.') as [string, string | undefined]
    values[head] = part === undefined ? value : { ...(values[head] as Record<string, string> | undefined), [part]: value }
  }
  return values as CorrectionFields
}

/** Ce se trimite (corecturile și previzualizarea): cheia câmpului → text. */
export function requestOf(values: CorrectionFields): Record<string, string> {
  return Object.fromEntries(
    Object.entries(values).flatMap(([key, value]) =>
      typeof value === 'string' ? [[key, value]] : Object.entries(value).map(([part, text]) => [`${key}.${part}`, text]),
    ),
  )
}
