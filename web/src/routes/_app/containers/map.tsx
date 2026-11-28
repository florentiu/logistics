import { createFileRoute } from '@tanstack/react-router'
import { getGetApiContainersMapSuspenseQueryOptions } from '../../../api/generated.ts'
import { ContainersMapPage } from '../../../containers/containers-map-page.tsx'

export const Route = createFileRoute('/_app/containers/map')({
  loader: ({ context }) => context.queryClient.ensureQueryData(getGetApiContainersMapSuspenseQueryOptions()),
  component: ContainersMapPage,
})
