import { createColumnHelper } from '@tanstack/react-table'
import { useState } from 'react'
import type { ArrivalLineEntry, ArrivalResponse } from '../api/generated.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { formatNumber } from '../ui/format.ts'
import list from '../ui/list.module.css'
import styles from './receive-page.module.css'

const column = createColumnHelper<ListFeatures, ArrivalLineEntry>()
const codeOf = (line: ArrivalLineEntry) => line.code
const received = (line: ArrivalLineEntry) => (line.received === null ? '—' : formatNumber(line.received))

/** Coloanele produselor recepționate; pe ecran îngust, codul, cantitățile și diferența trec sub produs. */
const columns = column.columns([
  column.accessor('code', { header: 'Cod', meta: { className: `${list.wide} ${styles.code}` }, cell: (info) => <span className={list.code}>{info.getValue()}</span> }),
  column.accessor('name', {
    header: 'Produs',
    cell: ({ row: { original: line } }) => (
      <>
        <span className={styles.name}>{line.name}</span>
        {line.lots.map((lot) => (
          <span key={lot.title} className={list.meta}>
            {lot.title} · {formatNumber(lot.quantity)} {line.unit}
          </span>
        ))}
        <span className={list.narrow}>
          <span className={`${list.meta} ${list.code}`}>{line.code}</span>
          <dl className={styles.quantities}>
            <div>
              <dt>Anunțat</dt>
              <dd>
                {formatNumber(line.expected)} {line.unit}
              </dd>
            </div>
            <div>
              <dt>Primit</dt>
              <dd>{line.received === null ? '—' : `${received(line)} ${line.unit}`}</dd>
            </div>
            <div>
              <dt>Deteriorat</dt>
              <dd>{line.received === null ? '—' : `${formatNumber(line.damaged)} ${line.unit}`}</dd>
            </div>
          </dl>
          {line.issue && <span className={styles.difference}>{line.issue}</span>}
        </span>
      </>
    ),
  }),
  column.accessor('unit', { header: 'UM', meta: { className: `${list.wide} ${styles.unit}` } }),
  column.accessor('expected', { header: 'Anunțat', meta: { className: `${list.wide} ${list.num} ${styles.quantity}` }, cell: (info) => formatNumber(info.getValue()) }),
  column.accessor('received', { header: 'Primit', meta: { className: `${list.wide} ${list.num} ${styles.quantity}` }, cell: ({ row }) => received(row.original) }),
  column.accessor('damaged', { header: 'Deteriorat', meta: { className: `${list.wide} ${list.num} ${styles.quantity}` }, cell: (info) => formatNumber(info.getValue()) }),
  column.accessor('issue', {
    header: 'Diferență',
    meta: { className: `${list.wide} ${styles.issue}` },
    cell: (info) => <span className={info.getValue() ? styles.difference : styles.none}>{info.getValue() ?? '—'}</span>,
  }),
])

/** Ce a venit, după recepție (sau nimic, înainte): produsele avizului, cu „Doar diferențele”. */
export function ReceiptTable({ arrival }: { arrival: ArrivalResponse }) {
  const [onlyIssues, setOnlyIssues] = useState(false)
  const hasIssues = arrival.lines.some((line) => line.issue)
  const lines = onlyIssues ? arrival.lines.filter((line) => line.issue) : arrival.lines

  return (
    <section className={list.panel} aria-labelledby="receipt-title">
      <header className={styles.head}>
        <h2 id="receipt-title">Produse</h2>
        <span role="status" aria-label="Produse afișate">
          {formatNumber(lines.length)}
        </span>
        {hasIssues && (
          <label className={styles.switch}>
            <input type="checkbox" role="switch" checked={onlyIssues} onChange={(event) => setOnlyIssues(event.target.checked)} aria-controls="receipt-lines" />
            Doar diferențele
          </label>
        )}
      </header>
      <div id="receipt-lines">
        <DataTable columns={columns} data={lines} rowId={codeOf} label="Produsele avizului" empty="Avizul nu are linii de produs." />
      </div>
    </section>
  )
}
