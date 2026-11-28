import { createFileRoute } from '@tanstack/react-router'
import { getGetApiParcelsTripsVehicleSheetsSuspenseQueryOptions } from '../../../api/generated.ts'
import { existing } from '../../../errors/found.ts'
import { TripSheetsPage } from '../../../labels/sheets-page.tsx'
import { sheetsSearch } from '../../../labels/sheets.ts'

export const Route = createFileRoute('/_app/labels/trip/$vehicle')({
  validateSearch: sheetsSearch,
  loaderDeps: ({ search }) => ({ date: search.date }),
  loader: ({ context, params, deps }) =>
    existing(() => context.queryClient.ensureQueryData(getGetApiParcelsTripsVehicleSheetsSuspenseQueryOptions(params.vehicle, { date: deps.date }))),
  component: TripSheetsPage,
})
