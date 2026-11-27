import { createFileRoute } from '@tanstack/react-router'
import { getApiHistory } from '../api/generated.ts'
import { goToLogin } from '../session.ts'
import { HistoryPage } from '../history/history-page.tsx'
import { day, pageNumber, text } from '../ui/search.ts'

/** Filtrele din adresă: ziua (yyyy-MM-dd; fără ea, azi), referința, tipul acțiunii și pagina. */
export type HistorySearch = { date?: string; q?: string; action?: string; page?: number }

export const Route = createFileRoute('/history')({
  validateSearch: (search: Record<string, unknown>): HistorySearch => ({
    date: day(search.date),
    q: text(search.q),
    action: text(search.action),
    page: pageNumber(search.page),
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
