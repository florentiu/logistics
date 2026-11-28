import { createFileRoute } from '@tanstack/react-router'
import { z } from 'zod'
import { getGetApiWarehouseLabelsRowsSuspenseQueryOptions, getGetApiWarehouseLabelsSuspenseQueryOptions } from '../../../../api/generated.ts'
import { existing } from '../../../../errors/found.ts'
import { text } from '../../../../ui/search.ts'
import { LocationLabelsPage } from '../../../../warehouse/location-labels-page.tsx'
import { labelFormat } from '../../../../warehouse/locations.ts'

/** Din adresă: ce locații (codurile, rândurile, despărțite prin virgulă, sau căutarea) și formatul. */
const search = z.object({ codes: text, rows: text, q: text, format: labelFormat })

// plăcuțele rândurilor sau etichetele; „pagina nu există” pentru o căutare fără nicio locație
export const Route = createFileRoute('/_app/warehouse/locations/labels')({
  validateSearch: search,
  loaderDeps: ({ search }) => search,
  loader: ({ context, deps: { codes, rows, q, format } }) =>
    format === 'rows'
      ? context.queryClient.ensureQueryData(getGetApiWarehouseLabelsRowsSuspenseQueryOptions({ rows }))
      : existing(() => context.queryClient.ensureQueryData(getGetApiWarehouseLabelsSuspenseQueryOptions({ codes, rows, q }))),
  component: LocationLabelsPage,
})
