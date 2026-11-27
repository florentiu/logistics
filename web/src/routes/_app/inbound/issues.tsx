import { createFileRoute } from '@tanstack/react-router'
import { getGetApiArrivalsIssuesSuspenseQueryOptions } from '../../../api/generated.ts'
import { IssuesPage } from '../../../inbound/issues-page.tsx'
import { pageNumber, text } from '../../../ui/search.ts'

/** Căutarea din adresă (aviz, furnizor sau produs) și pagina. */
export type IssuesSearch = { q?: string; page?: number }

export const Route = createFileRoute('/_app/inbound/issues')({
  validateSearch: (search: Record<string, unknown>): IssuesSearch => ({ q: text(search.q), page: pageNumber(search.page) }),
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps }) => context.queryClient.ensureQueryData(getGetApiArrivalsIssuesSuspenseQueryOptions(deps)),
  component: IssuesPage,
})
