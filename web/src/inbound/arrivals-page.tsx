import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState, type FormEvent } from 'react'
import { useGetApiArrivalsSuspense, usePostApiArrivalsIdDepart, type ArrivalEntry } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { DateField } from '../ui/date-field.tsx'
import { count, formatNumber, rangeOf, timeOf } from '../ui/format.ts'
import { Pager } from '../ui/pager.tsx'
import { RowMenu } from '../ui/row-menu.tsx'
import { StatusChip, StatusFilter, StatusMenu } from '../ui/statuses.tsx'
import { StepButton } from '../ui/step-button.tsx'
import { ArrivalDialog, type Dialog } from './arrival-dialogs.tsx'
import { Input } from '../components/ui/input.tsx'

const route = getRouteApi('/_app/inbound/')

/** Intervalul programat: „10:00–11:00”. */
const slotOf = (arrival: ArrivalEntry) => `${timeOf(arrival.expectedAt)}–${timeOf(arrival.slotEnd)}`

/** Pasul următor al unei sosiri (serverul spune care), apoi meniul ei, cât avizul se mai poate anula. */
function RowActions({ arrival, open }: { arrival: ArrivalEntry; open: (dialog: Dialog) => void }) {
  const depart = usePostApiArrivalsIdDepart()

  return (
    <div className="list-action-group d-inline-flex gap-1">
      {arrival.action === 'checkIn' && (
        <Button type="button" variant="outline" size="sm" onClick={() => open({ kind: 'checkIn', arrival })}>
          A sosit
        </Button>
      )}
      {arrival.action === 'dock' && (
        <Button type="button" variant="outline" size="sm" onClick={() => open({ kind: 'dock', arrival })}>
          La rampă
        </Button>
      )}
      {arrival.action === 'receive' && (
        <Button asChild size="sm">
          <Link to="/inbound/receive/$id" params={{ id: arrival.id }}>
            Recepție
          </Link>
        </Button>
      )}
      {arrival.action === 'depart' && (
        <StepButton
          variant="outline"
          size="sm"
          onRun={async () => {
            await depart.mutateAsync({ id: arrival.id })
            return `${arrival.number}: camionul a plecat.`
          }}
        >
          A plecat
        </StepButton>
      )}
      {arrival.action === 'details' && (
        <Button asChild variant="outline" size="sm">
          <Link to="/inbound/receive/$id" params={{ id: arrival.id }}>
            Detalii
          </Link>
        </Button>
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
      meta: { className: 'd-none d-sm-table-cell', cellClassName: 'mono d-none d-sm-table-cell' },
      cell: ({ row }) => slotOf(row.original),
    }),
    column.accessor('number', {
      header: 'Aviz',
      cell: ({ row: { original: arrival } }) => (
        <>
          {arrival.received ? (
            <Link to="/inbound/receive/$id" params={{ id: arrival.id }} className="mono fw-medium" aria-label={`Detalii recepție ${arrival.number}`}>
              {arrival.number}
            </Link>
          ) : (
            <span className="mono fw-medium">{arrival.number}</span>
          )}
          <div className="list-identity-detail d-sm-none">
            <div>{arrival.supplier}</div>
            <div className="list-identity-meta cell-muted">
              <span className="mono">{slotOf(arrival)}</span>
              {arrival.dock && <span>Rampa {arrival.dock}</span>}
              {arrival.plate && <span className="mono">{arrival.plate}</span>}
            </div>
            <StatusChip title={arrival.state.title} tone={arrival.state.tone} />
          </div>
        </>
      ),
    }),
    column.accessor('supplier', {
      header: 'Furnizor',
      meta: { className: 'd-none d-sm-table-cell' },
      cell: (info) => (
        <span className="cell-clip" title={info.getValue()}>
          {info.getValue()}
        </span>
      ),
    }),
    column.accessor('plate', { header: 'Nr. auto', meta: { cellClassName: 'mono' }, cell: (info) => info.getValue() ?? '—' }),
    column.accessor('dock', { header: 'Rampa', meta: { className: 'num' }, cell: (info) => info.getValue() ?? '—' }),
    column.accessor('products', { header: 'Produse', meta: { className: 'num' }, cell: (info) => formatNumber(info.getValue()) }),
    column.accessor('state', { header: 'Stare', cell: (info) => <StatusChip title={info.getValue().title} tone={info.getValue().tone} /> }),
    column.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: 'list-row-actions' },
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
    <div className="list-page list-with-status">
      <title>Sosiri · Logistics</title>
      <StatusMenu statuses={arrivals.statuses} chosen={arrivals.status ?? null} total={arrivals.total} label="Stările sosirilor" />

      <section className="list-panel list-panel-compact app-card" aria-label="Lista sosirilor">
        <form
          key={JSON.stringify(search)}
          className="list-filters list-filters-compact"
          onSubmit={filter}
          onChange={(event) => event.target instanceof HTMLSelectElement && event.currentTarget.requestSubmit()}
          aria-label="Filtre pentru sosiri"
        >
          <div className="list-filter list-search">
            <label htmlFor="arrivals-query">Căutare</label>
            <Input
              size="sm"
              type="search"
              id="arrivals-query"
              name="q"
              defaultValue={search.q ?? ''}
              placeholder="Aviz, furnizor sau număr auto"
            />
          </div>
          <div className="list-filter">
            <label id="arrivals-date-label" htmlFor="arrivals-date">Ziua</label>
            <DateField id="arrivals-date" name="date" value={arrivals.date} />
          </div>
          <StatusFilter id="arrivals-status" statuses={arrivals.statuses} chosen={arrivals.status ?? null} total={arrivals.total} />
          <div className="list-filter-actions">
            <Button type="submit" size="sm">
              Caută
            </Button>
            {search.q && (
              <Button asChild variant="outline" size="sm">
                <Link to="/inbound" search={{ date: arrivals.date, status: arrivals.status ?? undefined }}>
                  Resetează filtrele
                </Link>
              </Button>
            )}
          </div>
        </form>

        <DataTable
          tableClassName="table table-striped table-hover align-middle app-table inbound-table list-actions-compact"
          columns={columns}
          data={arrivals.arrivals}
          rowId={idOf}
          label="Tabel sosiri"
          empty={arrivals.total === 0 ? 'Niciun aviz pentru ziua aleasă. Avizele vin de la furnizori, prin ERP.' : 'Nicio sosire pentru filtrele alese.'}
        />

        <footer className="list-footer">
          <span className="small text-body-secondary">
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
