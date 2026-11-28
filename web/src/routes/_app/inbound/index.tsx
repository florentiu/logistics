import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiArrivalsSuspenseQueryOptions } from '../../../api/generated.ts'
import { ArrivalsPage } from '../../../inbound/arrivals-page.tsx'
import { day, pageNumber, text } from '../../../ui/search.ts'

/** Filtrele din adresă: ziua (yyyy-MM-dd; fără ea, azi), starea, căutarea (aviz, furnizor sau număr auto) și pagina. */
const search = z.object({ date: day, status: text, q: text, page: pageNumber })

export const Route = createFileRoute('/_app/inbound/')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiArrivalsSuspenseQueryOptions(deps)),
  component: ArrivalsPage,
})
