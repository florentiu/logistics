import { Link } from '@tanstack/react-router'
import styles from './list.module.css'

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

/** Paginile unei liste: linkuri spre aceeași adresă, cu aceleași filtre și altă pagină (`?page=`). */
export function Pager({ page, lastPage, label }: { page: number; lastPage: number; label: string }) {
  if (lastPage <= 1) return null
  return (
    <nav className={styles.pager} aria-label={label}>
      {pages(page, lastPage).map((each, index) =>
        each === null ? (
          <span key={`gap-${index}`} className={styles.gap}>
            …
          </span>
        ) : (
          <Link
            key={each}
            to="."
            search={(previous: Record<string, unknown>) => ({ ...previous, page: each > 1 ? each : undefined })}
            className={styles.pageLink}
            aria-current={each === page ? 'page' : undefined}
          >
            {each}
          </Link>
        ),
      )}
    </nav>
  )
}
