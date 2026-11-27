import { Link, useNavigate } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useState } from 'react'
import { useGetApiCountsSuspense, usePostApiCounts, type CountEntry, type CountRowEntry } from '../api/generated.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { count, dayTimeOf, formatNumber } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { StatusChip } from '../ui/statuses.tsx'
import { toast } from '../ui/toast.ts'
import styles from './counts.module.css'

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

  async function submit(form: FormData) {
    const started = (await start.mutateAsync({ data: { all, rows: all ? [] : chosen, blind: form.has('blind') } })).count
    toast('Inventarul a pornit: rafturile sunt blocate.')
    if (started.id !== null) void navigate({ to: '/warehouse/locations/counts/$id', params: { id: started.id } })
  }

  return (
    <ActionDialog title="Inventar nou" submit={rows.length ? 'Pornește inventarul' : undefined} ready={all || chosen.length > 0} onClose={onClose} onSubmit={submit}>
      {rows.length === 0 ? (
        <p>Depozitul nu are încă rafturi.</p>
      ) : (
        <>
          <p>
            Rafturile alese se blochează cât se numără: nu se depozitează, nu se culege și nu se mută marfă pe ele sau de pe ele. Un raft cu marfă promisă unei liste de culegere
            nu poate intra: culege-o întâi. Rafturile deja la alt inventar rămân la el.
          </p>
          <label className={styles.check}>
            <input type="checkbox" checked={all} onChange={(event) => setAll(event.target.checked)} />
            Tot depozitul ({racks(rows.reduce((sum, row) => sum + row.racks, 0))})
          </label>
          <fieldset className={styles.rows}>
            <legend>Sau rândurile:</legend>
            {rows.map((row) => (
              <label key={row.row} className={`${styles.row} ${all ? styles.covered : ''}`}>
                <input
                  type="checkbox"
                  checked={chosen.includes(row.row)}
                  disabled={all || row.counting === row.racks}
                  onChange={(event) => setChosen((previous) => (event.target.checked ? [...previous, row.row] : previous.filter((each) => each !== row.row)))}
                />
                <span className={list.code}>{row.row}</span>
                <span className={styles.note}>
                  {racks(row.racks)}
                  {row.counting > 0 && ` · ${formatNumber(row.counting)} la inventar`}
                </span>
              </label>
            ))}
          </fieldset>
          <label className={styles.check}>
            <input type="checkbox" name="blind" />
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
    <span className={styles.name}>
      <Link to="/warehouse/locations/counts/$id" params={{ id: entry.id }} className={`${list.code} ${list.strong}`}>
        {entry.number}
      </Link>
      {status ? <StatusChip title={entry.statusTitle} tone={entry.status === 'closed' ? 'success' : ''} /> : entry.blind && <StatusChip title="Oarbă" tone="" />}
    </span>
  )
}

const column = createColumnHelper<ListFeatures, CountEntry>()

/** Cele în lucru: cât s-a numărat și cine le-a început. */
const openColumns = column.columns([
  column.accessor('number', { header: 'Inventar', meta: { className: styles.number }, cell: ({ row }) => <CountName entry={row.original} status={false} /> }),
  column.accessor('counted', {
    header: 'Rafturi numărate',
    cell: ({ row: { original: entry } }) => (
      <span className={styles.progress}>
        <span className={list.code}>
          {entry.counted} / {entry.locations}
        </span>
        <progress value={entry.counted} max={Math.max(entry.locations, 1)} aria-label={`Rafturi numărate din ${entry.number}`} />
      </span>
    ),
  }),
  column.accessor('startedAt', {
    header: 'Început',
    meta: { className: `${styles.medium} ${styles.when}` },
    cell: ({ row: { original: entry } }) => `${dayTimeOf(entry.startedAt)} · ${entry.startedBy}`,
  }),
])

/** Ultimele încheiate: câte rafturi, câte diferențe și cine le-a încheiat. */
const recentColumns = column.columns([
  column.accessor('number', { header: 'Inventar', meta: { className: styles.number }, cell: ({ row }) => <CountName entry={row.original} status /> }),
  column.accessor('locations', { header: 'Rafturi', meta: { className: list.code } }),
  column.accessor('differences', {
    header: 'Diferențe',
    meta: { className: list.code },
    cell: ({ row: { original: entry } }) => (entry.status === 'closed' ? formatNumber(entry.differences) : '—'),
  }),
  column.accessor('closedAt', {
    header: 'Încheiat',
    meta: { className: `${styles.medium} ${styles.when}` },
    cell: ({ row: { original: entry } }) => [entry.closedAt ? dayTimeOf(entry.closedAt) : '', entry.closedBy].filter(Boolean).join(' · '),
  }),
])

/** Inventar: cele în lucru (cu cât s-a numărat), ultimele încheiate și „Inventar nou”. */
export function CountsPage() {
  const { data: counts } = useGetApiCountsSuspense() // încărcate deja de rută
  const [starting, setStarting] = useState(false)

  return (
    <div className={styles.page}>
      <title>Inventar · Logistics</title>
      <section className={list.panel} aria-labelledby="counts-open">
        <header className={styles.head}>
          <h2 id="counts-open">Inventare în lucru</h2>
          <button type="button" className={list.primary} onClick={() => setStarting(true)} aria-haspopup="dialog">
            Inventar nou
          </button>
        </header>
        <DataTable columns={openColumns} data={counts.open} rowId={idOf} label="Inventare în lucru" empty="Niciun inventar în lucru. „Inventar nou” blochează rafturile alese cât se numără." />
      </section>

      {counts.recent.length > 0 && (
        <section className={list.panel} aria-labelledby="counts-recent">
          <header className={styles.head}>
            <h2 id="counts-recent">Ultimele inventare</h2>
          </header>
          <DataTable columns={recentColumns} data={counts.recent} rowId={idOf} label="Ultimele inventare" empty="" />
        </section>
      )}

      {starting && <StartDialog rows={counts.rows} onClose={() => setStarting(false)} />}
    </div>
  )
}
