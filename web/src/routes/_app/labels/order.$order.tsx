import { createFileRoute } from '@tanstack/react-router'
import { getGetApiParcelsOrderSheetsSuspenseQueryOptions } from '../../../api/generated.ts'
import { existing } from '../../../errors/found.ts'
import { OrderSheetsPage } from '../../../labels/sheets-page.tsx'
import { sheetsSearch } from '../../../labels/sheets.ts'

export const Route = createFileRoute('/_app/labels/order/$order')({
  validateSearch: sheetsSearch,
  loaderDeps: ({ search }) => ({ date: search.date }),
  loader: ({ context, params, deps }) =>
    existing(() => context.queryClient.ensureQueryData(getGetApiParcelsOrderSheetsSuspenseQueryOptions(params.order, { date: deps.date }))),
  component: OrderSheetsPage,
})
