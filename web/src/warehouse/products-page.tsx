import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState, type FormEvent } from 'react'
import { useGetApiProductsSuspense, type ProductListEntry, type ProductSheetResponse } from '../api/generated.ts'
import { apiAddress } from '../api/http.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { formatNumber, rangeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { Pager } from '../ui/pager.tsx'
import { StatusChip } from '../ui/statuses.tsx'
import { ImportDialog, SheetDialog } from './product-dialogs.tsx'
import styles from './products-page.module.css'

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
        <>
          <strong className={styles.name}>{product.sheet.name}</strong>
          <span className={list.meta}>
            <span className={list.code}>{product.sheet.code}</span>
            {product.useful ? '' : ' · fără măsuri'}
          </span>
          {product.useful && <span className={`${list.meta} ${styles.compact}`}>{product.sheet.summary}</span>}
        </>
      ),
    }),
    column.accessor((product) => product.sheet.unit, { id: 'unit', header: 'UM', meta: { className: `${list.wide} ${styles.unitColumn}` } }),
    column.accessor('size', { header: 'Paletul plin', meta: { className: `${styles.medium} ${styles.sizeColumn}` }, cell: (info) => info.getValue() ?? '—' }),
    column.accessor((product) => product.sheet.palletWeight, {
      id: 'weight',
      header: 'Greutate palet',
      meta: { className: `${styles.medium} ${list.num} ${styles.number}` },
      cell: (info) => known(info.getValue(), (kg) => `${formatNumber(kg)} kg`),
    }),
    column.accessor((product) => product.sheet.perPallet, {
      id: 'perPallet',
      header: 'Pe palet',
      meta: { className: `${styles.medium} ${list.num} ${styles.number}` },
      cell: (info) => known(info.getValue(), formatNumber),
    }),
    column.accessor('rotation', {
      header: () => <span title="Din ce lot și de pe ce raft se culege întâi">Rotație</span>,
      meta: { className: `${styles.large} ${styles.rotation}` },
      cell: ({ row: { original: product } }) => (
        <span title={product.rotation.title}>
          {product.ownRotation ? <StatusChip title={product.rotation.label} tone="accent" /> : <span className={styles.none}>{product.rotation.label} (implicit)</span>}
        </span>
      ),
    }),
    column.accessor('inStock', {
      header: 'În stoc',
      meta: { className: `${list.wide} ${list.num} ${styles.number}` },
      cell: (info) => (info.getValue() > 0 ? formatNumber(info.getValue()) : '—'),
    }),
    column.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: styles.actions },
      cell: ({ row: { original: product } }) => (
        <button type="button" className={list.secondary} onClick={() => edit(product.sheet)} aria-label={`Fișa produsului ${product.sheet.name} (${product.sheet.code})`}>
          Fișa
        </button>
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
  const summary = products.found === products.total ? `${formatNumber(products.total)} produse` : `${formatNumber(products.found)} din ${formatNumber(products.total)} produse`

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    void navigate({ search: { q: String(form.get('q') ?? '').trim() || undefined, missing: form.get('missing') ? true : undefined } })
  }

  return (
    <div>
      <title>Produse · Logistics</title>
      <section className={list.panel} aria-label="Lista produselor">
        <form
          key={JSON.stringify(search)}
          className={list.filters}
          onSubmit={filter}
          onChange={(event) => event.target instanceof HTMLInputElement && event.target.type === 'checkbox' && event.currentTarget.requestSubmit()}
          aria-label="Filtre pentru produse"
        >
          <div className={`${list.filter} ${list.search}`}>
            <label htmlFor="products-query">Căutare</label>
            <input type="search" id="products-query" name="q" defaultValue={search.q ?? ''} placeholder="Cod sau denumire" />
          </div>
          <label className={styles.check}>
            <input type="checkbox" role="switch" name="missing" value="true" defaultChecked={search.missing === true} />
            Doar fără măsuri ({formatNumber(products.missing)})
          </label>
          <div className={list.filterActions}>
            <button type="submit" className={list.primary}>
              Caută
            </button>
            {(search.q || search.missing) && (
              <Link to="/warehouse/products" className={list.secondary}>
                Resetează filtrele
              </Link>
            )}
          </div>
          <div className={styles.tools}>
            <a className={list.secondary} href={apiAddress('/api/products.csv')} title="Toate produsele, de completat în Excel și de importat înapoi">
              Exportă CSV
            </a>
            <button type="button" className={list.primary} onClick={() => setImporting(true)} aria-haspopup="dialog">
              Importă CSV
            </button>
          </div>
        </form>

        <DataTable
          columns={columns}
          data={products.products}
          rowId={codeOf}
          label="Tabel produse"
          empty={products.total === 0 ? 'Niciun produs încă: apar aici cele din stoc și cele importate din CSV.' : 'Niciun produs pentru filtrele alese.'}
        />

        <footer className={list.footer}>
          <span className={list.summary}>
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
