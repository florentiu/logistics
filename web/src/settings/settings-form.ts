import { get, type FieldError, type FieldErrors } from 'react-hook-form'
import { z } from 'zod'
import type { SettingsDocument } from '../api/generated.ts'

// Formularul Setări: regulile fiecărui câmp, cu mesajele serverului (SettingsValidator), ca greșelile să apară pe
// loc. Ce leagă câmpuri între ele sau cere date de pe server (ora de confirmare după ora limită, transportatorul
// fiecărei zone, cheia Innoship salvată) verifică doar serverul; erorile lui vin pe câmpuri, la salvare.

const innoship = 'innoship'
const positive = 'Trebuie să fie un număr pozitiv.'
const positiveInteger = 'Trebuie să fie un număr întreg pozitiv.'
const atMost = (max: number) => `Cel mult ${max} de caractere.`

const time = z.string().regex(/^([01][0-9]|2[0-3]):[0-5][0-9]$/, 'Ora nu e validă.')
// un câmp numeric golit e null: trebuie completat, nu luat drept 0
const amount = z
  .number()
  .nullable()
  .refine((value) => value !== null && value >= 0, positive)

const carrier = z
  .object({
    id: z.string(),
    name: z.string().trim().min(1, 'Completează numele transportatorului.').max(60, atMost(60)),
    perParcel: amount,
    integration: z.string(),
    color: z.number(),
    options: z.object({ location: z.string(), courierId: z.number().nullable(), serviceId: z.number().nullable() }),
    apiKey: z.string(),
  })
  // opțiunile Innoship contează doar la Innoship
  .superRefine(({ integration, options }, context) => {
    if (integration !== innoship) return
    const location = options.location.trim()
    if (location === '') context.addIssue({ code: 'custom', path: ['options', 'location'], message: 'Completează locația din contul Innoship.' })
    else if (location.length > 50) context.addIssue({ code: 'custom', path: ['options', 'location'], message: atMost(50) })
    for (const key of ['courierId', 'serviceId'] as const) {
      const id = options[key]
      if (id !== null && !(Number.isInteger(id) && id > 0)) context.addIssue({ code: 'custom', path: ['options', key], message: positiveInteger })
    }
  })

export const settingsSchema = z.object({
  cutoff: time,
  planningEnd: time,
  depot: z.string(),
  rotation: z.string(),
  bigParcels: amount,
  bigM3: amount,
  maxRouteKm: amount,
  maxDetourKm: amount,
  maxDetourBigKm: amount,
  costPerKm: amount,
  carriers: z.array(carrier).min(1, 'Adaugă cel puțin un transportator.'),
  company: z.object({
    name: z.string().trim().min(1, 'Completează denumirea firmei.').max(200, atMost(200)),
    // serverul scoate „RO” din față, apoi cere 2–10 cifre (sau 13, pentru persoane fizice)
    cui: z.string().refine((cui) => /^(|[0-9]{2,10}|[0-9]{13})$/.test(cui.trim().replace(/^ro/i, '').trim()), 'CUI-ul are doar cifre (fără RO).'),
    street: z.string().trim().max(100, atMost(100)),
    number: z.string().trim().max(20, atMost(20)),
    postalCode: z.string().trim().max(20, atMost(20)),
  }),
  smallByZone: z.record(z.string(), z.string()),
})

/** Ce ține formularul. */
export type SettingsForm = z.input<typeof settingsSchema>

/** Ce pleacă la salvare. */
export type SettingsValues = z.output<typeof settingsSchema>

export type CarrierForm = SettingsForm['carriers'][number]

export const blankOptions: CarrierForm['options'] = { location: '', courierId: null, serviceId: 1 }

/**
 * Formularul din setările primite, cu opțiunile Innoship gata de completat la fiecare transportator și cheia API
 * goală (neschimbată). Contractul are câmpurile documentului opționale, pentru că la salvare ce lipsește ia
 * valoarea implicită; răspunsul API-ului le are însă pe toate.
 */
export function draftOf(settings: SettingsDocument): SettingsForm {
  return { ...settings, carriers: settings.carriers!.map((carrier) => ({ ...carrier, options: carrier.options ?? blankOptions, apiKey: '' })) } as SettingsForm
}

/** Un câmp numeric gol e null, nu 0. */
export const amountOf = (value: unknown) => (value === '' || value === null ? null : Number(value))

/** Calea din formular a unei chei de eroare a API-ului: „carriers[0].name” → „carriers.0.name”. */
export const formPath = (key: string) => key.replace(/\[([^\]]*)\]/g, '.$1')

/** Mesajul erorii unui câmp. */
export const errorAt = (errors: FieldErrors<SettingsForm>, path: string) => (get(errors, path) as FieldError | undefined)?.message

/** Căile câmpurilor cu erori, în ordinea lor (fără eroarea formularului, `root`). */
export function errorPaths(errors: FieldErrors<SettingsForm>): string[] {
  const paths: string[] = []
  const walk = (node: object, prefix: string) => {
    for (const [key, value] of Object.entries(node)) {
      if (typeof value !== 'object' || value === null || (prefix === '' && key === 'root')) continue
      const path = prefix ? `${prefix}.${key}` : key
      if ('type' in value) paths.push(path)
      else walk(value, path)
    }
  }
  walk(errors, '')
  return paths
}

/** Atributele controlului unui câmp: id-ul și, cu eroare, marcajul ei și legătura cu mesajul. */
export function controlProps(path: string, errors: FieldErrors<SettingsForm>, className = 'form-control') {
  const error = errorAt(errors, path)
  return {
    id: `f-${path}`,
    className: error ? `${className} is-invalid` : className,
    'aria-invalid': error ? true : undefined,
    'aria-describedby': error ? `err-${path}` : undefined,
  }
}
