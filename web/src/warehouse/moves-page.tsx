import { Link, getRouteApi } from '@tanstack/react-router'
import type { FormEvent } from 'react'
import { useGetApiWarehouseMovesSuspense } from '../api/generated.ts'
import { DateField } from '../ui/date-field.tsx'
import { count, formatNumber, rangeOf, timeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { Pager } from '../ui/pager.tsx'
import styles from './moves-page.module.css'

const route = getRouteApi('/warehouse/moves')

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

        <div className={list.table} role="region" aria-label="Tabel mișcări" tabIndex={0}>
          <table>
            <thead>
              <tr>
                <th scope="col" className={styles.kind}>Mișcare</th>
                <th scope="col">Produs</th>
                <th scope="col" className={`${list.num} ${styles.quantity}`}>Cantitate</th>
                <th scope="col" className={styles.route}>Traseu</th>
                <th scope="col" className={styles.document}>Document și operator</th>
              </tr>
            </thead>
            <tbody>
              {moves.moves.map((move, index) => (
                <tr key={`${move.at}-${index}`}>
                  <td>
                    <span className={list.strong}>{move.kindTitle}</span>
                    <time className={`${list.meta} ${list.code}`} dateTime={move.at}>
                      {timeOf(move.at)}
                    </time>
                  </td>
                  <td>
                    <span className={list.strong}>{move.productName}</span>
                    <span className={`${list.meta} ${list.code}`}>{move.productCode}</span>
                    {move.lot && <span className={list.meta}>{move.lot}</span>}
                  </td>
                  <td className={list.num}>
                    {formatNumber(move.quantity)} {move.unit}
                  </td>
                  <td>{move.route}</td>
                  <td>
                    {move.reference && <span className={`${list.meta} ${list.code}`}>{move.reference}</span>}
                    <span>{move.user}</span>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
          {moves.moves.length === 0 && (
            <div className={list.empty}>{moves.total === 0 ? 'Nicio mișcare de stoc în ziua aleasă.' : 'Nicio mișcare pentru filtrele alese.'}</div>
          )}
        </div>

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
