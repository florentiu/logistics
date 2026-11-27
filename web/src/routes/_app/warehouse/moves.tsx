import { createFileRoute } from '@tanstack/react-router'
import { getGetApiWarehouseMovesSuspenseQueryOptions } from '../../../api/generated.ts'
import { day, pageNumber, text } from '../../../ui/search.ts'
import { MovesPage } from '../../../warehouse/moves-page.tsx'

/** Filtrele din adresă: ziua (yyyy-MM-dd; fără ea, azi), căutarea, tipul mișcării și pagina. */
export type MovesSearch = { date?: string; q?: string; kind?: string; page?: number }

export const Route = createFileRoute('/_app/warehouse/moves')({
  validateSearch: (search: Record<string, unknown>): MovesSearch => ({
    date: day(search.date),
    q: text(search.q),
    kind: text(search.kind),
    page: pageNumber(search.page),
  }),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiWarehouseMovesSuspenseQueryOptions(deps)),
  component: MovesPage,
})
