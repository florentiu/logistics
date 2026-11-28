import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { planQuery } from '../../planning/plan-query.ts'
import { PlanningPage } from '../../planning/planning-page.tsx'
import { day } from '../../ui/search.ts'

/** Din adresă: ziua planului (fără ea, azi: planul în lucru). */
const search = z.object({ date: day })

export const Route = createFileRoute('/_app/planning')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(planQuery(deps.date)),
  component: PlanningPage,
})
