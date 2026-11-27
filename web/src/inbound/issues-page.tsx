import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState, type FormEvent } from 'react'
import { useGetApiArrivalsIssuesSuspense, usePostApiArrivalsIdResolve, type IssueEntry } from '../api/generated.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { count, dayTimeOf, formatNumber, rangeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { Pager } from '../ui/pager.tsx'
import { toast } from '../ui/toast.ts'
import styles from './issues-page.module.css'

const route = getRouteApi('/_app/inbound/issues')

/** Produsele cu diferențe ale unui aviz: numele și codul, diferența și cât s-a anunțat. */
function IssueLines({ issue }: { issue: IssueEntry }) {
  return (
    <ul className={styles.lines} aria-label="Produse cu diferențe">
      {issue.lines.map((line) => (
        <li key={line.code}>
          <div>
            <strong>{line.name}</strong>
            <span className={`${list.meta} ${list.code}`}>{line.code}</span>
          </div>
          <div>
            <span className={styles.difference}>{line.issue}</span>
            <span className={list.meta}>
              Anunțat {formatNumber(line.expected)} {line.unit}
            </span>
          </div>
        </li>
      ))}
    </ul>
  )
}

/** Cum s-au lămurit diferențele unui aviz: o notă, cu diferențele în fața ochilor. */
function ResolveDialog({ issue, onClose }: { issue: IssueEntry; onClose: () => void }) {
  const resolve = usePostApiArrivalsIdResolve()
  return (
    <ActionDialog
      title={`Rezolvă avizul ${issue.number}`}
      submit="Salvează rezolvarea"
      onClose={onClose}
      onSubmit={async (form) => {
        await resolve.mutateAsync({ id: issue.id, data: { note: String(form.get('note') ?? '').trim() } })
        toast(`${issue.number}: diferențe lămurite.`)
      }}
    >
      <p>{issue.supplier}</p>
      <IssueLines issue={issue} />
      <label htmlFor="issue-note">Cum s-a rezolvat</label>
      <textarea id="issue-note" name="note" className={styles.note} rows={3} minLength={3} maxLength={200} required autoFocus />
    </ActionDialog>
  )
}

const column = createColumnHelper<ListFeatures, IssueEntry>()
const idOf = (issue: IssueEntry) => String(issue.id)

function columnsFor(open: (issue: IssueEntry) => void) {
  return column.columns([
    column.accessor('number', {
      header: 'Aviz și furnizor',
      meta: { className: styles.arrival },
      cell: ({ row: { original: issue } }) => (
        <>
          <Link to="/inbound/receive/$id" params={{ id: issue.id }} className={`${list.code} ${list.strong}`}>
            {issue.number}
          </Link>
          <span className={styles.supplier}>{issue.supplier}</span>
          {issue.receivedAt && (
            <time className={`${list.meta} ${list.code}`} dateTime={issue.receivedAt}>
              {dayTimeOf(issue.receivedAt, true)}
            </time>
          )}
        </>
      ),
    }),
    column.accessor('lines', { header: 'Diferențe la recepție', cell: ({ row }) => <IssueLines issue={row.original} /> }),
    column.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: styles.actions },
      cell: ({ row }) => (
        <button type="button" className={list.secondary} onClick={() => open(row.original)} aria-label={`Rezolvă avizul ${row.original.number}`}>
          Rezolvă
        </button>
      ),
    }),
  ])
}

/** Neconformități: avizele cu lipsuri, surplusuri sau marfă deteriorată încă nelămurite, cu „Rezolvă”. */
export function IssuesPage() {
  const search = route.useSearch()
  const { data: issues } = useGetApiArrivalsIssuesSuspense(search) // încărcate deja de rută
  const navigate = route.useNavigate()
  const [resolving, setResolving] = useState<IssueEntry | null>(null)
  const columns = useMemo(() => columnsFor(setResolving), [])
  const all = count(issues.total, 'sosire', 'sosiri')
  const summary =
    search.q && issues.total > 0
      ? `${formatNumber(issues.found)} din ${all} cu diferențe nelămurite`
      : issues.total === 1
        ? 'O sosire cu diferențe nelămurite'
        : `${all} cu diferențe nelămurite`

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const q = String(new FormData(event.currentTarget).get('q') ?? '').trim() || undefined
    void navigate({ search: { q } })
  }

  return (
    <div>
      <title>Neconformități · Logistics</title>
      <section className={list.panel} aria-label="Lista neconformităților">
        <form key={JSON.stringify(search)} className={list.filters} onSubmit={filter} aria-label="Caută neconformități">
          <div className={`${list.filter} ${list.search}`}>
            <label htmlFor="issues-query">Căutare</label>
            <input type="search" id="issues-query" name="q" defaultValue={search.q ?? ''} placeholder="Aviz, furnizor sau produs" />
          </div>
          <div className={list.filterActions}>
            <button type="submit" className={list.primary}>
              Caută
            </button>
            {search.q && (
              <Link to="/inbound/issues" className={list.secondary}>
                Resetează căutarea
              </Link>
            )}
          </div>
        </form>

        <DataTable
          columns={columns}
          data={issues.issues}
          rowId={idOf}
          label="Tabel neconformități"
          empty={issues.total === 0 ? 'Nicio diferență nelămurită.' : 'Nicio neconformitate pentru căutarea aleasă.'}
        />

        <footer className={list.footer}>
          <span className={list.summary}>
            {rangeOf(issues.page, issues.perPage, issues.found)}
            {summary}
          </span>
          <Pager page={issues.page} lastPage={Math.max(Math.ceil(issues.found / issues.perPage), 1)} label="Paginile neconformităților" />
        </footer>
      </section>

      {resolving && <ResolveDialog issue={resolving} onClose={() => setResolving(null)} />}
    </div>
  )
}
