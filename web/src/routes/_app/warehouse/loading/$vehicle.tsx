import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiLoadsVehiclesVehicleSuspenseQueryOptions } from '../../../../api/generated.ts'
import { existing } from '../../../../errors/found.ts'
import { day } from '../../../../ui/search.ts'
import { Load3dPage } from '../../../../warehouse/load-3d-page.tsx'

/** Din adresă: ziua planului (fără ea, cel care se încarcă acum). */
const search = z.object({ date: day })

// încărcarea mașinii în planul zilei; „pagina nu există” pentru o mașină care nu e nici în flotă, nici în plan
export const Route = createFileRoute('/_app/warehouse/loading/$vehicle')({
  validateSearch: search,
  loaderDeps: ({ search }) => ({ date: search.date }),
  loader: ({ context, params, deps }) =>
    existing(() => context.queryClient.ensureQueryData(getGetApiLoadsVehiclesVehicleSuspenseQueryOptions(params.vehicle, { date: deps.date }))),
  component: Load3dPage,
})
