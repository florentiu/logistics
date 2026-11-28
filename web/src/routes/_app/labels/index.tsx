import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiParcelsSuspenseQueryOptions } from '../../../api/generated.ts'
import { LabelsPage } from '../../../labels/labels-page.tsx'
import { planQuery } from '../../../planning/plan-query.ts'
import { day, text } from '../../../ui/search.ts'

/** Din adresă: ziua livrării de pe foi (fără ea, mâine), coletul ales (codul lui) și cursa venită din Curse. */
const search = z.object({ date: day, parcel: text, trip: text })

// coletele din planul de azi și planul (culorile transportatorilor)
export const Route = createFileRoute('/_app/labels/')({
  validateSearch: search,
  loader: ({ context }) =>
    Promise.all([context.queryClient.ensureQueryData(getGetApiParcelsSuspenseQueryOptions()), context.queryClient.ensureQueryData(planQuery(undefined))]),
  component: LabelsPage,
})
