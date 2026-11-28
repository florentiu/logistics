import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiArrivalsIssuesSuspenseQueryOptions } from '../../../api/generated.ts'
import { IssuesPage } from '../../../inbound/issues-page.tsx'
import { pageNumber, text } from '../../../ui/search.ts'

/** Căutarea din adresă (aviz, furnizor sau produs) și pagina. */
const search = z.object({ q: text, page: pageNumber })

export const Route = createFileRoute('/_app/inbound/issues')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiArrivalsIssuesSuspenseQueryOptions(deps)),
  component: IssuesPage,
})
