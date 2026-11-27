import { getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { IconTruckLoading } from '@tabler/icons-react'
import type { FormEvent } from 'react'
import { useGetApiLoadsSuspense, usePostApiLoadsLoad, type LoadEntry, type LoadOrderEntry } from '../api/generated.ts'
import { AddressLink } from '../shell/address-link.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { DateField } from '../ui/date-field.tsx'
import { count, dayOf, dayTimeOf, formatNumber } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { StatusChip } from '../ui/statuses.tsx'
import { StepButton } from '../ui/step-button.tsx'
import styles from './loading-page.module.css'

const route = getRouteApi('/warehouse/loading/')

const column = createColumnHelper<ListFeatures, LoadOrderEntry>()
const numberOf = (order: LoadOrderEntry) => order.number
const parcels = (total: number) => (total === 1 ? '1 colet' : count(total, 'colet', 'colete'))

/** Cât e culeasă o comandă și, dacă e cazul, că s-a cules cu lipsuri. */
function Picking({ order }: { order: LoadOrderEntry }) {
  return (
    <>
      <StatusChip title={order.state} tone={order.tone} />
      {order.incomplete && <span className={styles.short}>Lipsuri la culegere</span>}
    </>
  )
}

const orderColumn = column.accessor('number', {
  header: 'Comanda',
  cell: ({ row: { original: order } }) => (
    <>
      <span className={`${list.code} ${list.strong}`}>{order.number}</span>
      <span className={list.narrow}>
        <span className={list.meta}>{order.client}</span>
        <span className={list.meta}>{[order.city, order.stop !== null ? `Oprirea ${order.stop}` : '', parcels(order.parcels)].filter(Boolean).join(' · ')}</span>
      </span>
    </>
  ),
})

const restColumns = [
  column.accessor('client', {
    header: 'Destinație',
    meta: { className: list.wide },
    cell: ({ row: { original: order } }) => (
      <>
        {order.client}
        <span className={list.meta}>{order.city}</span>
      </>
    ),
  }),
  column.accessor('parcels', { header: 'Colete', meta: { className: `${list.wide} ${list.num} ${styles.parcels}` }, cell: (info) => formatNumber(info.getValue()) }),
  column.accessor('state', { header: 'Culegere', meta: { className: styles.picking }, cell: ({ row }) => <Picking order={row.original} /> }),
]

/** La mașini: și ordinea în care intră comenzile și oprirea fiecăreia. */
const fleetColumns = column.columns([
  column.display({
    id: 'order',
    header: () => <span title="Ordinea în care intră în mașină">Ordine</span>,
    meta: { className: `${list.num} ${styles.position}` },
    cell: ({ row }) => <span className={styles.muted}>{row.index + 1}</span>,
  }),
  column.accessor('stop', { header: 'Oprirea', meta: { className: `${list.wide} ${list.num} ${styles.position}` }, cell: (info) => info.getValue() ?? '—' }),
  orderColumn,
  ...restColumns,
])

const carrierColumns = column.columns([orderColumn, ...restColumns])

/** Starea unei încărcături: cât mai e de cules sau că e gata, lipsurile și, după încărcare, cine și când. */
function LoadState({ load }: { load: LoadEntry }) {
  return (
    <div className={styles.state}>
      <StatusChip title={load.statusTitle} tone={load.tone} />
      {load.incompleteOrders > 0 && (
        <span className={styles.short}>{load.incompleteOrders === 1 ? 'O comandă cu lipsuri' : `${count(load.incompleteOrders, 'comandă', 'comenzi')} cu lipsuri`}</span>
      )}
      {load.loaded && (
        <span className={styles.muted}>
          la {dayTimeOf(load.loaded.at)}, {load.loaded.by}
        </span>
      )}
    </div>
  )
}

/** O încărcătură: mașina sau transportatorul, starea, „Încărcare 3D” (la mașini), „Confirmă încărcarea” și comenzile. */
function LoadCard({ load, date, hidden }: { load: LoadEntry; date: string; hidden: boolean }) {
  const confirm = usePostApiLoadsLoad()
  const who = load.fleet ? (load.driver ?? 'Mașina proprie') : 'Transportator'
  const orders = load.orders === 1 ? 'o comandă' : count(load.orders, 'comandă', 'comenzi')

  async function run() {
    const done = (await confirm.mutateAsync({ data: { date, load: load.key } })).load
    return `${load.title}: încărcată, ${done.orders === 1 ? 'o comandă a ieșit' : `${count(done.orders, 'comandă', 'comenzi')} au ieșit`} din depozit.`
  }

  return (
    <section className={`${list.panel} ${hidden ? styles.other : ''}`} aria-labelledby={`load-${load.key}`}>
      <header className={styles.head}>
        <div className={styles.identity}>
          <h2 id={`load-${load.key}`}>{load.title}</h2>
          <span className={styles.muted}>
            {who} · {orders} · {load.parcels === 1 ? 'un colet' : count(load.parcels, 'colet', 'colete')}
          </span>
        </div>
        <div className={styles.activity}>
          {load.vehicleId && (
            <AddressLink
              className={list.secondary}
              href={`/warehouse/loading/${encodeURIComponent(load.vehicleId)}?date=${date}`}
              aria-label={`Încărcare 3D pentru ${load.title}`}
            >
              <IconTruckLoading size={16} aria-hidden="true" /> Încărcare 3D
            </AddressLink>
          )}
          <LoadState load={load} />
          {!load.loaded && (
            <StepButton className={load.status === 'ready' ? list.primary : list.secondary} disabled={load.status !== 'ready'} onRun={run} aria-label={`Confirmă încărcarea pentru ${load.title}`}>
              Confirmă încărcarea
            </StepButton>
          )}
        </div>
      </header>
      <DataTable columns={load.fleet ? fleetColumns : carrierColumns} data={load.rows} rowId={numberOf} label={`Comenzi pentru ${load.title}`} empty="" />
      {load.fleet && <p className={styles.hint}>Se încarcă în ordinea de sus: ultima oprire intră prima, ca prima livrare să fie la ușă.</p>}
    </section>
  )
}

/**
 * Încărcare: încărcăturile planului confirmat (mașinile, apoi transportatorii), fiecare cu comenzile în ordinea
 * încărcării și cât e cules din fiecare, „Încărcare 3D” și „Confirmă încărcarea”. Pe ecran îngust, o singură
 * încărcătură, aleasă din listă.
 */
export function LoadingPage() {
  const search = route.useSearch()
  const { data: loads } = useGetApiLoadsSuspense({ date: search.date }) // încărcate deja de rută
  const navigate = route.useNavigate()
  const loaded = loads.loads.filter((load) => load.loaded).length
  const chosen = loads.loads.some((load) => load.key === search.load) ? search.load : loads.loads[0]?.key

  function choose(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const date = String(new FormData(event.currentTarget).get('date') ?? '') || undefined
    void navigate({ search: { date } })
  }

  return (
    <div className={styles.page}>
      <title>Încărcare · Logistics</title>
      <form
        key={loads.date ?? ''}
        className={styles.toolbar}
        onSubmit={choose}
        onChange={(event) => event.target instanceof HTMLInputElement && event.target.type === 'date' && event.currentTarget.requestSubmit()}
        aria-label="Alege planul"
      >
        <div className={styles.plan}>
          <div className={list.filter}>
            <label htmlFor="loading-date">Planul din</label>
            <DateField id="loading-date" name="date" value={loads.date ?? ''} />
          </div>
          {loads.confirmedAt && <span className={styles.muted}>Plan confirmat la {dayTimeOf(loads.confirmedAt)}</span>}
        </div>
        {loads.loads.length > 0 && (
          <div className={styles.progress}>
            <strong>
              {loaded} din {loads.loads.length} încărcate
            </strong>
            <progress value={loaded} max={loads.loads.length} aria-label="Încărcături confirmate" />
          </div>
        )}
        {loads.loads.length > 1 && (
          <div className={styles.picker}>
            <div className={list.filter}>
              <label htmlFor="loading-load">Încărcătură</label>
              <select id="loading-load" value={chosen} onChange={(event) => void navigate({ search: (previous) => ({ ...previous, load: event.target.value }), replace: true })}>
                {loads.loads.map((load) => (
                  <option key={load.key} value={load.key}>
                    {load.title} · {load.statusTitle}
                  </option>
                ))}
              </select>
            </div>
          </div>
        )}
      </form>

      {loads.loads.map((load) => (
        <LoadCard key={load.key} load={load} date={loads.date!} hidden={loads.loads.length > 1 && load.key !== chosen} />
      ))}
      {loads.loads.length === 0 && (
        <p className={`${list.panel} ${styles.empty}`}>
          {loads.date
            ? `Planul din ${dayOf(loads.date)} nu e confirmat sau nu are nimic de încărcat.`
            : 'Niciun plan confirmat încă. Încărcăturile apar după confirmarea planului (Planificare).'}
        </p>
      )}
    </div>
  )
}
