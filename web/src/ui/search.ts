// Filtrele din adresa unei liste (validateSearch): ce nu e bun e ca lipsă.

/** Un text nevid. */
export const text = (value: unknown) => (typeof value === 'string' && value.length > 0 ? value : undefined)

/** O zi care există, scrisă yyyy-MM-dd; alta (de pildă 2026-02-30) e ca lipsă: azi. */
export function day(value: unknown) {
  if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return undefined
  const [year, month, date] = value.split('-').map(Number)
  const parsed = new Date(Date.UTC(year, month - 1, date))
  return parsed.getUTCFullYear() === year && parsed.getUTCMonth() === month - 1 && parsed.getUTCDate() === date ? value : undefined
}

/** O cale din aplicație („/history?date=…”), nu o adresă („//alt-site”, „https://…”). */
export const appPath = (value: unknown) => (typeof value === 'string' && /^\/(?![/\\])/.test(value) ? value : undefined)

/** Pagina, de la a doua încolo; prima e ca lipsă. */
export const pageNumber = (value: unknown) => (Number.isInteger(value) && Number(value) > 1 ? Number(value) : undefined)
