import { Link } from '@tanstack/react-router'

/** Paginile din jurul celei de acum (câte 2 de o parte), cu prima și ultima; null: un gol. */
function pages(page: number, last: number): (number | null)[] {
  const around = []
  for (let p = Math.max(1, page - 2); p <= Math.min(last, page + 2); p++) around.push(p)
  const first = around[0]!
  const final = around[around.length - 1]!
  return [
    ...(first > 1 ? [1, ...(first === 3 ? [2] : first > 3 ? [null] : [])] : []),
    ...around,
    ...(final < last ? [...(final === last - 2 ? [last - 1] : final < last - 2 ? [null] : []), last] : []),
  ]
}

/** Paginile unei liste: linkuri spre aceeași adresă, cu aceleași filtre și altă pagină (`?page=`). */
export function Pager({ page, lastPage, label }: { page: number; lastPage: number; label: string }) {
  if (lastPage <= 1) return null

  const link = (next: number) => (previous: Record<string, unknown>) => ({ ...previous, page: next > 1 ? next : undefined })
  const arrow = (next: number, text: string, name: string, disabled: boolean) => (
    <li className={disabled ? 'page-item disabled' : 'page-item'}>
      {disabled ? (
        <span className="page-link">{text}</span>
      ) : (
        <Link to="." search={link(next)} className="page-link" aria-label={name}>
          {text}
        </Link>
      )}
    </li>
  )

  return (
    <nav aria-label={label}>
      <ul className="pagination pagination-sm mb-0">
        {arrow(1, '«', 'Prima pagină', page === 1)}
        {arrow(page - 1, '‹', 'Pagina anterioară', page === 1)}
        {pages(page, lastPage).map((each, index) =>
          each === null ? (
            <li key={`gap-${index}`} className="page-item disabled">
              <span className="page-link">...</span>
            </li>
          ) : (
            <li key={each} className={each === page ? 'page-item active' : 'page-item'} aria-current={each === page ? 'page' : undefined}>
              <Link to="." search={link(each)} className="page-link">
                {each}
              </Link>
            </li>
          ),
        )}
        {arrow(page + 1, '›', 'Pagina următoare', page === lastPage)}
        {arrow(lastPage, '»', 'Ultima pagină', page === lastPage)}
      </ul>
    </nav>
  )
}
