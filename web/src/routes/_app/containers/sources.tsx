import { createFileRoute } from '@tanstack/react-router'
import { getGetApiContainersSourcesSuspenseQueryOptions } from '../../../api/generated.ts'
import { SourcesPage } from '../../../containers/sources-page.tsx'

export const Route = createFileRoute('/_app/containers/sources')({
  loader: ({ context }) => context.queryClient.ensureQueryData(getGetApiContainersSourcesSuspenseQueryOptions()),
  component: SourcesPage,
})
