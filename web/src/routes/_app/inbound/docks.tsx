import { createFileRoute } from '@tanstack/react-router'
import { getGetApiArrivalsDocksSuspenseQueryOptions } from '../../../api/generated.ts'
import { DocksPage } from '../../../inbound/docks-page.tsx'
import { day } from '../../../ui/search.ts'

/** Ziua din adresă (yyyy-MM-dd; fără ea, azi). */
export type DocksSearch = { date?: string }

export const Route = createFileRoute('/_app/inbound/docks')({
  validateSearch: (search: Record<string, unknown>): DocksSearch => ({ date: day(search.date) }),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiArrivalsDocksSuspenseQueryOptions(deps)),
  component: DocksPage,
})
