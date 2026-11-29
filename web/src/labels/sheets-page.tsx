import { Link, getRouteApi } from '@tanstack/react-router'
import type { ReactNode } from 'react'
import {
  useGetApiParcelsOrderNSheetSuspense,
  useGetApiParcelsOrderSheetsSuspense,
  useGetApiParcelsTripsVehicleSheetsSuspense,
  type ParcelSheetsResponse,
} from '../api/generated.ts'
import { ButtonGroup } from '../components/ui/button-group.tsx'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { count, dayOf } from '../ui/format.ts'
import { PrintSheets, SheetPages } from './parcel-sheet.tsx'
import type { SheetFormat } from './sheets.ts'

const orderRoute = getRouteApi('/_app/labels/order/$order')
const tripRoute = getRouteApi('/_app/labels/trip/$vehicle')
const parcelRoute = getRouteApi('/_app/labels/parcel/$order/$n')

/**
 * Un format e un link spre aceeași pagină, cu aceeași zi (?format=a4; A6 fără). Cel ales îl marchează routerul
 * (active, aria-current), cu adresa întreagă: altfel A6, adică formatul lipsă, s-ar potrivi și cu ?format=a4.
 */
function FormatLink({ format, children }: { format: SheetFormat; children: ReactNode }) {
  return (
    <Button asChild variant="outline" size="sm">
      <Link
        to="."
        search={(previous: Record<string, unknown>) => ({ ...previous, format: format === 'a4' ? ('a4' as const) : undefined })}
        activeOptions={{ exact: true }}
      >
        {children}
      </Link>
    </Button>
  )
}

/**
 * Foile de tipărit: ce sunt (comanda, cursa, coletul), câte, ziua livrării și foile, pe paginile lor. Lângă titlu,
 * formatul (A6, o foaie pe pagină, sau A4, patru pe pagină) și „Printează”, care tipărește doar foile.
 */
function Sheets({ sheets, format, children }: { sheets: ParcelSheetsResponse; format: SheetFormat; children?: ReactNode }) {
  return (
    <div className="sheets-page">
      <title>{`${sheets.title} · Logistics`}</title>
      <TitleActions>
        <div className="sheets-actions">
          <ButtonGroup aria-label="Formatul foilor">
            <FormatLink format="a6">A6 · o foaie pe pagină</FormatLink>
            <FormatLink format="a4">
              A4 · 4 pe pagină
            </FormatLink>
          </ButtonGroup>
          <Button type="button" size="sm" onClick={() => window.print()}>
            Printează
          </Button>
        </div>
      </TitleActions>
      <header className="sheets-head">
        <h2>{sheets.title}</h2>
        <span>
          {count(sheets.sheets.length, 'colet', 'colete')} · livrare {dayOf(sheets.date)}
        </span>
        {children}
      </header>
      <div className="sheets-pages">
        <SheetPages sheets={sheets.sheets} format={format} />
      </div>
      <PrintSheets sheets={sheets.sheets} format={format} />
    </div>
  )
}

/** Foile tuturor coletelor unei comenzi. */
export function OrderSheetsPage() {
  const { order } = orderRoute.useParams()
  const { date, format } = orderRoute.useSearch()
  const { data } = useGetApiParcelsOrderSheetsSuspense(order, { date })
  return <Sheets sheets={data} format={format ?? 'a6'} />
}

/** Foile unei curse, în ordinea opririlor. */
export function TripSheetsPage() {
  const { vehicle } = tripRoute.useParams()
  const { date, format } = tripRoute.useSearch()
  const { data } = useGetApiParcelsTripsVehicleSheetsSuspense(vehicle, { date })
  return <Sheets sheets={data} format={format ?? 'a6'} />
}

/** Foaia unui colet (aici duce codul QR de pe ea), cu drum spre foile întregii comenzi. */
export function ParcelSheetPage() {
  const { order, n } = parcelRoute.useParams()
  const { date, format } = parcelRoute.useSearch()
  const { data } = useGetApiParcelsOrderNSheetSuspense(order, n, { date })
  return (
    <Sheets sheets={data} format={format ?? 'a6'}>
      <Button asChild variant="outline" size="sm">
        <Link to="/labels/order/$order" params={{ order }} search={{ date, format }}>
          Toate coletele comenzii
        </Link>
      </Button>
    </Sheets>
  )
}
