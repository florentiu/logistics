import { createFileRoute } from '@tanstack/react-router'
import { getGetApiCountsIdSuspenseQueryOptions } from '../../../../../api/generated.ts'
import { found } from '../../../../../errors/found.ts'
import { CountSheetPage } from '../../../../../warehouse/count-sheet-page.tsx'

export const Route = createFileRoute('/_app/warehouse/locations/counts/$id')({
  params: {
    parse: ({ id }) => ({ id: Number(id) }),
    stringify: ({ id }) => ({ id: String(id) }),
  },
  loader: ({ context, params }) => found(params.id, () => context.queryClient.ensureQueryData(getGetApiCountsIdSuspenseQueryOptions(params.id))),
  component: CountSheetPage,
})
