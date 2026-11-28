import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiWarehouseMovesSuspenseQueryOptions } from '../../../api/generated.ts'
import { day, pageNumber, text } from '../../../ui/search.ts'
import { MovesPage } from '../../../warehouse/moves-page.tsx'

/** Filtrele din adresă: ziua (yyyy-MM-dd; fără ea, azi), căutarea, tipul mișcării și pagina. */
const search = z.object({ date: day, q: text, kind: text, page: pageNumber })

export const Route = createFileRoute('/_app/warehouse/moves')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiWarehouseMovesSuspenseQueryOptions(deps)),
  component: MovesPage,
})
