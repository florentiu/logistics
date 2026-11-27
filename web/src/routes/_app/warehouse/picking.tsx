import { createFileRoute } from '@tanstack/react-router'
import { getGetApiPicksSuspenseQueryOptions } from '../../../api/generated.ts'
import { PickingPage } from '../../../warehouse/picking-page.tsx'

export const Route = createFileRoute('/_app/warehouse/picking')({
  loader: ({ context }) => context.queryClient.ensureQueryData(getGetApiPicksSuspenseQueryOptions()),
  component: PickingPage,
})
