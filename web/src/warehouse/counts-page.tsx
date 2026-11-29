import { Link, useNavigate } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useState } from 'react'
import { useGetApiCountsSuspense, usePostApiCounts, type CountEntry, type CountRowEntry } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { count, dayTimeOf, formatNumber } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { toast } from '../ui/toast.ts'

const idOf = (entry: CountEntry) => String(entry.id)
const racks = (total: number) => count(total, 'raft', 'rafturi')

/**
 * Inventar nou: tot depozitul sau rândurile alese (un rând cu toate rafturile deja la alt inventar nu se poate
 * alege) și, dacă vrei, numărătoarea oarbă. Pornit, se deschide foaia lui.
 */
function StartDialog({ rows, onClose }: { rows: CountRowEntry[]; onClose: () => void }) {
  const start = usePostApiCounts()
  const navigate = useNavigate()
  const [all, setAll] = useState(false)
  const [chosen, setChosen] = useState<string[]>([])
  const [blind, setBlind] = useState(false)

  async function submit() {
    const started = (await start.mutateAsync({ data: { all, rows: all ? [] : chosen, blind } })).count
    toast('Inventarul a pornit: rafturile sunt blocate.')
    if (started.id !== null) void navigate({ to: '/warehouse/locations/counts/$id', params: { id: started.id } })
  }

  return (
    <ActionDialog
      title="Inventar nou"
      submit={rows.length ? 'Pornește inventarul' : undefined}
      ready={all || chosen.length > 0}
      onClose={onClose}
      onSubmit={submit}
    >
      {rows.length === 0 ? (
        <p>Depozitul nu are încă rafturi.</p>
      ) : (
        <>
          <p className="layout-note">
            Rafturile alese se blochează cât se numără: nu se depozitează, nu se culege și nu se mută marfă pe ele sau de pe ele. Un raft cu marfă promisă unei
            liste de culegere nu poate intra: culege-o întâi. Rafturile deja la alt inventar rămân la el.
          </p>
          <label className="form-check count-all">
            <input className="form-check-input" type="checkbox" checked={all} onChange={(event) => setAll(event.target.checked)} />
            Tot depozitul ({racks(rows.reduce((sum, row) => sum + row.racks, 0))})
          </label>
          <fieldset className="count-rows">
            <legend className="layout-note">Sau rândurile:</legend>
            {rows.map((row) => (
              <label key={row.row} className={`count-row${all ? ' is-covered' : ''}${row.counting ? ' is-busy' : ''}`}>
                <input
                  className="form-check-input"
                  type="checkbox"
                  checked={chosen.includes(row.row)}
                  disabled={all || row.counting === row.racks}
                  onChange={(event) => setChosen((previous) => (event.target.checked ? [...previous, row.row] : previous.filter((each) => each !== row.row)))}
                />
                <span className="mono">{row.row}</span>
                <span className="layout-note">
                  {racks(row.racks)}
                  {row.counting > 0 && ` · ${formatNumber(row.counting)} la inventar`}
                </span>
              </label>
            ))}
          </fieldset>
          <label className="form-check">
            <input className="form-check-input" type="checkbox" checked={blind} onChange={(event) => setBlind(event.target.checked)} />
            Numărătoare oarbă: cine numără nu vede cât ar trebui să fie
          </label>
        </>
      )}
    </ActionDialog>
  )
}

/** Inventarul, cu numărul lui (spre foaia lui) și, dacă e cazul, „Oarbă” sau starea. */
function CountName({ entry, status }: { entry: CountEntry; status: boolean }) {
  return (
    <span>
      <Link to="/warehouse/locations/counts/$id" params={{ id: entry.id }} className="mono fw-medium">
        {entry.number}
      </Link>
      {status ? (
        <StatusChip title={entry.statusTitle} tone={entry.status === 'closed' ? 'success' : ''} />
      ) : (
        entry.blind && <StatusChip title="Oarbă" tone="" />
      )}
    </span>
  )
}

const column = createColumnHelper<ListFeatures, CountEntry>()

/** Cele în lucru: cât s-a numărat și cine le-a început. */
const openColumns = column.columns([
  column.accessor('number', { header: 'Inventar', cell: ({ row }) => <CountName entry={row.original} status={false} /> }),
  column.accessor('counted', {
    header: 'Rafturi numărate',
    cell: ({ row: { original: entry } }) => (
      <div className="counts-progress">
        <span className="mono">
          {entry.counted} / {entry.locations}
        </span>
        <div
          className="progress"
          role="progressbar"
          aria-label={`Rafturi numărate din ${entry.number}`}
          aria-valuemin={0}
          aria-valuemax={entry.locations}
          aria-valuenow={entry.counted}
        >
          <div className="progress-bar" style={{ width: `${Math.floor((100 * entry.counted) / Math.max(entry.locations, 1))}%` }} />
        </div>
      </div>
    ),
  }),
  column.accessor('startedAt', {
    header: 'Început',
    meta: { className: 'd-none d-md-table-cell' },
    cell: ({ row: { original: entry } }) => `${dayTimeOf(entry.startedAt)} · ${entry.startedBy}`,
  }),
])

/** Ultimele încheiate: câte rafturi, câte diferențe și cine le-a încheiat. */
const recentColumns = column.columns([
  column.accessor('number', { header: 'Inventar', cell: ({ row }) => <CountName entry={row.original} status /> }),
  column.accessor('locations', { header: 'Rafturi', meta: { className: 'mono' } }),
  column.accessor('differences', {
    header: 'Diferențe',
    meta: { className: 'mono' },
    cell: ({ row: { original: entry } }) => (entry.status === 'closed' ? formatNumber(entry.differences) : '—'),
  }),
  column.accessor('closedAt', {
    header: 'Încheiat',
    meta: { className: 'd-none d-md-table-cell' },
    cell: ({ row: { original: entry } }) => [entry.closedAt ? dayTimeOf(entry.closedAt) : '', entry.closedBy].filter(Boolean).join(' · '),
  }),
])

/** Inventar: cele în lucru (cu cât s-a numărat), ultimele încheiate și „Inventar nou”. */
export function CountsPage() {
  const { data: counts } = useGetApiCountsSuspense() // încărcate deja de rută
  const [starting, setStarting] = useState(false)

  return (
    <div className="counts-page">
      <title>Inventar · Logistics</title>
      <section className="list-panel app-card" aria-labelledby="counts-open">
        <header className="app-card-head">
          <h2 id="counts-open">Inventare în lucru</h2>
          <Button type="button" size="sm" className="ms-auto" onClick={() => setStarting(true)} aria-haspopup="dialog">
            Inventar nou
          </Button>
        </header>
        <DataTable
          tableClassName="table table-hover align-middle app-table counts-table"
          columns={openColumns}
          data={counts.open}
          rowId={idOf}
          label="Inventare în lucru"
          empty="Niciun inventar în lucru. „Inventar nou” blochează rafturile alese cât se numără."
        />
      </section>

      {counts.recent.length > 0 && (
        <section className="list-panel app-card" aria-labelledby="counts-recent">
          <header className="app-card-head">
            <h2 id="counts-recent">Ultimele inventare</h2>
          </header>
          <DataTable
            tableClassName="table table-hover align-middle app-table counts-table"
            columns={recentColumns}
            data={counts.recent}
            rowId={idOf}
            label="Ultimele inventare"
            empty=""
          />
        </section>
      )}

      {starting && <StartDialog rows={counts.rows} onClose={() => setStarting(false)} />}
    </div>
  )
}
