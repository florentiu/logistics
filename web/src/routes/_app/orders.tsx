import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiOrdersDaySuspenseQueryOptions } from '../../api/generated.ts'
import { OrdersPage } from '../../orders/orders-page.tsx'
import { day, integer, pageNumber, text } from '../../ui/search.ts'

/** Filtrele din adresă: ziua (fără ea, azi), căutarea, zona, transportul, câte pe pagină și pagina. */
const search = z.object({ date: day, q: text, zone: text, method: text, perPage: integer, page: pageNumber })

export const Route = createFileRoute('/_app/orders')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiOrdersDaySuspenseQueryOptions(deps)),
  component: OrdersPage,
})
