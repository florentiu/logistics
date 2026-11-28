import { createFileRoute } from '@tanstack/react-router'
import { getGetApiParcelsOrderNSheetSuspenseQueryOptions } from '../../../api/generated.ts'
import { found } from '../../../errors/found.ts'
import { ParcelSheetPage } from '../../../labels/sheets-page.tsx'
import { sheetsSearch } from '../../../labels/sheets.ts'

// Aici duce codul QR de pe foaia unui colet (AppPages pe server: /labels/parcel/{comanda}/{n}).
export const Route = createFileRoute('/_app/labels/parcel/$order/$n')({
  params: {
    parse: ({ order, n }) => ({ order, n: Number(n) }),
    stringify: ({ order, n }) => ({ order, n: String(n) }),
  },
  validateSearch: sheetsSearch,
  loaderDeps: ({ search }) => ({ date: search.date }),
  loader: ({ context, params, deps }) =>
    found(params.n, () => context.queryClient.ensureQueryData(getGetApiParcelsOrderNSheetSuspenseQueryOptions(params.order, params.n, { date: deps.date }))),
  component: ParcelSheetPage,
})
