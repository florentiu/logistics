import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import type { FormEvent } from 'react'
import { useGetApiHistorySuspense, type HistoryEntryResponse } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { DateField } from '../ui/date-field.tsx'
import { count, rangeOf, timeOf } from '../ui/format.ts'
import { Pager } from '../ui/pager.tsx'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'

const route = getRouteApi('/_app/history')

const column = createColumnHelper<ListFeatures, HistoryEntryResponse>()

/** Coloanele jurnalului: ce arată fiecare și clasa ei (lățimea). */
const columns = column.columns([
  column.accessor('actionTitle', {
    header: 'Acțiune',
    meta: { className: 'history-action', cellClassName: '' },
    cell: ({ row }) => (
      <>
        <span className="fw-semibold">{row.original.actionTitle}</span>
        <time className="history-meta mono" dateTime={row.original.at}>
          {timeOf(row.original.at, true)}
        </time>
        <span className="history-meta d-md-none">{row.original.actor}</span>
      </>
    ),
  }),
  column.accessor('subject', {
    header: 'Referință',
    meta: { className: 'history-reference d-none d-md-table-cell', cellClassName: 'd-none d-md-table-cell' },
    cell: (info) => <span className="mono fw-medium">{info.getValue()}</span>,
  }),
  column.accessor('actor', { header: 'Utilizator', meta: { className: 'history-actor d-none d-md-table-cell', cellClassName: 'd-none d-md-table-cell' } }),
  column.accessor('description', {
    header: () => (
      <>
        <span className="d-none d-md-inline">Detalii</span>
        <span className="d-md-none">Referință și detalii</span>
      </>
    ),
    cell: ({ row }) => (
      <>
        <span className="history-subject mono fw-medium d-md-none">{row.original.subject}</span>
        <span className="history-description">{row.original.description}</span>
      </>
    ),
  }),
])

/** Istoric: cine a făcut ce și când, în ziua aleasă, cu căutarea după referință și tipul acțiunii. */
export function HistoryPage() {
  const search = route.useSearch()
  const { data: history } = useGetApiHistorySuspense(search) // încărcate deja de rută
  const navigate = route.useNavigate()
  const filtered = Boolean(search.q || search.action)

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const value = (name: string) => String(form.get(name) ?? '').trim() || undefined
    void navigate({ search: { date: value('date'), q: value('q'), action: value('action') } })
  }

  return (
    <div className="history-page list-page">
      <title>Istoric · Logistics</title>
      <section className="list-panel app-card" aria-label="Jurnalul operațiunilor">
        <form key={JSON.stringify(search)} className="list-filters history-filters" onSubmit={filter} aria-label="Filtre pentru istoric">
          <div className="list-filter list-search">
            <label htmlFor="history-query">Referință</label>
            <Input
              size="sm"
              type="search"
              id="history-query"
              name="q"
              defaultValue={search.q ?? ''}
              placeholder="Comandă, aviz, colet sau locație"
            />
          </div>
          <div className="list-filter">
            <label id="history-date-label" htmlFor="history-date">Ziua</label>
            <DateField id="history-date" name="date" value={history.date} />
          </div>
          <div className="list-filter">
            <label htmlFor="history-action">Tip de acțiune</label>
            <NativeSelect size="sm" id="history-action" name="action" defaultValue={search.action ?? ''}>
              <option value="">Toate acțiunile</option>
              {history.actions.map((action) => (
                <option key={action.value} value={action.value}>
                  {action.title}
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
                <Link to="/history" search={{ date: history.date }}>
                  Resetează filtrele
                </Link>
              </Button>
            )}
          </div>
        </form>

        <DataTable
          tableClassName="table table-striped table-hover app-table history-table"
          columns={columns}
          data={history.entries}
          label="Tabel istoric"
          empty={filtered ? 'Nicio acțiune pentru filtrele alese.' : 'Nicio acțiune în ziua aleasă.'}
        />

        <footer className="list-footer">
          <span className="small text-body-secondary">
            {rangeOf(history.page, history.perPage, history.total)}
            {count(history.total, 'acțiune', 'acțiuni')}
          </span>
          <Pager page={history.page} lastPage={Math.max(Math.ceil(history.total / history.perPage), 1)} label="Paginile istoricului" />
        </footer>
      </section>
    </div>
  )
}
