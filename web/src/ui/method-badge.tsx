import type { CSSProperties, ReactNode } from 'react'
import styles from './method-badge.module.css'

/** Metoda de transport, în culoarea ei din temă (`flota`, `carrier-2` … : variabila `--app-…`). */
export function MethodBadge({ color, children }: { color: string; children: ReactNode }) {
  return (
    <span className={styles.badge} style={{ '--method': `var(--app-${color})` } as CSSProperties}>
      {children}
    </span>
  )
}
