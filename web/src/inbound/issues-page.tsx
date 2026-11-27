import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState, type FormEvent } from 'react'
import { useGetApiArrivalsIssuesSuspense, usePostApiArrivalsIdResolve, type IssueEntry } from '../api/generated.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { count, dayTimeOf, formatNumber, rangeOf } from '../ui/format.ts'
import { Pager } from '../ui/pager.tsx'
import { toast } from '../ui/toast.ts'

const route = getRouteApi('/_app/inbound/issues')

/** Produsele cu diferențe ale unui aviz: numele și codul, diferența și cât s-a anunțat. */
function IssueLines({ issue }: { issue: IssueEntry }) {
  return (
    <ul className="issue-lines" aria-label="Produse cu diferențe">
      {issue.lines.map((line) => (
        <li key={line.code}>
          <div>
            <strong>{line.name}</strong>
            <span className="quantity-meta mono">{line.code}</span>
          </div>
          <div>
            <span className="text-danger fw-medium">{line.issue}</span>
            <span className="quantity-meta">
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
      <textarea id="issue-note" name="note" className="form-control" rows={3} minLength={3} maxLength={200} required data-autofocus="" />
    </ActionDialog>
  )
}

const column = createColumnHelper<ListFeatures, IssueEntry>()
const idOf = (issue: IssueEntry) => String(issue.id)

function columnsFor(open: (issue: IssueEntry) => void) {
  return column.columns([
    column.accessor('number', {
      header: 'Aviz și furnizor',
      meta: { className: 'issue-aviz' },
      cell: ({ row: { original: issue } }) => (
        <>
          <Link to="/inbound/receive/$id" params={{ id: issue.id }} className="mono fw-medium">
            {issue.number}
          </Link>
          <span className="issue-supplier">{issue.supplier}</span>
          {issue.receivedAt && (
            <time className="quantity-meta mono" dateTime={issue.receivedAt}>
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
      meta: { className: 'list-row-actions' },
      cell: ({ row }) => (
        <button
          type="button"
          className="btn btn-sm btn-outline-secondary"
          onClick={() => open(row.original)}
          aria-label={`Rezolvă avizul ${row.original.number}`}
        >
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
    <div className="issues-page list-page">
      <title>Neconformități · Logistics</title>
      <section className="list-panel app-card" aria-label="Lista neconformităților">
        <form key={JSON.stringify(search)} className="list-filters" onSubmit={filter} aria-label="Caută neconformități">
          <div className="list-filter list-search">
            <label htmlFor="issues-query">Căutare</label>
            <input
              className="form-control form-control-sm"
              type="search"
              id="issues-query"
              name="q"
              defaultValue={search.q ?? ''}
              placeholder="Aviz, furnizor sau produs"
            />
          </div>
          <div className="list-filter-actions">
            <button type="submit" className="btn btn-sm btn-primary">
              Caută
            </button>
            {search.q && (
              <Link to="/inbound/issues" className="btn btn-sm btn-outline-secondary">
                Resetează căutarea
              </Link>
            )}
          </div>
        </form>

        <DataTable
          tableClassName="table table-striped table-hover align-top app-table issues-table"
          columns={columns}
          data={issues.issues}
          rowId={idOf}
          label="Tabel neconformități"
          empty={issues.total === 0 ? 'Nicio diferență nelămurită.' : 'Nicio neconformitate pentru căutarea aleasă.'}
        />

        <footer className="list-footer">
          <span className="small text-body-secondary">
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
