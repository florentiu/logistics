import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiLoadPlansSpacesSuspenseQueryOptions, getGetApiLoadPlansSuspenseQueryOptions } from '../../../api/generated.ts'
import { LoadPlansPage } from '../../../load-plans/load-plans-page.tsx'
import { pageNumber } from '../../../ui/search.ts'

/** Din adresă: pagina. */
const search = z.object({ page: pageNumber })

// simulările și spațiile standard (pentru una nouă)
export const Route = createFileRoute('/_app/load-plans/')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) =>
    Promise.all([
      context.queryClient.ensureQueryData(getGetApiLoadPlansSuspenseQueryOptions(deps)),
      context.queryClient.ensureQueryData(getGetApiLoadPlansSpacesSuspenseQueryOptions()),
    ]),
  component: LoadPlansPage,
})
