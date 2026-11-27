import { createFileRoute } from '@tanstack/react-router'
import { getGetApiArrivalsIdSuspenseQueryOptions } from '../../../api/generated.ts'
import { found } from '../../../errors/found.ts'
import { ReceivePage } from '../../../inbound/receive-page.tsx'

export const Route = createFileRoute('/_app/inbound/receive/$id')({
  params: {
    parse: ({ id }) => ({ id: Number(id) }),
    stringify: ({ id }) => ({ id: String(id) }),
  },
  loader: ({ context, params }) => found(params.id, () => context.queryClient.ensureQueryData(getGetApiArrivalsIdSuspenseQueryOptions(params.id))),
  component: ReceivePage,
})
