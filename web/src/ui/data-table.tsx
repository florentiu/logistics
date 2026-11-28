import { tableFeatures, useTable, type CellData, type RowData, type TableFeatures, type TableOptions } from '@tanstack/react-table'
import type { ReactNode } from 'react'

// Tabelul unei liste: TanStack Table face din coloane capul tabelului și celulele fiecărui rând, iar aici
// e doar marcajul lor. Paginile și filtrele sunt ale serverului, deci tabelul are doar nucleul.
const features = tableFeatures({})

/** Pentru coloanele unei liste: createColumnHelper<ListFeatures, Rând>(). */
export type ListFeatures = typeof features

declare module '@tanstack/react-table' {
  interface ColumnMeta<in out TFeatures extends TableFeatures, in out TData extends RowData, TValue extends CellData = CellData> {
    /** Clasa coloanei, pe capul ei și pe fiecare celulă: lățimea, alinierea numerelor. */
    className?: string
    cellClassName?: string | ((row: TData) => string)
  }
}

type Props<TData extends RowData> = {
  tableClassName: string
  regionClassName?: string
  columns: TableOptions<ListFeatures, TData>['columns']
  data: TData[]
  /** Cheia rândului; fără ea, poziția lui în listă (pentru rândurile fără un cod al lor). */
  rowId?: (row: TData) => string
  /** Clasa unui rând (de pildă, unul oprit, mai șters). */
  rowClassName?: (row: TData) => string | undefined
  /** Numele tabelului, pentru cititoarele de ecran. */
  label: string
  /** Ce scrie când nu e niciun rând. */
  empty: ReactNode
  emptyClassName?: string
}

/** Tabelul unei liste, cu derulare proprie; capul și celulele vin din coloane. */
export function DataTable<TData extends RowData>({
  tableClassName,
  regionClassName = 'list-table',
  columns,
  data,
  rowId,
  rowClassName,
  label,
  empty,
  emptyClassName = 'list-empty text-center cell-muted py-4',
}: Props<TData>) {
  const table = useTable({ features, columns, data, getRowId: rowId })

  return (
    <div className={regionClassName} role="region" aria-label={label} tabIndex={0}>
      <table className={tableClassName} role="table">
        <thead role="rowgroup">
          {table.getHeaderGroups().map((group) => (
            <tr key={group.id} role="row">
              {group.headers.map((header) => (
                <th key={header.id} scope="col" role="columnheader" className={header.column.columnDef.meta?.className}>
                  <table.FlexRender header={header} />
                </th>
              ))}
            </tr>
          ))}
        </thead>
        <tbody role="rowgroup">
          {data.length === 0 && empty && (
            <tr role="row">
              <td role="cell" colSpan={columns.length} className={emptyClassName}>
                {empty}
              </td>
            </tr>
          )}
          {table.getRowModel().rows.map((row) => (
            <tr key={row.id} role="row" className={rowClassName?.(row.original)}>
              {row.getAllCells().map((cell) => {
                const meta = cell.column.columnDef.meta
                const className = typeof meta?.cellClassName === 'function' ? meta.cellClassName(row.original) : (meta?.cellClassName ?? meta?.className)
                return (
                  <td key={cell.id} role="cell" className={className}>
                    <table.FlexRender cell={cell} />
                  </td>
                )
              })}
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
