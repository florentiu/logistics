import { createFileRoute } from '@tanstack/react-router'
import { getApiOrdersDay } from '../api/generated.ts'
import { OrdersPage } from '../orders/orders-page.tsx'
import { goToLogin } from '../session.ts'
import { day, pageNumber, text } from '../ui/search.ts'

/** Filtrele din adresă: ziua (fără ea, azi), căutarea, zona, transportul, câte pe pagină și pagina. */
export type OrdersSearch = { date?: string; q?: string; zone?: string; method?: string; perPage?: number; page?: number }

export const Route = createFileRoute('/orders')({
  validateSearch: (search: Record<string, unknown>): OrdersSearch => ({
    date: day(search.date),
    q: text(search.q),
    zone: text(search.zone),
    method: text(search.method),
    perPage: Number.isInteger(search.perPage) ? Number(search.perPage) : undefined,
    page: pageNumber(search.page),
  }),
  loaderDeps: ({ search }) => search,
  loader: async ({ deps }) => {
    const response = await getApiOrdersDay(deps)
    if (response.status === 200) return response.data
    if (response.status === 401) goToLogin()
    throw new Error('GET /api/orders/day: răspuns neașteptat')
  },
  component: OrdersPage,
})
