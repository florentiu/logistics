// Numerele, orele și numărătorile, pe românește și pe ora României.

const number = new Intl.NumberFormat('ro-RO', { maximumFractionDigits: 3 })

/** „1.250,5” */
export const formatNumber = (value: number) => number.format(value)

/** Cu un număr fix de zecimale: „12,5”. */
export const formatDecimal = (value: number, digits: number) =>
  new Intl.NumberFormat('ro-RO', { minimumFractionDigits: digits, maximumFractionDigits: digits }).format(value)

/** „1 mișcare”, „3 mișcări”, „20 de mișcări”: cu „de” de la 20, dar nu când se termină în 01–19 („101 mișcări”). */
export function count(total: number, one: string, many: string) {
  return `${number.format(total)} ${countWord(total, one, many)}`
}

/** Ce urmează după număr în `count`: „mișcare”, „mișcări”, „de mișcări” (când numărul se scrie separat). */
export function countWord(total: number, one: string, many: string) {
  if (total === 1) return one
  const rest = total % 100
  return `${total >= 20 && (rest === 0 || rest >= 20) ? 'de ' : ''}${many}`
}

/** Ora unui moment, pe ora României: „14:05”, sau cu secundele, „14:05:30”. */
export const timeOf = (moment: string, seconds = false) =>
  new Intl.DateTimeFormat('ro-RO', {
    timeZone: 'Europe/Bucharest',
    hour: '2-digit',
    minute: '2-digit',
    ...(seconds ? { second: '2-digit' } : {}),
    hourCycle: 'h23',
  }).format(new Date(moment))

/** O zi scrisă yyyy-MM-dd (o dată fără oră, de pildă o expirare), pe românește: „01.12.2026”. */
export const dayOf = (day: string) => day.split('-').reverse().join('.')

const romanianDay = new Intl.DateTimeFormat('ro-RO', { year: 'numeric', month: '2-digit', day: '2-digit', timeZone: 'Europe/Bucharest' })

/** Ziua de azi în România, „yyyy-MM-dd”, oricare ar fi ora calculatorului. */
export function today() {
  const { year, month, day } = Object.fromEntries(romanianDay.formatToParts(new Date()).map(({ type, value }) => [type, value]))
  return `${year}-${month}-${day}`
}

/** Ziua de mâine în România, „yyyy-MM-dd”. */
export function tomorrow() {
  const date = new Date(`${today()}T00:00:00Z`)
  date.setUTCDate(date.getUTCDate() + 1)
  return date.toISOString().slice(0, 10)
}

/** Ziua și ora unui moment, pe ora României: „18.11 17:00”, sau cu anul, „18.11.2026 17:00”. */
export function dayTimeOf(moment: string, year = false) {
  const day = new Intl.DateTimeFormat('ro-RO', { timeZone: 'Europe/Bucharest', day: '2-digit', month: '2-digit', ...(year ? { year: 'numeric' } : {}) })
  return `${day.format(new Date(moment))} ${timeOf(moment)}`
}

/** Rândurile paginii din tot ce s-a găsit: „51–55 · ”, doar când sunt mai multe pagini. */
export function rangeOf(page: number, perPage: number, found: number) {
  if (found <= perPage) return ''
  return `${number.format((page - 1) * perPage + 1)}–${number.format(Math.min(page * perPage, found))} · `
}
