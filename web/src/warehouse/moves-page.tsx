import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import type { FormEvent } from 'react'
import { useGetApiWarehouseMovesSuspense, type MoveEntry } from '../api/generated.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { DateField } from '../ui/date-field.tsx'
import { count, formatNumber, rangeOf, timeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { Pager } from '../ui/pager.tsx'
import styles from './moves-page.module.css'

const route = getRouteApi('/_app/warehouse/moves')

const column = createColumnHelper<ListFeatures, MoveEntry>()

/** Coloanele registrului: ce arată fiecare și clasa ei (lățimea, alinierea numerelor). */
const columns = column.columns([
  column.accessor('kindTitle', {
    header: 'Mișcare',
    meta: { className: styles.kind },
    cell: ({ row }) => (
      <>
        <span className={list.strong}>{row.original.kindTitle}</span>
        <time className={`${list.meta} ${list.code}`} dateTime={row.original.at}>
          {timeOf(row.original.at)}
        </time>
      </>
    ),
  }),
  column.accessor('productName', {
    header: 'Produs',
    cell: ({ row }) => (
      <>
        <span className={list.strong}>{row.original.productName}</span>
        <span className={`${list.meta} ${list.code}`}>{row.original.productCode}</span>
        {row.original.lot && <span className={list.meta}>{row.original.lot}</span>}
      </>
    ),
  }),
  column.accessor('quantity', {
    header: 'Cantitate',
    meta: { className: `${list.num} ${styles.quantity}` },
    cell: ({ row }) => `${formatNumber(row.original.quantity)} ${row.original.unit}`,
  }),
  column.accessor('route', { header: 'Traseu', meta: { className: styles.route } }),
  column.accessor('user', {
    header: 'Document și operator',
    meta: { className: styles.document },
    cell: ({ row }) => (
      <>
        {row.original.reference && <span className={`${list.meta} ${list.code}`}>{row.original.reference}</span>}
        <span>{row.original.user}</span>
      </>
    ),
  }),
])

/**
 * Mișcări: registrul de stoc al zilei, cele mai noi întâi (intrările din recepție, depozitările,
 * mutările, culegerile, încărcările, ajustările de inventar), cu tipul și căutarea după produs, locație,
 * document sau lot.
 */
export function MovesPage() {
  const search = route.useSearch()
  const { data: moves } = useGetApiWarehouseMovesSuspense(search) // încărcate deja de rută
  const navigate = route.useNavigate()
  const filtered = Boolean(search.q || search.kind)
  const all = moves.total === 1 ? 'O mișcare' : count(moves.total, 'mișcare', 'mișcări')
  const summary = filtered && moves.total > 0 ? `${formatNumber(moves.found)} din ${count(moves.total, 'mișcare', 'mișcări')}` : all

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const value = (name: string) => String(form.get(name) ?? '').trim() || undefined
    void navigate({ search: { date: value('date'), q: value('q'), kind: value('kind') } })
  }

  return (
    <div>
      <title>Mișcări · Logistics</title>
      <section className={list.panel} aria-label="Registrul mișcărilor de stoc">
        <form key={JSON.stringify(search)} className={list.filters} onSubmit={filter} aria-label="Filtre pentru mișcări">
          <div className={`${list.filter} ${list.search}`}>
            <label htmlFor="moves-query">Căutare</label>
            <input type="search" id="moves-query" name="q" defaultValue={search.q ?? ''} placeholder="Produs, locație, aviz, comandă sau lot" />
          </div>
          <div className={list.filter}>
            <label htmlFor="moves-date">Ziua</label>
            <DateField id="moves-date" name="date" value={moves.date} />
          </div>
          <div className={list.filter}>
            <label htmlFor="moves-kind">Tip de mișcare</label>
            <select id="moves-kind" name="kind" defaultValue={search.kind ?? ''}>
              <option value="">Toate tipurile</option>
              {moves.kinds.map((kind) => (
                <option key={kind.value} value={kind.value}>
                  {kind.title}
                </option>
              ))}
            </select>
          </div>
          <div className={list.filterActions}>
            <button type="submit" className={list.primary}>
              Caută
            </button>
            {filtered && (
              <Link to="/warehouse/moves" search={{ date: moves.date }} className={list.secondary}>
                Resetează filtrele
              </Link>
            )}
          </div>
        </form>

        <DataTable
          columns={columns}
          data={moves.moves}
          label="Tabel mișcări"
          empty={moves.total === 0 ? 'Nicio mișcare de stoc în ziua aleasă.' : 'Nicio mișcare pentru filtrele alese.'}
        />

        <footer className={list.footer}>
          <span className={list.summary}>
            {rangeOf(moves.page, moves.perPage, moves.found)}
            {summary}
          </span>
          <Pager page={moves.page} lastPage={Math.max(Math.ceil(moves.found / moves.perPage), 1)} label="Paginile registrului" />
        </footer>
      </section>
    </div>
  )
}
