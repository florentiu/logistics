import { Link } from '@tanstack/react-router'
import type { StatusCount } from '../api/generated.ts'
import { formatNumber } from './format.ts'
import { NativeSelect } from '../components/ui/native-select.tsx'

/** Starea unui rând: punctul în culoarea ei (accent, success, warning, danger sau neutră) și textul. */
export function StatusChip({ title, tone }: { title: string; tone: string }) {
  return (
    <span className={`status-chip is-${tone}`}>
      <span className="statusbar-dot" aria-hidden="true" />
      {title}
    </span>
  )
}

type Props = {
  statuses: StatusCount[]
  /** Starea aleasă; null: toate. */
  chosen: string | null
  /** Câte rânduri sunt cu totul (pentru „Toate”). */
  total: number
  label: string
}

/**
 * Meniul stărilor unei liste, cu câte rânduri are fiecare: o stare e un link spre aceeași adresă, cu
 * aceleași filtre, starea ei și prima pagină.
 */
export function StatusMenu({ statuses, chosen, total, label }: Props) {
  const to = (status: string | undefined) => (previous: Record<string, unknown>) => ({ ...previous, status, page: undefined })
  return (
    <nav className="status-menu app-card d-none d-sm-flex" aria-label={label}>
      <Link to="." search={to(undefined)} className={chosen ? 'status-menu-item' : 'status-menu-item active'} aria-current={chosen ? undefined : 'page'}>
        <span>Toate</span>
        <span className="status-menu-count">{formatNumber(total)}</span>
      </Link>
      {statuses.map((status) => (
        <Link
          key={status.value}
          to="."
          search={to(status.value)}
          className={`status-menu-item is-${status.tone}${status.count === 0 ? ' is-empty' : ''}${status.value === chosen ? ' active' : ''}`}
          aria-current={status.value === chosen ? 'page' : undefined}
        >
          <span className="statusbar-dot" aria-hidden="true" />
          <span>{status.title}</span>
          <span className="status-menu-count">{formatNumber(status.count)}</span>
        </Link>
      ))}
    </nav>
  )
}

/** Filtrul stării, în formularul filtrelor: ține locul meniului pe ecran îngust (`name="status"`). */
export function StatusFilter({ id, statuses, chosen, total }: Omit<Props, 'label'> & { id: string }) {
  return (
    <div className="list-filter d-sm-none">
      <label htmlFor={id}>Stare</label>
      <NativeSelect size="sm" id={id} name="status" defaultValue={chosen ?? ''}>
        <option value="">Toate · {formatNumber(total)}</option>
        {statuses.map((status) => (
          <option key={status.value} value={status.value}>
            {status.title} · {formatNumber(status.count)}
          </option>
        ))}
      </NativeSelect>
    </div>
  )
}
