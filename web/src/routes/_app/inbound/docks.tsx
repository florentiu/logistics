import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiArrivalsDocksSuspenseQueryOptions } from '../../../api/generated.ts'
import { DocksPage } from '../../../inbound/docks-page.tsx'
import { day } from '../../../ui/search.ts'

/** Ziua din adresă (yyyy-MM-dd; fără ea, azi). */
const search = z.object({ date: day })

export const Route = createFileRoute('/_app/inbound/docks')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiArrivalsDocksSuspenseQueryOptions(deps)),
  component: DocksPage,
})
