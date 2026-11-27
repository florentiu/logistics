import { getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import type { FormEvent } from 'react'
import { useGetApiLoadsSuspense, usePostApiLoadsLoad, type LoadEntry, type LoadOrderEntry } from '../api/generated.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { DateField } from '../ui/date-field.tsx'
import { count, dayOf, dayTimeOf, formatNumber } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { StepButton } from '../ui/step-button.tsx'

const route = getRouteApi('/_app/warehouse/loading/')

const column = createColumnHelper<ListFeatures, LoadOrderEntry>()
const numberOf = (order: LoadOrderEntry) => order.number
const parcels = (total: number) => (total === 1 ? '1 colet' : count(total, 'colet', 'colete'))

/** Cât e culeasă o comandă și, dacă e cazul, că s-a cules cu lipsuri. */
function Picking({ order }: { order: LoadOrderEntry }) {
  return (
    <>
      <StatusChip title={order.state} tone={order.tone} />
      {order.incomplete && <span className="load-cell-detail text-danger">Lipsuri la culegere</span>}
    </>
  )
}

const orderColumn = column.accessor('number', {
  header: 'Comanda',
  cell: ({ row: { original: order } }) => (
    <>
      <span className="load-order-number mono fw-medium">{order.number}</span>
      <div className="load-order-summary d-sm-none">
        <span>{order.client}</span>
        <div className="load-order-meta load-cell-detail">
          <span>{order.city}</span>
          {order.stop !== null && <span>Oprirea {order.stop}</span>}
          <span>{parcels(order.parcels)}</span>
        </div>
      </div>
    </>
  ),
})

const restColumns = [
  column.accessor('client', {
    header: 'Destinație',
    meta: { className: 'd-none d-sm-table-cell' },
    cell: ({ row: { original: order } }) => (
      <>
        {order.client}
        <span className="load-cell-detail">{order.city}</span>
      </>
    ),
  }),
  column.accessor('parcels', { header: 'Colete', meta: { className: 'd-none d-sm-table-cell num' }, cell: (info) => formatNumber(info.getValue()) }),
  column.accessor('state', { header: 'Culegere', cell: ({ row }) => <Picking order={row.original} /> }),
]

/** La mașini: și ordinea în care intră comenzile și oprirea fiecăreia. */
const fleetColumns = column.columns([
  column.display({
    id: 'order',
    header: () => <span title="Ordinea în care intră în mașină">Ordine</span>,
    meta: { className: 'num' },
    cell: ({ row }) => <span className="cell-muted">{row.index + 1}</span>,
  }),
  column.accessor('stop', { header: 'Oprirea', meta: { className: 'd-none d-sm-table-cell num' }, cell: (info) => info.getValue() ?? '—' }),
  orderColumn,
  ...restColumns,
])

const carrierColumns = column.columns([orderColumn, ...restColumns])

/** Starea unei încărcături: cât mai e de cules sau că e gata, lipsurile și, după încărcare, cine și când. */
function LoadState({ load }: { load: LoadEntry }) {
  return (
    <div className="load-state">
      <StatusChip title={load.statusTitle} tone={load.tone} />
      {load.incompleteOrders > 0 && (
        <span className="small text-danger">
          {load.incompleteOrders === 1 ? 'O comandă cu lipsuri' : `${count(load.incompleteOrders, 'comandă', 'comenzi')} cu lipsuri`}
        </span>
      )}
      {load.loaded && (
        <span className="cell-muted">
          la {dayTimeOf(load.loaded.at)}, {load.loaded.by}
        </span>
      )}
    </div>
  )
}

/** O încărcătură: mașina sau transportatorul, starea, „Încărcare 3D” (la mașini), „Confirmă încărcarea” și comenzile. */
function LoadCard({ load, date, selected }: { load: LoadEntry; date: string; selected: boolean }) {
  const confirm = usePostApiLoadsLoad()
  const who = load.fleet ? (load.driver ?? 'Mașina proprie') : 'Transportator'
  const orders = load.orders === 1 ? 'o comandă' : count(load.orders, 'comandă', 'comenzi')

  async function run() {
    const done = (await confirm.mutateAsync({ data: { date, load: load.key } })).load
    return `${load.title}: încărcată, ${done.orders === 1 ? 'o comandă a ieșit' : `${count(done.orders, 'comandă', 'comenzi')} au ieșit`} din depozit.`
  }

  return (
    <section className={selected ? 'app-card load-card is-selected' : 'app-card load-card'} aria-labelledby={`load-${load.key}`}>
      <header className="app-card-head load-head">
        <div className="load-identity">
          <h2 id={`load-${load.key}`}>{load.title}</h2>
          <span className="small text-body-secondary">
            {who} · {orders} · {load.parcels === 1 ? 'un colet' : count(load.parcels, 'colet', 'colete')}
          </span>
        </div>
        <div className="load-activity">
          <LoadState load={load} />
          {!load.loaded && (
            <StepButton
              className={load.status === 'ready' ? 'btn btn-sm btn-primary' : 'btn btn-sm btn-outline-secondary'}
              disabled={load.status !== 'ready'}
              onRun={run}
              aria-label={`Confirmă încărcarea pentru ${load.title}`}
            >
              Confirmă încărcarea
            </StepButton>
          )}
        </div>
      </header>
      <DataTable
        tableClassName="table table-striped align-middle app-table load-table"
        columns={load.fleet ? fleetColumns : carrierColumns}
        data={load.rows}
        rowId={numberOf}
        label={`Comenzi pentru ${load.title}`}
        empty=""
      />
      {load.fleet && <p className="load-hint">Se încarcă în ordinea de sus: ultima oprire intră prima, ca prima livrare să fie la ușă.</p>}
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
    <div className={loads.loads.length > 1 ? 'loading-page has-load-picker' : 'loading-page'}>
      <title>Încărcare · Logistics</title>
      <form key={loads.date ?? ''} className="page-toolbar loading-toolbar" onSubmit={choose} aria-label="Alege planul">
        <div className="loading-plan">
          <div className="list-filter">
            <label id="loading-date-label" htmlFor="loading-date">Planul din</label>
            <DateField id="loading-date" name="date" value={loads.date ?? ''} />
          </div>
          {loads.confirmedAt && <span className="small text-body-secondary">Plan confirmat la {dayTimeOf(loads.confirmedAt)}</span>}
        </div>
        {loads.loads.length > 0 && (
          <div className="loading-progress">
            <strong>
              {loaded} din {loads.loads.length} încărcate
            </strong>
            <div
              className="progress"
              role="progressbar"
              aria-label="Încărcături confirmate"
              aria-valuemin={0}
              aria-valuemax={loads.loads.length}
              aria-valuenow={loaded}
            >
              <div className="progress-bar" style={{ width: `${Math.floor((100 * loaded) / loads.loads.length)}%` }} />
            </div>
          </div>
        )}
        {loads.loads.length > 1 && (
          <div className="loading-picker list-filter">
            <label htmlFor="loading-load">Încărcătură</label>
            <select
              className="form-select form-select-sm"
              id="loading-load"
              value={chosen}
              onChange={(event) => void navigate({ search: (previous) => ({ ...previous, load: event.target.value }), replace: true })}
            >
              {loads.loads.map((load) => (
                <option key={load.key} value={load.key}>
                  {load.title} · {load.statusTitle}
                </option>
              ))}
            </select>
          </div>
        )}
      </form>

      {loads.loads.map((load) => (
        <LoadCard key={load.key} load={load} date={loads.date!} selected={load.key === chosen} />
      ))}
      {loads.loads.length === 0 && (
        <p className="app-card text-center cell-muted py-5">
          {loads.date
            ? `Planul din ${dayOf(loads.date)} nu e confirmat sau nu are nimic de încărcat.`
            : 'Niciun plan confirmat încă. Încărcăturile apar după confirmarea planului (Planificare).'}
        </p>
      )}
    </div>
  )
}
