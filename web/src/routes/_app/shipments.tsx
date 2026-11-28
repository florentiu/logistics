import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiShipmentsSuspenseQueryOptions } from '../../api/generated.ts'
import { ShipmentsPage } from '../../shipping/shipments-page.tsx'
import { pageNumber, text } from '../../ui/search.ts'

/** Filtrele din adresă: starea, căutarea (comandă, client sau AWB), transportatorul și pagina. */
const search = z.object({ status: text, q: text, carrier: text, page: pageNumber })

export const Route = createFileRoute('/_app/shipments')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiShipmentsSuspenseQueryOptions(deps)),
  component: ShipmentsPage,
})
