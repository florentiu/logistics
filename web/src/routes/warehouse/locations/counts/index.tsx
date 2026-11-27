import { createFileRoute } from '@tanstack/react-router'
import { getGetApiCountsSuspenseQueryOptions } from '../../../../api/generated.ts'
import { CountsPage } from '../../../../warehouse/counts-page.tsx'

export const Route = createFileRoute('/warehouse/locations/counts/')({
  loader: ({ context }) => context.queryClient.ensureQueryData(getGetApiCountsSuspenseQueryOptions()),
  component: CountsPage,
})
