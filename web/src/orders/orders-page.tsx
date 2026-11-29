import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import type { FormEvent } from 'react'
import { useGetApiOrdersDaySuspense, type OrderEntry, type OrderTransportEntry } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { DateField } from '../ui/date-field.tsx'
import { formatDecimal, formatNumber, rangeOf, timeOf } from '../ui/format.ts'
import { MethodBadge } from '../ui/method-badge.tsx'
import { Pager } from '../ui/pager.tsx'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'

const route = getRouteApi('/_app/orders')

/** Cum pleacă o comandă: metoda (în culoarea ei), mâine sau „—” când nu se știe. */
function Transport({ transport }: { transport: OrderTransportEntry }) {
  if (transport.tomorrow) return <span className="badge text-bg-light border">Mâine</span>
  if (!transport.key || !transport.color) return <span className="cell-muted">—</span>
  return <MethodBadge color={transport.color}>{transport.label}</MethodBadge>
}

const column = createColumnHelper<ListFeatures, OrderEntry>()
const numberOf = (order: OrderEntry) => order.number

/** Coloanele tabelului: ce arată fiecare și clasa ei (lățimea, alinierea numerelor). */
const columns = column.columns([
  column.accessor('number', {
    header: () => (
      <>
        <span className="d-none d-sm-inline">Nr.</span>
        <span className="d-sm-none">Comandă</span>
      </>
    ),
    cell: ({ row: { original: order } }) => (
      <>
        <span className="mono fw-medium">{order.number}</span>
        <div className="list-identity-detail d-sm-none">
          <div>{order.client}</div>
          <div className="cell-muted">
            {order.city}, {order.county}
          </div>
          {(order.transport.tomorrow || order.transport.key) && (
            <div className="small cell-muted">{order.transport.tomorrow ? 'Mâine' : order.transport.label}</div>
          )}
        </div>
      </>
    ),
  }),
  column.accessor('receivedAt', { header: 'Ora', cell: (info) => timeOf(info.getValue()) }),
  column.accessor('client', { header: 'Client', meta: { className: 'd-none d-sm-table-cell' } }),
  column.display({
    id: 'place',
    header: 'Localitate',
    meta: { className: 'd-none d-sm-table-cell' },
    cell: ({ row }) => `${row.original.city}, ${row.original.county}`,
  }),
  column.accessor('zoneName', { header: 'Zonă' }),
  column.accessor('parcels', { header: 'Colete', meta: { className: 'num' }, cell: (info) => formatNumber(info.getValue()) }),
  column.accessor('volumeM3', {
    header: 'Volum',
    meta: { className: 'num' },
    cell: (info) => `${formatDecimal(info.getValue(), 1)} m³`,
  }),
  column.accessor('transport', { header: 'Transport', cell: (info) => <Transport transport={info.getValue()} /> }),
  column.display({
    id: 'reason',
    header: 'Motiv',
    meta: { cellClassName: 'cell-muted orders-reason' },
    cell: ({ row }) => <span title={row.original.transport.reason}>{row.original.transport.reason}</span>,
  }),
])

/**
 * Comenzi: comenzile zilei, cele mai noi întâi, cu filtrele (căutarea, ziua, zona, transportul, câte pe
 * pagină) și totalurile tuturor celor găsite; transportul vine din plan (azi) sau din planurile confirmate.
 */
export function OrdersPage() {
  const search = route.useSearch()
  const { data: orders } = useGetApiOrdersDaySuspense(search) // încărcate deja de rută
  const navigate = route.useNavigate()
  const filtered = Boolean(search.q || search.zone || search.method)
  const summary =
    orders.found > 0 ? `${formatNumber(orders.found)} comenzi · ${formatNumber(orders.parcels)} colete · ${formatDecimal(orders.volumeM3, 1)} m³` : '0 comenzi'

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const value = (name: string) => String(form.get(name) ?? '').trim() || undefined
    void navigate({
      search: { date: value('date'), q: value('q'), zone: value('zone'), method: value('method'), perPage: Number(value('perPage')) || undefined },
    })
  }

  return (
    <div className="list-page">
      <title>Comenzi · Logistics</title>
      <section className="list-panel list-panel-compact app-card" aria-label="Lista comenzilor">
        <form key={JSON.stringify(search)} className="list-filters" onSubmit={filter} aria-label="Filtre pentru comenzi">
          <div className="list-filter list-search">
            <label htmlFor="orders-query">Căutare</label>
            <Input
              size="sm"
              type="search"
              id="orders-query"
              name="q"
              defaultValue={search.q ?? ''}
              placeholder="Nr. comandă, client sau oraș"
            />
          </div>
          <div className="list-filter">
            <label id="orders-date-label" htmlFor="orders-date">Ziua</label>
            <DateField id="orders-date" name="date" value={orders.date} />
          </div>
          <div className="list-filter">
            <label htmlFor="orders-zone">Zonă</label>
            <NativeSelect size="sm" id="orders-zone" name="zone" defaultValue={search.zone ?? ''}>
              <option value="">Toate zonele</option>
              {orders.zones.map((zone) => (
                <option key={zone.value} value={zone.value}>
                  {zone.title}
                </option>
              ))}
            </NativeSelect>
          </div>
          <div className="list-filter">
            <label htmlFor="orders-method">Transport</label>
            <NativeSelect size="sm" id="orders-method" name="method" defaultValue={search.method ?? ''}>
              <option value="">Toate transporturile</option>
              {orders.methods.map((method) => (
                <option key={method.value} value={method.value}>
                  {method.title}
                </option>
              ))}
            </NativeSelect>
          </div>
          <div className="list-filter">
            <label htmlFor="orders-per-page">Afișare</label>
            <NativeSelect size="sm" id="orders-per-page" name="perPage" defaultValue={orders.perPage}>
              {orders.perPageChoices.map((choice) => (
                <option key={choice} value={choice}>
                  {choice} pe pagină
                </option>
              ))}
            </NativeSelect>
          </div>
          <div className="list-filter-actions">
            <Button type="submit" size="sm">
              Caută
            </Button>
            {filtered && (
              <Button asChild variant="outline" size="sm">
                <Link to="/orders" search={{ date: orders.date, perPage: search.perPage }}>
                  Resetează filtrele
                </Link>
              </Button>
            )}
          </div>
        </form>

        <DataTable
          tableClassName="table table-striped table-hover align-middle app-table orders-table"
          columns={columns}
          data={orders.orders}
          rowId={numberOf}
          label="Tabel comenzi"
          empty="Nicio comandă pentru filtrele alese."
        />

        <footer className="list-footer">
          <span className="small text-body-secondary">
            {rangeOf(orders.page, orders.perPage, orders.found)}
            {summary}
          </span>
          <Pager page={orders.page} lastPage={Math.max(Math.ceil(orders.found / orders.perPage), 1)} label="Paginile comenzilor" />
        </footer>
      </section>
    </div>
  )
}
