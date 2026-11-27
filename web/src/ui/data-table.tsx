import { tableFeatures, useTable, type CellData, type RowData, type TableFeatures, type TableOptions } from '@tanstack/react-table'
import type { ReactNode } from 'react'
import list from './list.module.css'

// Tabelul unei liste: TanStack Table face din coloane capul tabelului și celulele fiecărui rând, iar aici
// e doar marcajul lor. Paginile și filtrele sunt ale serverului, deci tabelul are doar nucleul.
const features = tableFeatures({})

/** Pentru coloanele unei liste: createColumnHelper<ListFeatures, Rând>(). */
export type ListFeatures = typeof features

declare module '@tanstack/react-table' {
  interface ColumnMeta<in out TFeatures extends TableFeatures, in out TData extends RowData, TValue extends CellData = CellData> {
    /** Clasa coloanei, pe capul ei și pe fiecare celulă: lățimea, alinierea numerelor. */
    className?: string
  }
}

type Props<TData extends RowData> = {
  columns: TableOptions<ListFeatures, TData>['columns']
  data: TData[]
  /** Cheia rândului; fără ea, poziția lui în listă (pentru rândurile fără un cod al lor). */
  rowId?: (row: TData) => string
  /** Numele tabelului, pentru cititoarele de ecran. */
  label: string
  /** Ce scrie când nu e niciun rând. */
  empty: ReactNode
}

/** Tabelul unei liste, cu derulare proprie; capul și celulele vin din coloane. */
export function DataTable<TData extends RowData>({ columns, data, rowId, label, empty }: Props<TData>) {
  const table = useTable({ features, columns, data, getRowId: rowId })

  return (
    <div className={list.table} role="region" aria-label={label} tabIndex={0}>
      <table>
        <thead>
          {table.getHeaderGroups().map((group) => (
            <tr key={group.id}>
              {group.headers.map((header) => (
                <th key={header.id} scope="col" className={header.column.columnDef.meta?.className}>
                  <table.FlexRender header={header} />
                </th>
              ))}
            </tr>
          ))}
        </thead>
        <tbody>
          {table.getRowModel().rows.map((row) => (
            <tr key={row.id}>
              {row.getAllCells().map((cell) => (
                <td key={cell.id} className={cell.column.columnDef.meta?.className}>
                  <table.FlexRender cell={cell} />
                </td>
              ))}
            </tr>
          ))}
        </tbody>
      </table>
      {data.length === 0 && <div className={list.empty}>{empty}</div>}
    </div>
  )
}
