import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiLoadsSuspenseQueryOptions } from '../../../../api/generated.ts'
import { day, text } from '../../../../ui/search.ts'
import { LoadingPage } from '../../../../warehouse/loading-page.tsx'

/** Din adresă: ziua planului (fără ea, cel care se încarcă acum) și încărcătura aleasă pe ecran îngust. */
const search = z.object({ date: day, load: text })

export const Route = createFileRoute('/_app/warehouse/loading/')({
  validateSearch: search,
  loaderDeps: ({ search }) => ({ date: search.date }),
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiLoadsSuspenseQueryOptions(deps)),
  component: LoadingPage,
})
