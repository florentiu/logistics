import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState, type FormEvent } from 'react'
import { useGetApiProductsSuspense, type ProductListEntry, type ProductSheetResponse } from '../api/generated.ts'
import { apiAddress } from '../api/http.ts'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { formatNumber, rangeOf } from '../ui/format.ts'
import { Pager } from '../ui/pager.tsx'
import { StatusChip } from '../ui/statuses.tsx'
import { ImportDialog, SheetDialog } from './product-dialogs.tsx'
import { Input } from '../components/ui/input.tsx'

const route = getRouteApi('/_app/warehouse/products')

const column = createColumnHelper<ListFeatures, ProductListEntry>()
const codeOf = (product: ProductListEntry) => product.sheet.code
const known = (value: number | null, show: (value: number) => string) => (value === null ? '—' : show(value))

/** Coloanele tabelului; pe ecran îngust rămân produsul (cu rezumatul fișei) și „Fișa”. */
function columnsFor(edit: (sheet: ProductSheetResponse) => void) {
  return column.columns([
    column.accessor('sheet', {
      id: 'product',
      header: 'Produs',
      cell: ({ row: { original: product } }) => (
        <div className="quantity-product">
          <strong>{product.sheet.name}</strong>
          <span className="quantity-meta">
            <span className="mono">{product.sheet.code}</span>
            {product.useful ? '' : ' · fără măsuri'}
          </span>
          {product.useful && <span className="quantity-meta d-md-none">{product.sheet.summary}</span>}
        </div>
      ),
    }),
    column.accessor((product) => product.sheet.unit, { id: 'unit', header: 'UM', meta: { className: 'd-none d-sm-table-cell' } }),
    column.accessor('size', { header: 'Paletul plin', meta: { className: 'd-none d-md-table-cell' }, cell: (info) => info.getValue() ?? '—' }),
    column.accessor((product) => product.sheet.palletWeight, {
      id: 'weight',
      header: 'Greutate palet',
      meta: { className: 'd-none d-md-table-cell num mono' },
      cell: (info) => known(info.getValue(), (kg) => `${formatNumber(kg)} kg`),
    }),
    column.accessor((product) => product.sheet.perPallet, {
      id: 'perPallet',
      header: 'Pe palet',
      meta: { className: 'd-none d-md-table-cell num mono' },
      cell: (info) => known(info.getValue(), formatNumber),
    }),
    column.accessor('rotation', {
      header: () => <span title="Din ce lot și de pe ce raft se culege întâi">Rotație</span>,
      meta: { className: 'd-none d-lg-table-cell quantity-meta' },
      cell: ({ row: { original: product } }) => (
        <span title={product.rotation.title}>
          {product.ownRotation ? (
            <StatusChip title={product.rotation.label} tone="accent" />
          ) : (
            <span className="cell-muted">{product.rotation.label} (implicit)</span>
          )}
        </span>
      ),
    }),
    column.accessor('inStock', {
      header: 'În stoc',
      meta: { className: 'd-none d-sm-table-cell num mono' },
      cell: (info) => (info.getValue() > 0 ? formatNumber(info.getValue()) : '—'),
    }),
    column.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: 'list-row-actions' },
      cell: ({ row: { original: product } }) => (
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => edit(product.sheet)}
          aria-label={`Fișa produsului ${product.sheet.name} (${product.sheet.code})`}
        >
          Fișa
        </Button>
      ),
    }),
  ])
}

/**
 * Produse: fișele produselor (paletul plin, greutatea, bucățile pe palet, rotația), din care se socotește cât
 * încape pe o locație, cu „doar fără măsuri”; fișa se schimbă din fereastră, multe deodată prin CSV.
 */
export function ProductsPage() {
  const search = route.useSearch()
  const { data: products } = useGetApiProductsSuspense(search) // încărcate deja de rută
  const navigate = route.useNavigate()
  const [editing, setEditing] = useState<ProductSheetResponse | null>(null)
  const [importing, setImporting] = useState(false)
  const columns = useMemo(() => columnsFor(setEditing), [])
  const summary =
    products.found === products.total
      ? `${formatNumber(products.total)} produse`
      : `${formatNumber(products.found)} din ${formatNumber(products.total)} produse`

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    void navigate({ search: { q: String(form.get('q') ?? '').trim() || undefined, missing: form.get('missing') ? true : undefined } })
  }

  return (
    <div className="products-page list-page">
      <title>Produse · Logistics</title>
      <TitleActions>
        <Button asChild variant="outline" size="sm">
          <a
            href={apiAddress('/api/products.csv')}
            download
            title="Toate produsele, de completat în Excel și de importat înapoi"
          >
            Exportă CSV
          </a>
        </Button>
        <Button type="button" size="sm" onClick={() => setImporting(true)} aria-haspopup="dialog">
          Importă CSV
        </Button>
      </TitleActions>
      <section className="list-panel app-card" aria-label="Lista produselor">
        <form
          key={JSON.stringify(search)}
          className="list-filters list-filters-inline"
          onSubmit={filter}
          onChange={(event) => event.target instanceof HTMLInputElement && event.target.type === 'checkbox' && event.currentTarget.requestSubmit()}
          aria-label="Filtre pentru produse"
        >
          <div className="list-filter list-search">
            <label htmlFor="products-query">Căutare</label>
            <Input
              size="sm"
              type="search"
              id="products-query"
              name="q"
              defaultValue={search.q ?? ''}
              placeholder="Cod sau denumire"
            />
          </div>
          <div className="form-check form-switch list-filter-check">
            <input
              className="form-check-input"
              id="products-missing"
              type="checkbox"
              role="switch"
              name="missing"
              value="true"
              defaultChecked={search.missing === true}
            />
            <label className="form-check-label" htmlFor="products-missing">
              Doar fără măsuri ({formatNumber(products.missing)})
            </label>
          </div>
          <div className="list-filter-actions">
            <Button type="submit" size="sm">
              Caută
            </Button>
            {(search.q || search.missing) && (
              <Button asChild variant="outline" size="sm">
                <Link to="/warehouse/products">
                  Resetează filtrele
                </Link>
              </Button>
            )}
          </div>
        </form>

        <DataTable
          tableClassName="table table-striped table-hover align-middle app-table products-table"
          columns={columns}
          data={products.products}
          rowId={codeOf}
          label="Tabel produse"
          empty={products.total === 0 ? 'Niciun produs încă: apar aici cele din stoc și cele importate din CSV.' : 'Niciun produs pentru filtrele alese.'}
        />

        <footer className="list-footer">
          <span className="small text-body-secondary">
            {rangeOf(products.page, products.perPage, products.found)}
            {summary}
          </span>
          <Pager page={products.page} lastPage={Math.max(Math.ceil(products.found / products.perPage), 1)} label="Paginile produselor" />
        </footer>
      </section>

      {editing && <SheetDialog sheet={editing} rotations={products.rotations} standard={products.default} onClose={() => setEditing(null)} />}
      {importing && <ImportDialog rotations={products.rotations} onClose={() => setImporting(false)} />}
    </div>
  )
}
