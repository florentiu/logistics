import { z } from 'zod'
import type { RackRowEntry } from '../api/generated.ts'
import { count } from '../ui/format.ts'

// Locațiile: cum se descrie un rând pe hartă și etichetele de tipărit, pe formate și pagini.

/** „Polițe · 3 coloane · 3 niveluri”: felul rândului (fără paleți, cel obișnuit), coloanele sau locurile, nivelurile. */
export function rowSummary(row: RackRowEntry) {
  const floor = row.type === 'floor' // la stivuirea la sol, o coloană e un loc
  const total = row.columns.length
  const columns = floor ? (total === 1 ? 'un loc' : count(total, 'loc', 'locuri')) : total === 1 ? 'o coloană' : count(total, 'coloană', 'coloane')
  const levels = row.levels.length === 1 ? 'un nivel' : count(row.levels.length, 'nivel', 'niveluri')
  const text = [row.type && row.type !== 'pallet' ? row.typeTitle : null, columns, levels].filter(Boolean).join(' · ')
  return text.charAt(0).toUpperCase() + text.slice(1)
}

/** Formatul etichetelor: A4 (24 pe foaie, 70 × 37 mm, pentru grinzi), rolă (100 × 50 mm) sau plăcuțele rândurilor. */
export type LabelFormat = 'a4' | 'roll' | 'rows'

/** Formatul din adresă (?format=roll, ?format=rows); A4, cel obișnuit, e ca lipsă. */
export const labelFormat = z.enum(['roll', 'rows']).optional().catch(undefined)

/** Câte etichete încap pe o foaie A4 (3 coloane × 8 rânduri). */
const PER_SHEET = 24

/** Paginile de tipărit: câte 24 pe o foaie A4, câte una pe rolă. */
export function labelPages<T>(labels: T[], format: Exclude<LabelFormat, 'rows'>): T[][] {
  const size = format === 'a4' ? PER_SHEET : 1
  return Array.from({ length: Math.ceil(labels.length / size) }, (_, page) => labels.slice(page * size, (page + 1) * size))
}

/** „24 de etichete”, „o plăcuță de rând”. */
export function labelsTitle(total: number, format: LabelFormat) {
  return format === 'rows'
    ? total === 1 ? 'o plăcuță de rând' : count(total, 'plăcuță de rând', 'plăcuțe de rând')
    : total === 1 ? 'o etichetă' : count(total, 'etichetă', 'etichete')
}
