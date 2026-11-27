import type { ReactNode } from 'react'

/** Metoda de transport, în culoarea ei din temă (`flota`, `carrier-2` … : variabila `--app-…`). */
export function MethodBadge({ color, children }: { color: string; children: ReactNode }) {
  return <span className={`badge method-badge lane-${color}`}>{children}</span>
}
