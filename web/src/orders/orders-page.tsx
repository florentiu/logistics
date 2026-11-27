import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { IconTag } from '@tabler/icons-react'
import type { CSSProperties, FormEvent } from 'react'
import { useGetApiOrdersDaySuspense, type OrderEntry, type OrderTransportEntry } from '../api/generated.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { DateField } from '../ui/date-field.tsx'
import { formatDecimal, formatNumber, rangeOf, timeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { Pager } from '../ui/pager.tsx'
import styles from './orders-page.module.css'

const route = getRouteApi('/orders')

/** Cum pleacă o comandă: metoda (în culoarea ei), mâine sau „—” când nu se știe. */
function Transport({ transport }: { transport: OrderTransportEntry }) {
  if (transport.tomorrow) return <span className={styles.tomorrow}>Mâine</span>
  if (!transport.key || !transport.color) return <span className={styles.reason}>—</span>
  return (
    <span className={styles.method} style={{ '--method': `var(--app-${transport.color})` } as CSSProperties}>
      {transport.label}
    </span>
  )
}

const column = createColumnHelper<ListFeatures, OrderEntry>()
const numberOf = (order: OrderEntry) => order.number

/** Coloanele tabelului: ce arată fiecare și clasa ei (lățimea, alinierea numerelor). */
const columns = column.columns([
  column.accessor('number', {
    header: 'Nr.',
    meta: { className: styles.number },
    cell: (info) => <span className={`${list.code} ${list.strong}`}>{info.getValue()}</span>,
  }),
  column.accessor('receivedAt', { header: 'Ora', meta: { className: styles.time }, cell: (info) => timeOf(info.getValue()) }),
  column.accessor('client', { header: 'Client' }),
  column.display({ id: 'place', header: 'Localitate', cell: ({ row }) => `${row.original.city}, ${row.original.county}` }),
  column.accessor('zoneName', { header: 'Zonă', meta: { className: styles.zone } }),
  column.accessor('parcels', { header: 'Colete', meta: { className: `${list.num} ${styles.parcels}` }, cell: (info) => formatNumber(info.getValue()) }),
  column.accessor('volumeM3', {
    header: 'Volum',
    meta: { className: `${list.num} ${styles.volume}` },
    cell: (info) => `${formatDecimal(info.getValue(), 1)} m³`,
  }),
  column.accessor('transport', { header: 'Transport', meta: { className: styles.transport }, cell: (info) => <Transport transport={info.getValue()} /> }),
  column.display({
    id: 'reason',
    header: 'Motiv',
    cell: ({ row }) => (
      <span className={styles.reason} title={row.original.transport.reason}>
        {row.original.transport.reason}
      </span>
    ),
  }),
  column.display({
    id: 'labels',
    header: () => <span className="visually-hidden">Acțiuni</span>,
    meta: { className: styles.actions },
    cell: ({ row }) => (
      <a className={styles.labels} href={`/labels?parcel=${row.original.number}-01`} title="Foi colete" aria-label={`Foi colete pentru ${row.original.number}`}>
        <IconTag size={16} aria-hidden="true" />
      </a>
    ),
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
    orders.found > 0
      ? `${formatNumber(orders.found)} comenzi · ${formatNumber(orders.parcels)} colete · ${formatDecimal(orders.volumeM3, 1)} m³`
      : '0 comenzi'

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const value = (name: string) => String(form.get(name) ?? '').trim() || undefined
    void navigate({
      search: { date: value('date'), q: value('q'), zone: value('zone'), method: value('method'), perPage: Number(value('perPage')) || undefined },
    })
  }

  return (
    <div>
      <title>Comenzi · Logistics</title>
      <section className={list.panel} aria-label="Lista comenzilor">
        <form key={JSON.stringify(search)} className={list.filters} onSubmit={filter} aria-label="Filtre pentru comenzi">
          <div className={`${list.filter} ${list.search}`}>
            <label htmlFor="orders-query">Căutare</label>
            <input type="search" id="orders-query" name="q" defaultValue={search.q ?? ''} placeholder="Nr. comandă, client sau oraș" />
          </div>
          <div className={list.filter}>
            <label htmlFor="orders-date">Ziua</label>
            <DateField id="orders-date" name="date" value={orders.date} />
          </div>
          <div className={list.filter}>
            <label htmlFor="orders-zone">Zonă</label>
            <select id="orders-zone" name="zone" defaultValue={search.zone ?? ''}>
              <option value="">Toate zonele</option>
              {orders.zones.map((zone) => (
                <option key={zone.value} value={zone.value}>
                  {zone.title}
                </option>
              ))}
            </select>
          </div>
          <div className={list.filter}>
            <label htmlFor="orders-method">Transport</label>
            <select id="orders-method" name="method" defaultValue={search.method ?? ''}>
              <option value="">Toate transporturile</option>
              {orders.methods.map((method) => (
                <option key={method.value} value={method.value}>
                  {method.title}
                </option>
              ))}
            </select>
          </div>
          <div className={list.filter}>
            <label htmlFor="orders-per-page">Afișare</label>
            <select id="orders-per-page" name="perPage" defaultValue={orders.perPage}>
              {orders.perPageChoices.map((choice) => (
                <option key={choice} value={choice}>
                  {choice} pe pagină
                </option>
              ))}
            </select>
          </div>
          <div className={list.filterActions}>
            <button type="submit" className={list.primary}>
              Caută
            </button>
            {filtered && (
              <Link to="/orders" search={{ date: orders.date, perPage: search.perPage }} className={list.secondary}>
                Resetează filtrele
              </Link>
            )}
          </div>
        </form>

        <DataTable columns={columns} data={orders.orders} rowId={numberOf} label="Tabel comenzi" empty="Nicio comandă pentru filtrele alese." />

        <footer className={list.footer}>
          <span className={list.summary}>
            {rangeOf(orders.page, orders.perPage, orders.found)}
            {summary}
          </span>
          <Pager page={orders.page} lastPage={Math.max(Math.ceil(orders.found / orders.perPage), 1)} label="Paginile comenzilor" />
        </footer>
      </section>
    </div>
  )
}
