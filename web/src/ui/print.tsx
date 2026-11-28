import type { ReactNode } from 'react'
import { createPortal } from 'react-dom'

/**
 * Ce iese la imprimantă cât e pe ecran: paginile date, fără nimic din fereastra aplicației. Stau direct în `body`,
 * ascunse pe ecran; la tipărire se văd doar ele (styles/_sheets.scss).
 */
export function PrintOnly({ children }: { children: ReactNode }) {
  return createPortal(<div className="print-sheets">{children}</div>, document.body)
}
