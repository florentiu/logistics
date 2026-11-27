import { createFileRoute } from '@tanstack/react-router'
import { getGetApiPicksSuspenseQueryOptions } from '../../api/generated.ts'
import { PickingPage } from '../../warehouse/picking-page.tsx'

export const Route = createFileRoute('/warehouse/picking')({
  loader: ({ context }) => context.queryClient.ensureQueryData(getGetApiPicksSuspenseQueryOptions()),
  component: PickingPage,
})
