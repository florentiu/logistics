import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiStockPutawaySuspenseQueryOptions } from '../../../api/generated.ts'
import { pageNumber, text } from '../../../ui/search.ts'
import { PutawayPage } from '../../../warehouse/putaway-page.tsx'

/** Căutarea din adresă (cod sau denumire) și pagina. */
const search = z.object({ q: text, page: pageNumber })

export const Route = createFileRoute('/_app/warehouse/putaway')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiStockPutawaySuspenseQueryOptions(deps)),
  component: PutawayPage,
})
