import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState, type FormEvent } from 'react'
import { useGetApiArrivalsSuspense, usePostApiArrivalsIdDepart, type ArrivalEntry } from '../api/generated.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { DateField } from '../ui/date-field.tsx'
import { count, formatNumber, rangeOf, timeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { Pager } from '../ui/pager.tsx'
import { RowMenu } from '../ui/row-menu.tsx'
import { StatusChip, StatusFilter, StatusMenu } from '../ui/statuses.tsx'
import statuses from '../ui/statuses.module.css'
import { toast } from '../ui/toast.ts'
import { ArrivalDialog, type Dialog } from './arrival-dialogs.tsx'
import styles from './arrivals-page.module.css'

const route = getRouteApi('/inbound/')

/** Intervalul programat: „10:00–11:00”. */
const slotOf = (arrival: ArrivalEntry) => `${timeOf(arrival.expectedAt)}–${timeOf(arrival.slotEnd)}`

/** Pasul următor al unei sosiri (serverul spune care), apoi meniul ei, cât avizul se mai poate anula. */
function RowActions({ arrival, open }: { arrival: ArrivalEntry; open: (dialog: Dialog) => void }) {
  const depart = usePostApiArrivalsIdDepart()

  async function leave() {
    try {
      await depart.mutateAsync({ id: arrival.id })
      toast(`${arrival.number}: camionul a plecat.`)
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    }
  }

  return (
    <div className={styles.actions}>
      {arrival.action === 'checkIn' && (
        <button type="button" className={list.secondary} onClick={() => open({ kind: 'checkIn', arrival })}>
          A sosit
        </button>
      )}
      {arrival.action === 'dock' && (
        <button type="button" className={list.secondary} onClick={() => open({ kind: 'dock', arrival })}>
          La rampă
        </button>
      )}
      {arrival.action === 'receive' && (
        <Link to="/inbound/receive/$id" params={{ id: arrival.id }} className={list.primary}>
          Recepție
        </Link>
      )}
      {arrival.action === 'depart' && (
        <button type="button" className={list.secondary} disabled={depart.isPending} onClick={leave}>
          A plecat
        </button>
      )}
      {arrival.action === 'details' && (
        <Link to="/inbound/receive/$id" params={{ id: arrival.id }} className={list.secondary}>
          Detalii
        </Link>
      )}
      {arrival.cancellable && (
        <RowMenu
          id={`arrival-${arrival.id}`}
          label={`Mai mult pentru ${arrival.number}`}
          groups={[{ items: [{ label: 'Anulează avizul', onSelect: () => open({ kind: 'cancel', arrival }) }] }]}
        />
      )}
    </div>
  )
}

const column = createColumnHelper<ListFeatures, ArrivalEntry>()
const idOf = (arrival: ArrivalEntry) => String(arrival.id)

/** Coloanele tabelului; pe ecran îngust, programarea, furnizorul și starea trec sub aviz. */
function columnsFor(open: (dialog: Dialog) => void) {
  return column.columns([
    column.accessor('expectedAt', {
      header: 'Programată',
      meta: { className: `${list.wide} ${styles.slot}` },
      cell: ({ row }) => <span className={list.code}>{slotOf(row.original)}</span>,
    }),
    column.accessor('number', {
      header: 'Aviz',
      meta: { className: styles.number },
      cell: ({ row: { original: arrival } }) => (
        <>
          {arrival.received ? (
            <Link to="/inbound/receive/$id" params={{ id: arrival.id }} className={`${list.code} ${list.strong}`} aria-label={`Detalii recepție ${arrival.number}`}>
              {arrival.number}
            </Link>
          ) : (
            <span className={`${list.code} ${list.strong}`}>{arrival.number}</span>
          )}
          <span className={list.narrow}>
            <span className={list.meta}>{arrival.supplier}</span>
            <span className={list.meta}>
              {[slotOf(arrival), arrival.dock ? `Rampa ${arrival.dock}` : '', arrival.plate ?? ''].filter(Boolean).join(' · ')}
            </span>
            <StatusChip title={arrival.state.title} tone={arrival.state.tone} />
          </span>
        </>
      ),
    }),
    column.accessor('supplier', {
      header: 'Furnizor',
      meta: { className: list.wide },
      cell: (info) => (
        <span className={styles.clip} title={info.getValue()}>
          {info.getValue()}
        </span>
      ),
    }),
    column.accessor('plate', { header: 'Nr. auto', meta: { className: styles.plate }, cell: (info) => <span className={list.code}>{info.getValue() ?? '—'}</span> }),
    column.accessor('dock', { header: 'Rampa', meta: { className: `${list.num} ${styles.dock}` }, cell: (info) => info.getValue() ?? '—' }),
    column.accessor('products', { header: 'Produse', meta: { className: `${list.num} ${styles.products}` }, cell: (info) => formatNumber(info.getValue()) }),
    column.accessor('state', { header: 'Stare', meta: { className: styles.state }, cell: (info) => <StatusChip title={info.getValue().title} tone={info.getValue().tone} /> }),
    column.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: styles.actionsColumn },
      cell: ({ row }) => <RowActions arrival={row.original} open={open} />,
    }),
  ])
}

/**
 * Sosiri: avizele zilei, în ordinea programării, cu meniul stărilor, căutarea (aviz, furnizor sau număr
 * auto) și pasul următor al fiecăruia: a sosit, la rampă, recepția, a plecat; un aviz programat se poate
 * anula.
 */
export function ArrivalsPage() {
  const search = route.useSearch()
  const { data: arrivals } = useGetApiArrivalsSuspense(search) // încărcate deja de rută
  const navigate = route.useNavigate()
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const columns = useMemo(() => columnsFor(setDialog), [])
  const docks = arrivals.docks.length === 1 ? 'o rampă' : count(arrivals.docks.length, 'rampă', 'rampe')

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const value = (name: string) => String(form.get(name) ?? '').trim() || undefined
    void navigate({ search: { date: value('date'), status: value('status'), q: value('q') } })
  }

  return (
    <div className={statuses.layout}>
      <title>Sosiri · Logistics</title>
      <StatusMenu statuses={arrivals.statuses} chosen={arrivals.status ?? null} total={arrivals.total} label="Stările sosirilor" />

      <section className={list.panel} aria-label="Lista sosirilor">
        <form
          key={JSON.stringify(search)}
          className={list.filters}
          onSubmit={filter}
          onChange={(event) => event.target instanceof HTMLSelectElement && event.currentTarget.requestSubmit()}
          aria-label="Filtre pentru sosiri"
        >
          <div className={`${list.filter} ${list.search}`}>
            <label htmlFor="arrivals-query">Căutare</label>
            <input type="search" id="arrivals-query" name="q" defaultValue={search.q ?? ''} placeholder="Aviz, furnizor sau număr auto" />
          </div>
          <div className={list.filter}>
            <label htmlFor="arrivals-date">Ziua</label>
            <DateField id="arrivals-date" name="date" value={arrivals.date} />
          </div>
          <StatusFilter id="arrivals-status" statuses={arrivals.statuses} chosen={arrivals.status ?? null} total={arrivals.total} />
          <div className={list.filterActions}>
            <button type="submit" className={list.primary}>
              Caută
            </button>
            {search.q && (
              <Link to="/inbound" search={{ date: arrivals.date, status: arrivals.status ?? undefined }} className={list.secondary}>
                Resetează filtrele
              </Link>
            )}
          </div>
        </form>

        <DataTable
          columns={columns}
          data={arrivals.arrivals}
          rowId={idOf}
          label="Tabel sosiri"
          empty={arrivals.total === 0 ? 'Niciun aviz pentru ziua aleasă. Avizele vin de la furnizori, prin ERP.' : 'Nicio sosire pentru filtrele alese.'}
        />

        <footer className={list.footer}>
          <span className={list.summary}>
            {rangeOf(arrivals.page, arrivals.perPage, arrivals.found)}
            {formatNumber(arrivals.found)} din {formatNumber(arrivals.total)} · {docks}
          </span>
          <Pager page={arrivals.page} lastPage={Math.max(Math.ceil(arrivals.found / arrivals.perPage), 1)} label="Paginile sosirilor" />
        </footer>
      </section>

      {dialog && <ArrivalDialog dialog={dialog} docks={arrivals.docks} onClose={() => setDialog(null)} />}
    </div>
  )
}
