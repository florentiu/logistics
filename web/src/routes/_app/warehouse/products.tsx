import { createFileRoute } from '@tanstack/react-router'
import { getGetApiProductsSuspenseQueryOptions } from '../../../api/generated.ts'
import { pageNumber, text } from '../../../ui/search.ts'
import { ProductsPage } from '../../../warehouse/products-page.tsx'

/** Filtrele din adresă: căutarea (cod sau denumire), doar cele fără măsuri și pagina. */
export type ProductsSearch = { q?: string; missing?: boolean; page?: number }

export const Route = createFileRoute('/_app/warehouse/products')({
  validateSearch: (search: Record<string, unknown>): ProductsSearch => ({
    q: text(search.q),
    missing: search.missing === true ? true : undefined,
    page: pageNumber(search.page),
  }),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiProductsSuspenseQueryOptions(deps)),
  component: ProductsPage,
})
