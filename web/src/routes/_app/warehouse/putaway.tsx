import { createFileRoute } from '@tanstack/react-router'
import { getGetApiStockPutawaySuspenseQueryOptions } from '../../../api/generated.ts'
import { pageNumber, text } from '../../../ui/search.ts'
import { PutawayPage } from '../../../warehouse/putaway-page.tsx'

/** Căutarea din adresă (cod sau denumire) și pagina. */
export type PutawaySearch = { q?: string; page?: number }

export const Route = createFileRoute('/_app/warehouse/putaway')({
  validateSearch: (search: Record<string, unknown>): PutawaySearch => ({ q: text(search.q), page: pageNumber(search.page) }),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiStockPutawaySuspenseQueryOptions(deps)),
  component: PutawayPage,
})
