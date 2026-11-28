import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiContainersSuspenseQueryOptions } from '../../../api/generated.ts'
import { ContainersPage } from '../../../containers/containers-page.tsx'
import { pageNumber } from '../../../ui/search.ts'

/** Din adresă: pagina. */
const search = z.object({ page: pageNumber })

export const Route = createFileRoute('/_app/containers/')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiContainersSuspenseQueryOptions(deps)),
  component: ContainersPage,
})
