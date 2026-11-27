import { createFileRoute } from '@tanstack/react-router'
import { getApiHistory } from '../api/generated.ts'
import { goToLogin } from '../session.ts'
import { HistoryPage } from '../history/history-page.tsx'

/** Filtrele din adresă: ziua (yyyy-MM-dd; fără ea, azi), referința, tipul acțiunii și pagina. */
export type HistorySearch = { date?: string; q?: string; action?: string; page?: number }

const text = (value: unknown) => (typeof value === 'string' && value.length > 0 ? value : undefined)

// o zi care există, scrisă yyyy-MM-dd; alta (de pildă 2026-02-30) e ca lipsă: azi
function day(value: unknown) {
  if (typeof value !== 'string' || !/^\d{4}-\d{2}-\d{2}$/.test(value)) return undefined
  const [year, month, date] = value.split('-').map(Number)
  const parsed = new Date(Date.UTC(year, month - 1, date))
  return parsed.getUTCFullYear() === year && parsed.getUTCMonth() === month - 1 && parsed.getUTCDate() === date ? value : undefined
}

export const Route = createFileRoute('/history')({
  validateSearch: (search: Record<string, unknown>): HistorySearch => ({
    date: day(search.date),
    q: text(search.q),
    action: text(search.action),
    page: Number.isInteger(search.page) && Number(search.page) > 1 ? Number(search.page) : undefined,
  }),
  loaderDeps: ({ search }) => search,
  loader: async ({ deps }) => {
    const response = await getApiHistory(deps)
    if (response.status === 200) return response.data
    if (response.status === 401) goToLogin()
    throw new Error('GET /api/history: răspuns neașteptat')
  },
  component: HistoryPage,
})
