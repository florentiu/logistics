import { createFileRoute } from '@tanstack/react-router'
import { getApiWarehouseMoves } from '../../api/generated.ts'
import { goToLogin } from '../../session.ts'
import { day, pageNumber, text } from '../../ui/search.ts'
import { MovesPage } from '../../warehouse/moves-page.tsx'

/** Filtrele din adresă: ziua (yyyy-MM-dd; fără ea, azi), căutarea, tipul mișcării și pagina. */
export type MovesSearch = { date?: string; q?: string; kind?: string; page?: number }

export const Route = createFileRoute('/warehouse/moves')({
  validateSearch: (search: Record<string, unknown>): MovesSearch => ({
    date: day(search.date),
    q: text(search.q),
    kind: text(search.kind),
    page: pageNumber(search.page),
  }),
  loaderDeps: ({ search }) => search,
  loader: async ({ deps }) => {
    const response = await getApiWarehouseMoves(deps)
    if (response.status === 200) return response.data
    if (response.status === 401) goToLogin()
    throw new Error('GET /api/warehouse/moves: răspuns neașteptat')
  },
  component: MovesPage,
})
