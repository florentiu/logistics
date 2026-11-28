import { createFileRoute } from '@tanstack/react-router'
import { getGetApiLoadPlansIdSuspenseQueryOptions, getGetApiLoadPlansSpacesSuspenseQueryOptions } from '../../../api/generated.ts'
import { found } from '../../../errors/found.ts'
import { LoadPlanPage } from '../../../load-plans/load-plan-page.tsx'

// o simulare și spațiile standard
export const Route = createFileRoute('/_app/load-plans/$id')({
  params: {
    parse: ({ id }) => ({ id: Number(id) }),
    stringify: ({ id }) => ({ id: String(id) }),
  },
  loader: ({ context, params }) =>
    Promise.all([
      found(params.id, () => context.queryClient.ensureQueryData(getGetApiLoadPlansIdSuspenseQueryOptions(params.id))),
      context.queryClient.ensureQueryData(getGetApiLoadPlansSpacesSuspenseQueryOptions()),
    ]),
  component: LoadPlanPage,
})
