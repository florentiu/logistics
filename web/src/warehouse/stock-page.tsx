import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import type { FormEvent } from 'react'
import { useGetApiStockSuspense, type StockProductEntry } from '../api/generated.ts'
import { AddressLink } from '../shell/address-link.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { formatNumber, rangeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { Pager } from '../ui/pager.tsx'
import { StatusChip } from '../ui/statuses.tsx'
import styles from './stock-page.module.css'

const route = getRouteApi('/warehouse/')

const column = createColumnHelper<ListFeatures, StockProductEntry>()
const codeOf = (product: StockProductEntry) => product.code

/** Rafturile unui produs, ca etichete mici, fiecare spre locația lui. */
function Racks({ product }: { product: StockProductEntry }) {
  return (
    <span className={styles.places}>
      {product.racks.map((rack) => (
        <AddressLink key={rack.code} className={styles.place} href={`/warehouse/locations?q=${encodeURIComponent(rack.code)}`}>
          <span className={list.code}>{rack.code}</span> {formatNumber(rack.quantity)}
        </AddressLink>
      ))}
    </span>
  )
}

/** Ce așteaptă în recepție (spre Depozitare) și ce e cules (spre Culegere); „—” când nu e nimic. */
function Receiving({ product }: { product: StockProductEntry }) {
  return product.receiving > 0 ? (
    <AddressLink href={`/warehouse/putaway?q=${encodeURIComponent(product.code)}`} title="De depozitat">
      <StatusChip title={formatNumber(product.receiving)} tone="warning" />
    </AddressLink>
  ) : (
    <span className={styles.none}>—</span>
  )
}

function Dispatch({ product }: { product: StockProductEntry }) {
  return product.dispatch > 0 ? (
    <AddressLink href="/warehouse/picking" title="Culeasă, așteaptă încărcarea">
      {formatNumber(product.dispatch)}
    </AddressLink>
  ) : (
    <span className={styles.none}>—</span>
  )
}

/** Coloanele tabelului; pe ecran îngust, ce e în recepție, la expediere și pe rafturi trece sub produs. */
const columns = column.columns([
  column.accessor('code', { header: 'Cod', meta: { className: `${list.wide} ${styles.code}` }, cell: (info) => <span className={`${list.code} ${list.strong}`}>{info.getValue()}</span> }),
  column.accessor('name', {
    header: 'Produs',
    cell: ({ row: { original: product } }) => (
      <>
        <span className={styles.name}>{product.name}</span>
        {product.expiry && <span className={`${list.meta} ${styles[product.expiry.tone]}`}>{product.expiry.text}</span>}
        <span className={list.narrow}>
          <span className={`${list.meta} ${list.code}`}>{product.code}</span>
          {product.receiving > 0 && (
            <span className={styles.line}>
              În recepție <Receiving product={product} />
            </span>
          )}
          {product.dispatch > 0 && (
            <span className={styles.line}>
              La expediere <Dispatch product={product} />
            </span>
          )}
          {product.racks.length > 0 && (
            <span className={styles.line}>
              Pe rafturi <Racks product={product} />
            </span>
          )}
        </span>
      </>
    ),
  }),
  column.accessor('unit', { header: 'UM', meta: { className: `${list.wide} ${styles.unit}` } }),
  column.accessor('total', {
    header: 'Total',
    meta: { className: `${list.num} ${styles.total}` },
    cell: ({ row: { original: product } }) => (
      <span className={list.strong}>
        {formatNumber(product.total)}
        <span className={list.narrow}> {product.unit}</span>
      </span>
    ),
  }),
  column.accessor('receiving', { header: 'În recepție', meta: { className: `${list.wide} ${list.num} ${styles.balance}` }, cell: ({ row }) => <Receiving product={row.original} /> }),
  column.accessor('dispatch', { header: 'La expediere', meta: { className: `${list.wide} ${list.num} ${styles.balance}` }, cell: ({ row }) => <Dispatch product={row.original} /> }),
  column.accessor('racks', { header: 'Pe rafturi', meta: { className: list.wide }, cell: ({ row }) => <Racks product={row.original} /> }),
])

/** Stoc: produsele din depozit, cu totalul, ce așteaptă în recepție, ce e cules și pe ce rafturi sunt. */
export function StockPage() {
  const search = route.useSearch()
  const { data: stock } = useGetApiStockSuspense(search) // încărcat deja de rută
  const navigate = route.useNavigate()

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const q = String(new FormData(event.currentTarget).get('q') ?? '').trim() || undefined
    void navigate({ search: { q } })
  }

  return (
    <div>
      <title>Stoc · Logistics</title>
      <section className={list.panel} aria-label="Lista produselor din stoc">
        <form key={JSON.stringify(search)} className={list.filters} onSubmit={filter} aria-label="Filtre pentru stoc">
          <div className={`${list.filter} ${list.search}`}>
            <label htmlFor="stock-query">Căutare</label>
            <input type="search" id="stock-query" name="q" defaultValue={search.q ?? ''} placeholder="Cod, produs sau locație" />
          </div>
          <div className={list.filterActions}>
            <button type="submit" className={list.primary}>
              Caută
            </button>
            {search.q && (
              <Link to="/warehouse" className={list.secondary}>
                Resetează filtrele
              </Link>
            )}
          </div>
          <AddressLink
            href="/warehouse/products"
            className={`${list.secondary} ${styles.products}`}
            title="Laturile, greutatea și bucățile pe palet ale produselor: din ele se socotește cât încape pe o locație"
          >
            Produse
          </AddressLink>
        </form>

        <DataTable
          columns={columns}
          data={stock.products}
          rowId={codeOf}
          label="Tabel stoc"
          empty={stock.total === 0 ? 'Stocul e gol. Marfa intră aici la recepția sosirilor, apoi se depozitează pe rafturi.' : 'Niciun produs pentru căutarea aleasă.'}
        />

        <footer className={list.footer}>
          <span className={list.summary}>
            {rangeOf(stock.page, stock.perPage, stock.found)}
            {formatNumber(stock.found)} din {formatNumber(stock.total)} produse
          </span>
          <Pager page={stock.page} lastPage={Math.max(Math.ceil(stock.found / stock.perPage), 1)} label="Paginile stocului" />
        </footer>
      </section>
    </div>
  )
}
