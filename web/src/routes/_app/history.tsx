import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiHistorySuspenseQueryOptions } from '../../api/generated.ts'
import { HistoryPage } from '../../history/history-page.tsx'
import { day, pageNumber, text } from '../../ui/search.ts'

/** Filtrele din adresă: ziua (yyyy-MM-dd; fără ea, azi), referința, tipul acțiunii și pagina. */
const search = z.object({ date: day, q: text, action: text, page: pageNumber })

export const Route = createFileRoute('/_app/history')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiHistorySuspenseQueryOptions(deps)),
  component: HistoryPage,
})
