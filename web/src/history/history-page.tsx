import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import type { FormEvent } from 'react'
import { useGetApiHistorySuspense, type HistoryEntryResponse } from '../api/generated.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { DateField } from '../ui/date-field.tsx'
import { count, rangeOf, timeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { Pager } from '../ui/pager.tsx'
import styles from './history-page.module.css'

const route = getRouteApi('/_app/history')

const column = createColumnHelper<ListFeatures, HistoryEntryResponse>()

/** Coloanele jurnalului: ce arată fiecare și clasa ei (lățimea). */
const columns = column.columns([
  column.accessor('actionTitle', {
    header: 'Acțiune',
    meta: { className: styles.action },
    cell: ({ row }) => (
      <>
        <span className={list.strong}>{row.original.actionTitle}</span>
        <time className={list.meta} dateTime={row.original.at}>
          {timeOf(row.original.at, true)}
        </time>
      </>
    ),
  }),
  column.accessor('subject', { header: 'Referință', meta: { className: styles.reference }, cell: (info) => <span className={list.code}>{info.getValue()}</span> }),
  column.accessor('actor', { header: 'Utilizator', meta: { className: styles.actor } }),
  column.accessor('description', { header: 'Detalii', meta: { className: styles.description } }),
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
    <div>
      <title>Istoric · Logistics</title>
      <section className={list.panel} aria-label="Jurnalul operațiunilor">
        <form key={JSON.stringify(search)} className={list.filters} onSubmit={filter} aria-label="Filtre pentru istoric">
          <div className={`${list.filter} ${list.search}`}>
            <label htmlFor="history-query">Referință</label>
            <input type="search" id="history-query" name="q" defaultValue={search.q ?? ''} placeholder="Comandă, aviz, colet sau locație" />
          </div>
          <div className={list.filter}>
            <label htmlFor="history-date">Ziua</label>
            <DateField id="history-date" name="date" value={history.date} />
          </div>
          <div className={list.filter}>
            <label htmlFor="history-action">Tip de acțiune</label>
            <select id="history-action" name="action" defaultValue={search.action ?? ''}>
              <option value="">Toate acțiunile</option>
              {history.actions.map((action) => (
                <option key={action.value} value={action.value}>
                  {action.title}
                </option>
              ))}
            </select>
          </div>
          <div className={list.filterActions}>
            <button type="submit" className={list.primary}>
              Caută
            </button>
            {filtered && (
              <Link to="/history" search={{ date: history.date }} className={list.secondary}>
                Resetează filtrele
              </Link>
            )}
          </div>
        </form>

        <DataTable
          columns={columns}
          data={history.entries}
          label="Tabel istoric"
          empty={filtered ? 'Nicio acțiune pentru filtrele alese.' : 'Nicio acțiune în ziua aleasă.'}
        />

        <footer className={list.footer}>
          <span className={list.summary}>
            {rangeOf(history.page, history.perPage, history.total)}
            {count(history.total, 'acțiune', 'acțiuni')}
          </span>
          <Pager page={history.page} lastPage={Math.max(Math.ceil(history.total / history.perPage), 1)} label="Paginile istoricului" />
        </footer>
      </section>
    </div>
  )
}
