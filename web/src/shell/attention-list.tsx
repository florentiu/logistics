import type { AttentionCounts, AttentionEntry } from '../api/generated.ts'
import { AddressLink } from './address-link.tsx'

export function AttentionSummary({ counts }: { counts: AttentionCounts }) {
  return [
    counts.critical ? `${counts.critical} ${counts.critical === 1 ? 'critic' : 'critice'}` : '',
    counts.warning ? `${counts.warning} de azi` : '',
    counts.info ? `${counts.info} de urmărit` : '',
  ]
    .filter(Boolean)
    .join(' · ')
}

export function AttentionRows({ items, menu = false }: { items: AttentionEntry[]; menu?: boolean }) {
  if (!items.length) return <p className="attention-empty is-clear">Nimic de rezolvat acum.</p>
  return items.map((item) => (
    <AddressLink key={item.key} href={`/${item.url}`} className={`attention-item is-${item.severity}${menu ? ' dropdown-item' : ''}`}>
      <span className="attention-severity">{item.severityTitle}</span>
      <span className="attention-text">
        <strong>{item.title}</strong>
        <span>{item.detail}</span>
      </span>
    </AddressLink>
  ))
}
