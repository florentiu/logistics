import { createFileRoute } from '@tanstack/react-router'
import { getGetApiDashboardQueryOptions } from '../../api/generated.ts'
import { DashboardPage } from '../../planning/dashboard/dashboard-page.tsx'

export const Route = createFileRoute('/_app/')({
  loader: ({ context }) => context.queryClient.ensureQueryData(getGetApiDashboardQueryOptions()),
  component: Home,
})

function Home() {
  return <DashboardPage layout={Route.useLoaderData()} />
}
