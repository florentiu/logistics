import { zodResolver } from '@hookform/resolvers/zod'
import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState, type FormEvent } from 'react'
import { useForm } from 'react-hook-form'
import type { z } from 'zod'
import { useGetApiStockPutawaySuspense, usePostApiStockPutaway, type PutawayEntry } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { amountOf, controlProps } from '../ui/form.ts'
import { dayOf, dayTimeOf, formatNumber, rangeOf } from '../ui/format.ts'
import { Pager } from '../ui/pager.tsx'
import { toast } from '../ui/toast.ts'
import { putawaySchema } from './step-schemas.ts'
import { Input } from '../components/ui/input.tsx'

const route = getRouteApi('/_app/warehouse/putaway')

const quantityOf = (item: PutawayEntry, value = item.quantity) => `${formatNumber(value)} ${item.unit}`

/** Pe raftul sugerat nu încape tot: cât încape (restul primește alt raft). */
const fitsOf = (item: PutawayEntry) => (item.room === null ? '' : ` · încap ${quantityOf(item, item.room)}`)

/** Depozitarea unui produs: raftul (cel sugerat, sau altul dintre cele neblocate) și cât se pune pe el. */
function PutawayDialog({ item, racks, onClose }: { item: PutawayEntry; racks: string[]; onClose: () => void }) {
  const putaway = usePostApiStockPutaway()
  const amount = item.room !== null && item.room > 0 ? item.room : item.quantity
  const schema = useMemo(() => putawaySchema(item), [item])
  const form = useForm<z.input<typeof schema>, unknown, z.output<typeof schema>>({
    resolver: zodResolver(schema),
    defaultValues: { location: item.suggested ?? '', quantity: amount },
  })
  const { errors } = form.formState
  const hint = item.suggested
    ? `Raft sugerat: ${item.suggested}.${item.room !== null ? ` Acolo încap ${quantityOf(item, item.room)}; restul primește alt raft după ce depozitezi.` : ''}`
    : 'Alege un raft disponibil.'

  async function submit({ location, quantity }: z.output<typeof schema>) {
    await putaway.mutateAsync({ data: { product: item.productCode, quantity, location } })
    toast(`${item.productName}: ${quantityOf(item, quantity)} pe ${location}.`)
  }

  return (
    <ActionDialog title={`Depozitezi ${item.productName}`} submit="Depozitează" onClose={onClose} form={form} onSubmit={submit}>
      <p className="putaway-available">
        <span className="mono">{item.productCode}</span>
        <span>
          Disponibil în recepție <strong>{quantityOf(item)}</strong>
        </span>
      </p>
      <div className="putaway-fields">
        <label>
          Raftul
          <Input
            className="mono"
            type="text"
            {...controlProps('location', errors)}
            list="putaway-racks"
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
            required
            data-autofocus=""
            {...form.register('location')}
          />
          <FieldMessage path="location" errors={errors} />
        </label>
        <label>
          Cantitatea ({item.unit})
          <Input
            {...controlProps('quantity', errors)}
            type="number"
            inputMode="decimal"
            min={0}
            max={item.quantity}
            step="any"
            required
            {...form.register('quantity', { setValueAs: amountOf })}
          />
          <FieldMessage path="quantity" errors={errors} />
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
          <strong className="quantity-product">{item.productName}</strong>
          <span className="quantity-meta mono">{item.productCode}</span>
          {item.expires && <span className="quantity-meta">expiră {dayOf(item.expires)}</span>}
          <span className="d-sm-none">
            <span className="quantity-meta">
              Disponibil <strong>{quantityOf(item)}</strong>
            </span>
            <span className="quantity-meta">{item.suggested ? `Raft sugerat ${item.suggested}${fitsOf(item)}` : 'Niciun raft liber'}</span>
            <span className="quantity-meta">În recepție de la {dayTimeOf(item.since)}</span>
          </span>
        </>
      ),
    }),
    column.accessor('quantity', { header: 'Cantitate', meta: { className: 'd-none d-sm-table-cell num' }, cell: ({ row }) => quantityOf(row.original) }),
    column.accessor('suggested', {
      header: 'Raft sugerat',
      meta: { className: 'd-none d-sm-table-cell mono' },
      cell: ({ row: { original: item } }) => (
        <>
          <span className="mono">{item.suggested ?? '— niciun raft liber'}</span>
          {item.room !== null && <span className="cell-muted small">{fitsOf(item)}</span>}
        </>
      ),
    }),
    column.accessor('since', {
      header: 'În recepție de la',
      meta: { className: 'd-none d-sm-table-cell' },
      cell: (info) => <span className="mono">{dayTimeOf(info.getValue())}</span>,
    }),
    column.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: 'list-row-actions' },
      cell: ({ row: { original: item } }) => (
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => open(item)}
          aria-label={`Depozitează ${item.productName} (${item.productCode})`}
        >
          Depozitează
        </Button>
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
    <div className="putaway-page list-page">
      <title>Depozitare · Logistics</title>
      <section className="list-panel app-card" aria-label="Produse de depozitat">
        <form key={JSON.stringify(search)} className="list-filters list-filters-inline" onSubmit={filter} aria-label="Filtre pentru depozitare">
          <div className="list-filter list-search">
            <label htmlFor="putaway-query">Căutare</label>
            <Input
              size="sm"
              type="search"
              id="putaway-query"
              name="q"
              defaultValue={search.q ?? ''}
              placeholder="Cod sau denumire produs"
            />
          </div>
          <div className="list-filter-actions">
            <Button type="submit" size="sm">
              Caută
            </Button>
            {search.q && (
              <Button asChild variant="outline" size="sm">
                <Link to="/warehouse/putaway">
                  Resetează filtrele
                </Link>
              </Button>
            )}
          </div>
        </form>

        <DataTable
          tableClassName="table table-striped table-hover align-middle app-table putaway-table"
          columns={columns}
          data={putaway.items}
          label="Tabel depozitare"
          empty={
            putaway.total === 0
              ? 'Nimic de depozitat. Marfa recepționată apare aici până o pui pe un raft.'
              : 'Niciun produs de depozitat pentru căutarea aleasă.'
          }
        />

        {putaway.total > 0 && (
          <footer className="list-footer">
            <span className="small text-body-secondary">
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
