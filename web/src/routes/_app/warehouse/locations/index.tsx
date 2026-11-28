import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiWarehouseLocationsSuspenseQueryOptions } from '../../../../api/generated.ts'
import { text } from '../../../../ui/search.ts'
import { LocationsPage } from '../../../../warehouse/locations-page.tsx'

/** Căutarea din adresă: codul raftului sau produsul. */
const search = z.object({ q: text })

export const Route = createFileRoute('/_app/warehouse/locations/')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiWarehouseLocationsSuspenseQueryOptions(deps)),
  component: LocationsPage,
})
