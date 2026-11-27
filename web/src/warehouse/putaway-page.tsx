import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState, type FormEvent } from 'react'
import { useGetApiStockPutawaySuspense, usePostApiStockPutaway, type PutawayEntry } from '../api/generated.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { dayOf, dayTimeOf, formatNumber, rangeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { Pager } from '../ui/pager.tsx'
import { toast } from '../ui/toast.ts'
import styles from './putaway-page.module.css'

const route = getRouteApi('/_app/warehouse/putaway')

const quantityOf = (item: PutawayEntry, value = item.quantity) => `${formatNumber(value)} ${item.unit}`

/** Pe raftul sugerat nu încape tot: cât încape (restul primește alt raft). */
const fitsOf = (item: PutawayEntry) => (item.room === null ? '' : ` · încap ${quantityOf(item, item.room)}`)

/** Depozitarea unui produs: raftul (cel sugerat, sau altul dintre cele neblocate) și cât se pune pe el. */
function PutawayDialog({ item, racks, onClose }: { item: PutawayEntry; racks: string[]; onClose: () => void }) {
  const putaway = usePostApiStockPutaway()
  const amount = item.room !== null && item.room > 0 ? item.room : item.quantity
  const hint = item.suggested
    ? `Raft sugerat: ${item.suggested}.${item.room !== null ? ` Acolo încap ${quantityOf(item, item.room)}; restul primește alt raft după ce depozitezi.` : ''}`
    : 'Alege un raft disponibil.'

  async function submit(form: FormData) {
    const location = String(form.get('location') ?? '')
      .trim()
      .toUpperCase()
    const quantity = Number(form.get('quantity'))
    await putaway.mutateAsync({ data: { product: item.productCode, quantity, location } })
    toast(`${item.productName}: ${quantityOf(item, quantity)} pe ${location}.`)
  }

  return (
    <ActionDialog title={`Depozitezi ${item.productName}`} submit="Depozitează" onClose={onClose} onSubmit={submit}>
      <p className={styles.available}>
        <span className={list.code}>{item.productCode}</span>
        <span>
          Disponibil în recepție <strong>{quantityOf(item)}</strong>
        </span>
      </p>
      <div className={styles.fields}>
        <label>
          Raftul
          <input
            type="text"
            name="location"
            className={list.code}
            list="putaway-racks"
            defaultValue={item.suggested ?? ''}
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
            required
            autoFocus
          />
        </label>
        <label>
          Cantitatea ({item.unit})
          <input type="number" name="quantity" inputMode="decimal" defaultValue={amount} min={0} max={item.quantity} step="any" required />
        </label>
      </div>
      <datalist id="putaway-racks">
        {racks.map((rack) => (
          <option key={rack} value={rack} />
        ))}
      </datalist>
      <p>{hint}</p>
    </ActionDialog>
  )
}

const column = createColumnHelper<ListFeatures, PutawayEntry>()

/** Coloanele tabelului; pe ecran îngust, cantitatea, raftul sugerat și ora intrării trec sub produs. */
function columnsFor(open: (item: PutawayEntry) => void) {
  return column.columns([
    column.accessor('productName', {
      header: 'Produs',
      cell: ({ row: { original: item } }) => (
        <>
          <strong className={styles.name}>{item.productName}</strong>
          <span className={`${list.meta} ${list.code}`}>{item.productCode}</span>
          {item.expires && <span className={list.meta}>expiră {dayOf(item.expires)}</span>}
          <span className={list.narrow}>
            <span className={list.meta}>
              Disponibil <strong>{quantityOf(item)}</strong>
            </span>
            <span className={list.meta}>{item.suggested ? `Raft sugerat ${item.suggested}${fitsOf(item)}` : 'Niciun raft liber'}</span>
            <span className={list.meta}>În recepție de la {dayTimeOf(item.since)}</span>
          </span>
        </>
      ),
    }),
    column.accessor('quantity', { header: 'Cantitate', meta: { className: `${list.wide} ${list.num} ${styles.quantity}` }, cell: ({ row }) => quantityOf(row.original) }),
    column.accessor('suggested', {
      header: 'Raft sugerat',
      meta: { className: `${list.wide} ${styles.suggested}` },
      cell: ({ row: { original: item } }) => (
        <>
          <span className={list.code}>{item.suggested ?? '— niciun raft liber'}</span>
          {item.room !== null && <span className={styles.fits}>{fitsOf(item)}</span>}
        </>
      ),
    }),
    column.accessor('since', { header: 'În recepție de la', meta: { className: `${list.wide} ${styles.since}` }, cell: (info) => <span className={list.code}>{dayTimeOf(info.getValue())}</span> }),
    column.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: styles.actions },
      cell: ({ row: { original: item } }) => (
        <button type="button" className={list.secondary} onClick={() => open(item)} aria-label={`Depozitează ${item.productName} (${item.productCode})`}>
          Depozitează
        </button>
      ),
    }),
  ])
}

/** Depozitare: ce așteaptă în zona de recepție, cel mai vechi întâi, cu raftul sugerat și „Depozitează”. */
export function PutawayPage() {
  const search = route.useSearch()
  const { data: putaway } = useGetApiStockPutawaySuspense(search) // încărcată deja de rută
  const navigate = route.useNavigate()
  const [placing, setPlacing] = useState<PutawayEntry | null>(null)
  const columns = useMemo(() => columnsFor(setPlacing), [])
  const summary = search.q
    ? `${formatNumber(putaway.found)} din ${formatNumber(putaway.total)} produse de depozitat`
    : putaway.total === 1
      ? 'Un produs așteaptă în zona de recepție'
      : `${formatNumber(putaway.total)} produse așteaptă în zona de recepție`

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const q = String(new FormData(event.currentTarget).get('q') ?? '').trim() || undefined
    void navigate({ search: { q } })
  }

  return (
    <div>
      <title>Depozitare · Logistics</title>
      <section className={list.panel} aria-label="Produse de depozitat">
        <form key={JSON.stringify(search)} className={list.filters} onSubmit={filter} aria-label="Filtre pentru depozitare">
          <div className={`${list.filter} ${list.search}`}>
            <label htmlFor="putaway-query">Căutare</label>
            <input type="search" id="putaway-query" name="q" defaultValue={search.q ?? ''} placeholder="Cod sau denumire produs" />
          </div>
          <div className={list.filterActions}>
            <button type="submit" className={list.primary}>
              Caută
            </button>
            {search.q && (
              <Link to="/warehouse/putaway" className={list.secondary}>
                Resetează filtrele
              </Link>
            )}
          </div>
        </form>

        <DataTable
          columns={columns}
          data={putaway.items}
          label="Tabel depozitare"
          empty={putaway.total === 0 ? 'Nimic de depozitat. Marfa recepționată apare aici până o pui pe un raft.' : 'Niciun produs de depozitat pentru căutarea aleasă.'}
        />

        {putaway.total > 0 && (
          <footer className={list.footer}>
            <span className={list.summary}>
              {rangeOf(putaway.page, putaway.perPage, putaway.found)}
              {summary}
            </span>
            <Pager page={putaway.page} lastPage={Math.max(Math.ceil(putaway.found / putaway.perPage), 1)} label="Paginile depozitării" />
          </footer>
        )}
      </section>

      {placing && <PutawayDialog item={placing} racks={putaway.racks} onClose={() => setPlacing(null)} />}
    </div>
  )
}
