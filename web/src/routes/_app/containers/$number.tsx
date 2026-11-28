import { createFileRoute, notFound } from '@tanstack/react-router'
import { getGetApiContainersNumberSuspenseQueryOptions } from '../../../api/generated.ts'
import { ContainerPage } from '../../../containers/container-page.tsx'
import { isContainerCode } from '../../../containers/container-schemas.ts'
import { existing } from '../../../errors/found.ts'

export const Route = createFileRoute('/_app/containers/$number')({
  loader: ({ context, params }) => {
    if (!isContainerCode(params.number)) throw notFound()
    return existing(() => context.queryClient.ensureQueryData(getGetApiContainersNumberSuspenseQueryOptions(params.number)))
  },
  component: ContainerPage,
})
