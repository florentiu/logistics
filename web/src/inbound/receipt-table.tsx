import { createColumnHelper } from '@tanstack/react-table'
import { useState } from 'react'
import type { ArrivalLineEntry, ArrivalResponse } from '../api/generated.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { formatNumber } from '../ui/format.ts'

const column = createColumnHelper<ListFeatures, ArrivalLineEntry>()
const codeOf = (line: ArrivalLineEntry) => line.code
const received = (line: ArrivalLineEntry) => (line.received === null ? '—' : formatNumber(line.received))

/** Coloanele produselor recepționate; pe ecran îngust, codul, cantitățile și diferența trec sub produs. */
const columns = column.columns([
  column.accessor('code', { header: 'Cod', meta: { className: 'd-none d-sm-table-cell' }, cell: (info) => <span className="mono">{info.getValue()}</span> }),
  column.accessor('name', {
    header: 'Produs',
    cell: ({ row: { original: line } }) => (
      <>
        <span className="receipt-product-name">{line.name}</span>
        {line.lots.map((lot) => (
          <span key={lot.title} className="receipt-lot quantity-meta">
            {lot.title} · {formatNumber(lot.quantity)} {line.unit}
          </span>
        ))}
        <div className="receipt-product-summary d-sm-none">
          <span className="quantity-meta mono">{line.code}</span>
          <dl className="receipt-quantities">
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
          {line.issue && <span className={'receipt-issue text-danger'}>{line.issue}</span>}
        </div>
      </>
    ),
  }),
  column.accessor('unit', { header: 'UM', meta: { className: 'd-none d-sm-table-cell' } }),
  column.accessor('expected', { header: 'Anunțat', meta: { className: 'd-none d-sm-table-cell num' }, cell: (info) => formatNumber(info.getValue()) }),
  column.accessor('received', { header: 'Primit', meta: { className: 'd-none d-sm-table-cell num' }, cell: ({ row }) => received(row.original) }),
  column.accessor('damaged', { header: 'Deteriorat', meta: { className: 'd-none d-sm-table-cell num' }, cell: (info) => formatNumber(info.getValue()) }),
  column.accessor('issue', {
    header: 'Diferență',
    meta: { className: 'd-none d-sm-table-cell receipt-issue text-danger' },
    cell: (info) => <span className={info.getValue() ? 'receipt-issue text-danger' : 'cell-muted'}>{info.getValue() ?? '—'}</span>,
  }),
])

/** Ce a venit, după recepție (sau nimic, înainte): produsele avizului, cu „Doar diferențele”. */
export function ReceiptTable({ arrival }: { arrival: ArrivalResponse }) {
  const [onlyIssues, setOnlyIssues] = useState(false)
  const hasIssues = arrival.lines.some((line) => line.issue)
  const lines = onlyIssues ? arrival.lines.filter((line) => line.issue) : arrival.lines

  return (
    <section className="app-card" aria-labelledby="receipt-title">
      <header className="app-card-head">
        <h2 id="receipt-title">Produse</h2>
        <span className="small text-body-secondary" role="status" aria-label="Produse afișate">
          {formatNumber(lines.length)}
        </span>
        {hasIssues && (
          <label className="form-check form-switch receipt-filter ms-auto mb-0">
            <input
              className="form-check-input"
              type="checkbox"
              role="switch"
              checked={onlyIssues}
              onChange={(event) => setOnlyIssues(event.target.checked)}
              aria-controls="receipt-lines"
            />
            <span className="form-check-label">Doar diferențele</span>
          </label>
        )}
      </header>
      {arrival.lines.length === 0 ? (
        <p className="text-center cell-muted m-0 p-4">Avizul nu are linii de produs.</p>
      ) : (
        <div id="receipt-lines">
          <DataTable
            regionClassName="table-scroll"
            tableClassName="table align-middle app-table receive-table"
            columns={columns}
            data={lines}
            rowId={codeOf}
            label="Produsele avizului"
            empty=""
          />
        </div>
      )}
    </section>
  )
}
