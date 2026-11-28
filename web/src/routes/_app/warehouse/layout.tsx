import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiWarehouseLayoutSuspenseQueryOptions } from '../../../api/generated.ts'
import { text } from '../../../ui/search.ts'
import { LayoutPage } from '../../../warehouse/layout-page.tsx'

/** Din adresă: rândul de ales (?row=C, de exemplu din Locații) și vederea (?view=3d: direct în 3D). */
const search = z.object({ row: text, view: z.literal('3d').optional().catch(undefined) })

export const Route = createFileRoute('/_app/warehouse/layout')({
  validateSearch: search,
  loader: ({ context }) => context.queryClient.ensureQueryData(getGetApiWarehouseLayoutSuspenseQueryOptions()),
  component: LayoutPage,
})
