import { createFileRoute } from '@tanstack/react-router'
import { getGetApiHistorySuspenseQueryOptions } from '../../api/generated.ts'
import { HistoryPage } from '../../history/history-page.tsx'
import { day, pageNumber, text } from '../../ui/search.ts'

/** Filtrele din adresă: ziua (yyyy-MM-dd; fără ea, azi), referința, tipul acțiunii și pagina. */
export type HistorySearch = { date?: string; q?: string; action?: string; page?: number }

export const Route = createFileRoute('/_app/history')({
  validateSearch: (search: Record<string, unknown>): HistorySearch => ({
    date: day(search.date),
    q: text(search.q),
    action: text(search.action),
    page: pageNumber(search.page),
  }),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiHistorySuspenseQueryOptions(deps)),
  component: HistoryPage,
})
