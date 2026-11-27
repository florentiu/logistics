import { createFileRoute } from '@tanstack/react-router'
import { getGetApiStockSuspenseQueryOptions } from '../../../api/generated.ts'
import { pageNumber, text } from '../../../ui/search.ts'
import { StockPage } from '../../../warehouse/stock-page.tsx'

/** Căutarea din adresă (cod, produs sau raft) și pagina. */
export type StockSearch = { q?: string; page?: number }

export const Route = createFileRoute('/_app/warehouse/')({
  validateSearch: (search: Record<string, unknown>): StockSearch => ({ q: text(search.q), page: pageNumber(search.page) }),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiStockSuspenseQueryOptions(deps)),
  component: StockPage,
})
