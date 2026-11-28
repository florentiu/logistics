import { z } from 'zod'
import { day } from '../ui/search.ts'

// Foile de tipărit: A6 (o foaie pe pagină) sau A4 (patru foi A6 pe o pagină).

export type SheetFormat = 'a6' | 'a4'

/** Formatul din adresă (?format=a4); A6, cel obișnuit, e ca lipsă. */
export const format = z.literal('a4').optional().catch(undefined)

/** Din adresa paginilor de foi: ziua livrării (fără ea, mâine, ca pe server) și formatul. */
export const sheetsSearch = z.object({ date: day, format })

/** Paginile de tipărit: câte o foaie (A6) sau câte patru (A4). */
export function pagesOf<T>(sheets: T[], format: SheetFormat): T[][] {
  const size = format === 'a4' ? 4 : 1
  return Array.from({ length: Math.ceil(sheets.length / size) }, (_, page) => sheets.slice(page * size, (page + 1) * size))
}
