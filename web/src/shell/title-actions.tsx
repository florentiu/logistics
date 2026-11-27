import { createContext, useContext, type ReactNode } from 'react'
import { createPortal } from 'react-dom'

const TabbarHeading = createContext<HTMLDivElement | null>(null)

export function TitleActionsProvider({ heading, children }: { heading: HTMLDivElement | null; children: ReactNode }) {
  return <TabbarHeading.Provider value={heading}>{children}</TabbarHeading.Provider>
}

/** Acțiunile paginii stau lângă titlu, ca în șablonul din main. */
export function TitleActions({ children }: { children: ReactNode }) {
  const heading = useContext(TabbarHeading)
  return heading && createPortal(children, heading)
}
