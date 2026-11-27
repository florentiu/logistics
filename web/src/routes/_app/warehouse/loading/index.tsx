import { createFileRoute } from '@tanstack/react-router'
import { getGetApiLoadsSuspenseQueryOptions } from '../../../../api/generated.ts'
import { day, text } from '../../../../ui/search.ts'
import { LoadingPage } from '../../../../warehouse/loading-page.tsx'

/** Din adresă: ziua planului (fără ea, cel care se încarcă acum) și încărcătura aleasă pe ecran îngust. */
export type LoadingSearch = { date?: string; load?: string }

export const Route = createFileRoute('/_app/warehouse/loading/')({
  validateSearch: (search: Record<string, unknown>): LoadingSearch => ({ date: day(search.date), load: text(search.load) }),
  loaderDeps: ({ search }) => ({ date: search.date }),
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiLoadsSuspenseQueryOptions(deps)),
  component: LoadingPage,
})
