import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiProductsSuspenseQueryOptions } from '../../../api/generated.ts'
import { flag, pageNumber, text } from '../../../ui/search.ts'
import { ProductsPage } from '../../../warehouse/products-page.tsx'

/** Filtrele din adresă: căutarea (cod sau denumire), doar cele fără măsuri și pagina. */
const search = z.object({ q: text, missing: flag, page: pageNumber })

export const Route = createFileRoute('/_app/warehouse/products')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiProductsSuspenseQueryOptions(deps)),
  component: ProductsPage,
})
