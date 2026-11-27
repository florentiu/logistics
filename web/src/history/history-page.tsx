import { Link, getRouteApi } from '@tanstack/react-router'
import type { FormEvent } from 'react'
import styles from './history-page.module.css'

const route = getRouteApi('/history')

const time = new Intl.DateTimeFormat('ro-RO', { timeZone: 'Europe/Bucharest', hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23' })
const count = new Intl.NumberFormat('ro-RO')

/** „1 acțiune”, „3 acțiuni”, „20 de acțiuni”. */
function actions(total: number) {
  if (total === 1) return '1 acțiune'
  return `${count.format(total)} ${total >= 20 ? 'de acțiuni' : 'acțiuni'}`
}

/** Paginile din jurul celei de acum (câte 2 de o parte), cu prima și ultima; null: un gol. */
function pages(page: number, last: number): (number | null)[] {
  const around = []
  for (let p = Math.max(1, page - 2); p <= Math.min(last, page + 2); p++) around.push(p)
  const first = around[0]!
  const final = around[around.length - 1]!
  return [
    ...(first > 1 ? [1, ...(first > 2 ? [null] : [])] : []),
    ...around,
    ...(final < last ? [...(final < last - 1 ? [null] : []), last] : []),
  ]
}

/** Istoric: cine a făcut ce și când, în ziua aleasă, cu căutarea după referință și tipul acțiunii. */
export function HistoryPage() {
  const history = route.useLoaderData()
  const search = route.useSearch()
  const navigate = route.useNavigate()
  const filtered = Boolean(search.q || search.action)
  const lastPage = Math.max(Math.ceil(history.total / history.perPage), 1)
  const from = (history.page - 1) * history.perPage + 1
  const to = Math.min(history.page * history.perPage, history.total)

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const value = (name: string) => String(form.get(name) ?? '').trim() || undefined
    void navigate({ search: { date: value('date'), q: value('q'), action: value('action') } })
  }

  return (
    <main className={styles.page}>
      <title>Istoric · Logistics</title>
      <section className={styles.panel} aria-label="Jurnalul operațiunilor">
        <form key={JSON.stringify(search)} className={styles.filters} onSubmit={filter} aria-label="Filtre pentru istoric">
          <div className={`${styles.filter} ${styles.search}`}>
            <label htmlFor="history-query">Referință</label>
            <input type="search" id="history-query" name="q" defaultValue={search.q ?? ''} placeholder="Comandă, aviz, colet sau locație" />
          </div>
          <div className={styles.filter}>
            <label htmlFor="history-date">Ziua</label>
            <input type="date" id="history-date" name="date" defaultValue={history.date} />
          </div>
          <div className={styles.filter}>
            <label htmlFor="history-action">Tip de acțiune</label>
            <select id="history-action" name="action" defaultValue={search.action ?? ''}>
              <option value="">Toate acțiunile</option>
              {history.actions.map((action) => (
                <option key={action.value} value={action.value}>
                  {action.title}
                </option>
              ))}
            </select>
          </div>
          <div className={styles.filterActions}>
            <button type="submit" className={styles.primary}>
              Caută
            </button>
            {filtered && (
              <Link to="/history" search={{ date: history.date }} className={styles.secondary}>
                Resetează filtrele
              </Link>
            )}
          </div>
        </form>

        <div className={styles.table} role="region" aria-label="Tabel istoric" tabIndex={0}>
          <table>
            <thead>
              <tr>
                <th scope="col" className={styles.action}>Acțiune</th>
                <th scope="col" className={styles.reference}>Referință</th>
                <th scope="col" className={styles.actor}>Utilizator</th>
                <th scope="col">Detalii</th>
              </tr>
            </thead>
            <tbody>
              {history.entries.map((entry, index) => (
                <tr key={`${entry.at}-${index}`}>
                  <td>
                    <span className={styles.strong}>{entry.actionTitle}</span>
                    <time className={styles.meta} dateTime={entry.at}>
                      {time.format(new Date(entry.at))}
                    </time>
                  </td>
                  <td>
                    <span className={styles.code}>{entry.subject}</span>
                  </td>
                  <td>{entry.actor}</td>
                  <td className={styles.description}>{entry.description}</td>
                </tr>
              ))}
            </tbody>
          </table>
          {history.entries.length === 0 && (
            <div className={styles.empty}>{filtered ? 'Nicio acțiune pentru filtrele alese.' : 'Nicio acțiune în ziua aleasă.'}</div>
          )}
        </div>

        <footer className={styles.footer}>
          <span className={styles.summary}>
            {lastPage > 1 && `${count.format(from)}–${count.format(to)} · `}
            {actions(history.total)}
          </span>
          {lastPage > 1 && (
            <nav className={styles.pager} aria-label="Paginile istoricului">
              {pages(history.page, lastPage).map((page, index) =>
                page === null ? (
                  <span key={`gap-${index}`} className={styles.gap}>
                    …
                  </span>
                ) : (
                  <Link
                    key={page}
                    to="/history"
                    search={{ ...search, page: page > 1 ? page : undefined }}
                    className={styles.pageLink}
                    aria-current={page === history.page ? 'page' : undefined}
                  >
                    {page}
                  </Link>
                ),
              )}
            </nav>
          )}
        </footer>
      </section>
    </main>
  )
}
