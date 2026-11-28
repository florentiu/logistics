import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { planQuery } from '../../planning/plan-query.ts'
import { TripsPage } from '../../planning/trips-page.tsx'
import { day, text } from '../../ui/search.ts'

/** Din adresă: ziua planului (fără ea, azi) și mașina aleasă. */
const search = z.object({ date: day, v: text })

export const Route = createFileRoute('/_app/trips')({
  validateSearch: search,
  loaderDeps: ({ search }) => ({ date: search.date }),
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(planQuery(deps.date)),
  component: TripsPage,
})
