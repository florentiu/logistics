import { createFileRoute } from '@tanstack/react-router'
import { Suspense, lazy } from 'react'
import { z } from 'zod'
import { getGetApiWarehouseLocationsSuspenseQueryOptions, getGetApiWarehouseSceneSuspenseQueryOptions } from '../../../../api/generated.ts'
import { text } from '../../../../ui/search.ts'
import { LocationsPage } from '../../../../warehouse/locations-page.tsx'

// desenul 3D (three.js și scena depozitului) se încarcă doar în vederea 3D: harta nu are nevoie de el
const Locations3dPage = lazy(() => import('../../../../warehouse/locations-3d-page.tsx').then(({ Locations3dPage }) => ({ default: Locations3dPage })))

/** Din adresă: căutarea (codul raftului sau produsul) și vederea (?view=3d: desenul; altfel harta). */
const search = z.object({ q: text, view: z.literal('3d').optional().catch(undefined) })

export const Route = createFileRoute('/_app/warehouse/locations/')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps: { q, view } }) =>
    view === '3d'
      ? context.queryClient.ensureQueryData(getGetApiWarehouseSceneSuspenseQueryOptions({ q }))
      : context.queryClient.ensureQueryData(getGetApiWarehouseLocationsSuspenseQueryOptions({ q })),
  component: Locations,
})

function Locations() {
  if (Route.useSearch().view !== '3d') return <LocationsPage />
  return (
    <Suspense
      fallback={
        <p className="locations-3d-message" role="status">
          Se pregătește vederea 3D…
        </p>
      }
    >
      <Locations3dPage />
    </Suspense>
  )
}
