import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import type { FormEvent } from 'react'
import { useGetApiStockSuspense, type StockProductEntry } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { formatNumber, rangeOf } from '../ui/format.ts'
import { Pager } from '../ui/pager.tsx'
import { Input } from '../components/ui/input.tsx'

const route = getRouteApi('/_app/warehouse/')

const column = createColumnHelper<ListFeatures, StockProductEntry>()
const codeOf = (product: StockProductEntry) => product.code

/** Rafturile unui produs, ca etichete mici: codul și cât e pe el. */
function Racks({ product }: { product: StockProductEntry }) {
  return (
    <span className="stock-places">
      {product.racks.map((rack) => (
        <span key={rack.code} className="stock-place">
          <span className="mono">{rack.code}</span> {formatNumber(rack.quantity)}
        </span>
      ))}
    </span>
  )
}

/** Ce așteaptă în recepție (spre Depozitare) și ce e cules (spre Culegere); „—” când nu e nimic. */
function Receiving({ product }: { product: StockProductEntry }) {
  return product.receiving > 0 ? (
    <Link to="/warehouse/putaway" search={{ q: product.code }} className="status-chip is-warning" title="De depozitat">
      <span className="statusbar-dot" aria-hidden="true" />
      <span className="d-sm-none">În recepție</span> {formatNumber(product.receiving)}
    </Link>
  ) : (
    <span className="cell-muted">—</span>
  )
}

function Dispatch({ product }: { product: StockProductEntry }) {
  return product.dispatch > 0 ? (
    <Link to="/warehouse/picking" title="Culeasă, așteaptă încărcarea">
      <span className="d-sm-none">La expediere</span> {formatNumber(product.dispatch)}
    </Link>
  ) : (
    <span className="cell-muted">—</span>
  )
}

/** Pe ecran îngust, aceleași celule se așază în grila din stilurile stocului. */
const columns = column.columns([
  column.accessor('code', { header: 'Cod', meta: { className: 'd-none d-sm-table-cell', cellClassName: 'stock-code mono fw-medium' } }),
  column.accessor('name', {
    header: 'Produs',
    meta: { cellClassName: 'stock-name' },
    cell: ({ row: { original: product } }) => (
      <>
        {product.name}
        {product.expiry && (
          <span className={`stock-expiry ${product.expiry.tone === 'muted' ? 'cell-muted' : `text-${product.expiry.tone}`}`}>{product.expiry.text}</span>
        )}
      </>
    ),
  }),
  column.accessor('unit', { header: 'UM', meta: { className: 'd-none d-sm-table-cell' } }),
  column.accessor('total', {
    header: 'Total',
    meta: { className: 'num', cellClassName: 'stock-total num fw-medium' },
    cell: ({ row: { original: product } }) => (
      <>
        {formatNumber(product.total)}
        <span className="d-sm-none text-body-secondary fw-normal"> {product.unit}</span>
      </>
    ),
  }),
  column.accessor('receiving', {
    header: 'În recepție',
    meta: {
      className: 'num d-none d-sm-table-cell',
      cellClassName: (product) => (product.receiving > 0 ? 'stock-balance num' : 'stock-balance num d-none d-sm-table-cell'),
    },
    cell: ({ row }) => <Receiving product={row.original} />,
  }),
  column.accessor('dispatch', {
    header: 'La expediere',
    meta: {
      className: 'num d-none d-sm-table-cell',
      cellClassName: (product) => (product.dispatch > 0 ? 'stock-balance num' : 'stock-balance num d-none d-sm-table-cell'),
    },
    cell: ({ row }) => <Dispatch product={row.original} />,
  }),
  column.accessor('racks', {
    header: 'Pe rafturi',
    meta: {
      className: 'd-none d-sm-table-cell',
      cellClassName: (product) => (product.racks.length ? 'stock-racks' : 'stock-racks d-none d-sm-table-cell'),
    },
    cell: ({ row }) => (
      <>
        <span className="stock-racks-label d-sm-none">Pe rafturi</span>
        <Racks product={row.original} />
      </>
    ),
  }),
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
    <div className="stock-page list-page">
      <title>Stoc · Logistics</title>
      <TitleActions>
        <Button asChild variant="outline" size="sm">
          <Link
            to="/warehouse/products"
            title="Laturile, greutatea și bucățile pe palet ale produselor: din ele se socotește cât încape pe o locație"
          >
            Produse
          </Link>
        </Button>
      </TitleActions>
      <section className="list-panel app-card" aria-label="Lista produselor din stoc">
        <form key={JSON.stringify(search)} className="list-filters list-filters-inline" onSubmit={filter} aria-label="Filtre pentru stoc">
          <div className="list-filter list-search">
            <label htmlFor="stock-query">Căutare</label>
            <Input
              size="sm"
              type="search"
              id="stock-query"
              name="q"
              defaultValue={search.q ?? ''}
              placeholder="Cod, produs sau locație"
            />
          </div>
          <div className="list-filter-actions">
            <Button type="submit" size="sm">
              Caută
            </Button>
            {search.q && (
              <Button asChild variant="outline" size="sm">
                <Link to="/warehouse">
                  Resetează filtrele
                </Link>
              </Button>
            )}
          </div>
        </form>

        <DataTable
          tableClassName="table table-striped table-hover align-middle app-table stock-table"
          columns={columns}
          data={stock.products}
          rowId={codeOf}
          label="Tabel stoc"
          emptyClassName="stock-empty text-center cell-muted py-4"
          empty={
            stock.total === 0
              ? 'Stocul e gol. Marfa intră aici la recepția sosirilor, apoi se depozitează pe rafturi.'
              : 'Niciun produs pentru căutarea aleasă.'
          }
        />

        <footer className="list-footer">
          <span className="small text-body-secondary">
            {rangeOf(stock.page, stock.perPage, stock.found)}
            {formatNumber(stock.found)} din {formatNumber(stock.total)} produse
          </span>
          <Pager page={stock.page} lastPage={Math.max(Math.ceil(stock.found / stock.perPage), 1)} label="Paginile stocului" />
        </footer>
      </section>
    </div>
  )
}
