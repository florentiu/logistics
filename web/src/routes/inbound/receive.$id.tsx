import { createFileRoute, notFound } from '@tanstack/react-router'
import { getGetApiArrivalsIdSuspenseQueryOptions } from '../../api/generated.ts'
import { ApiError } from '../../api/http.ts'
import { ReceivePage } from '../../inbound/receive-page.tsx'

// Recepția unei sosiri; o sosire care nu există (sau un id care nu e număr) e „pagina nu există”.
export const Route = createFileRoute('/inbound/receive/$id')({
  params: {
    parse: ({ id }) => ({ id: Number(id) }),
    stringify: ({ id }) => ({ id: String(id) }),
  },
  loader: async ({ context, params }) => {
    if (!Number.isInteger(params.id) || params.id < 1) throw notFound()
    try {
      return await context.queryClient.ensureQueryData(getGetApiArrivalsIdSuspenseQueryOptions(params.id))
    } catch (error) {
      if (error instanceof ApiError && error.status === 404) throw notFound()
      throw error
    }
  },
  component: ReceivePage,
})
