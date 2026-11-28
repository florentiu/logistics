import { z } from 'zod'

// Filtrele din adresa unei liste: câmpurile schemei zod a rutei (validateSearch). Ce nu e bun e ca lipsă, nu o
// eroare: o adresă veche sau scrisă de mână arată tot lista.

const orMissing = <T extends z.ZodType>(schema: T) => schema.optional().catch(undefined)

/** O zi din calendar, scrisă yyyy-MM-dd: 2026-02-30 nu există. */
export function isDay(value: string) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return false
  const [year, month, date] = value.split('-').map(Number) as [number, number, number]
  const parsed = new Date(Date.UTC(year, month - 1, date))
  return parsed.getUTCFullYear() === year && parsed.getUTCMonth() === month - 1 && parsed.getUTCDate() === date
}

/** Un text nevid. */
export const text = orMissing(z.string().min(1))

/** O zi care există, scrisă yyyy-MM-dd; alta e ca lipsă: azi. */
export const day = orMissing(z.string().refine(isDay))

/** O cale din aplicație („/history?date=…”), nu o adresă („//alt-site”, „https://…”). */
export const appPath = orMissing(z.string().regex(/^\/(?![/\\])/))

/** Pagina, de la a doua încolo; prima e ca lipsă. */
export const pageNumber = orMissing(z.number().int().gt(1))

/** Un număr întreg (câte rânduri pe pagină). */
export const integer = orMissing(z.number().int())

/** Un comutator pornit; oprit e ca lipsă. */
export const flag = orMissing(z.literal(true))
