import { createFileRoute } from '@tanstack/react-router'
import { getGetApiShipmentsSuspenseQueryOptions } from '../../api/generated.ts'
import { ShipmentsPage } from '../../shipping/shipments-page.tsx'
import { pageNumber, text } from '../../ui/search.ts'

/** Filtrele din adresă: starea, căutarea (comandă, client sau AWB), transportatorul și pagina. */
export type ShipmentsSearch = { status?: string; q?: string; carrier?: string; page?: number }

export const Route = createFileRoute('/_app/shipments')({
  validateSearch: (search: Record<string, unknown>): ShipmentsSearch => ({
    status: text(search.status),
    q: text(search.q),
    carrier: text(search.carrier),
    page: pageNumber(search.page),
  }),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiShipmentsSuspenseQueryOptions(deps)),
  component: ShipmentsPage,
})
