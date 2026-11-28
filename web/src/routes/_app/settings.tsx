import { createFileRoute } from '@tanstack/react-router'
import { getGetApiSettingsSuspenseQueryOptions } from '../../api/generated.ts'
import { SettingsPage } from '../../settings/settings-page.tsx'

export const Route = createFileRoute('/_app/settings')({
  loader: ({ context }) => context.queryClient.ensureQueryData(getGetApiSettingsSuspenseQueryOptions()),
  component: SettingsPage,
})
