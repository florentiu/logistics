import { createFileRoute } from '@tanstack/react-router'
import { getGetApiArrivalsSuspenseQueryOptions } from '../../../api/generated.ts'
import { ArrivalsPage } from '../../../inbound/arrivals-page.tsx'
import { day, pageNumber, text } from '../../../ui/search.ts'

/** Filtrele din adresă: ziua (yyyy-MM-dd; fără ea, azi), starea, căutarea (aviz, furnizor sau număr auto) și pagina. */
export type ArrivalsSearch = { date?: string; status?: string; q?: string; page?: number }

export const Route = createFileRoute('/_app/inbound/')({
  validateSearch: (search: Record<string, unknown>): ArrivalsSearch => ({
    date: day(search.date),
    status: text(search.status),
    q: text(search.q),
    page: pageNumber(search.page),
  }),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiArrivalsSuspenseQueryOptions(deps)),
  component: ArrivalsPage,
})
