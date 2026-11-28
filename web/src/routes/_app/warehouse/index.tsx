import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiStockSuspenseQueryOptions } from '../../../api/generated.ts'
import { pageNumber, text } from '../../../ui/search.ts'
import { StockPage } from '../../../warehouse/stock-page.tsx'

/** Căutarea din adresă (cod, produs sau raft) și pagina. */
const search = z.object({ q: text, page: pageNumber })

export const Route = createFileRoute('/_app/warehouse/')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiStockSuspenseQueryOptions(deps)),
  component: StockPage,
})
