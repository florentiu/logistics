// Paginile și scurtăturile din Shell/Menu.cs și Shell/Area.cs de pe main, în aceeași ordine.
export type Page = { label: string; icon: string; key: string; href: `/${string}` }

export type Section = { title: string; description: string; inShellBar: boolean; pages: [Page, ...Page[]] }

/** Panoul principal (Acasă). */
export const home: Page = { label: 'Panou principal', icon: 'layout-dashboard', key: 'a', href: '/' }

/** Secțiunile din bara de sus și din meniul contului. */
export const sections: Section[] = [
  {
    title: 'Sosiri',
    description: 'Avize, poartă, rampe, recepție, containere, simulări de încărcare',
    inShellBar: true,
    pages: [
      { label: 'Sosiri', icon: 'truck-delivery', key: 'o', href: '/inbound' },
      { label: 'Rampe', icon: 'door', key: 'm', href: '/inbound/docks' },
      { label: 'Neconformități', icon: 'file-alert', key: 'n', href: '/inbound/issues' },
      { label: 'Containere', icon: 'ship', key: 't', href: '/containers' },
      { label: 'Simulări încărcare', icon: 'packages', key: 'j', href: '/load-plans' },
    ],
  },
  {
    title: 'Depozit',
    description: 'Stoc, depozitare, locații',
    inShellBar: true,
    pages: [
      { label: 'Stoc', icon: 'building-warehouse', key: 'k', href: '/warehouse' },
      { label: 'Depozitare', icon: 'package-import', key: 'd', href: '/warehouse/putaway' },
      { label: 'Culegere', icon: 'list-check', key: 'g', href: '/warehouse/picking' },
      { label: 'Încărcare', icon: 'truck-loading', key: 'b', href: '/warehouse/loading' },
      { label: 'Locații', icon: 'grid-dots', key: 'l', href: '/warehouse/locations' },
      { label: 'Configurație', icon: 'layout-grid', key: 'h', href: '/warehouse/layout' },
      { label: 'Mișcări', icon: 'arrows-exchange', key: 'u', href: '/warehouse/moves' },
    ],
  },
  {
    title: 'Transport',
    description: 'Comenzi, plan, curse, expedieri',
    inShellBar: true,
    pages: [
      { label: 'Comenzi', icon: 'clipboard-list', key: 'c', href: '/orders' },
      { label: 'Planificare', icon: 'calendar-event', key: 'p', href: '/planning' },
      { label: 'Curse', icon: 'route', key: 'r', href: '/trips' },
      { label: 'Expedieri', icon: 'package', key: 'e', href: '/shipments' },
      { label: 'Foi colete', icon: 'tag', key: 'f', href: '/labels' },
      { label: 'Istoric', icon: 'history', key: 'i', href: '/history' },
    ],
  },
  {
    title: 'Administrare',
    description: 'Firma și regulile',
    inShellBar: false,
    pages: [{ label: 'Setări', icon: 'settings', key: 's', href: '/settings' }],
  },
]

/** Toate paginile cu scurtătură: Acasă și secțiunile. */
export const allPages: Page[] = [home, ...sections.flatMap((section) => section.pages)]

/** Scurtătura unei pagini, cum se scrie: „G I”. */
export const shortcutOf = (page: Page) => `G ${page.key.toUpperCase()}`

/** Pagina din meniu a unei adrese (și secțiunea ei): adresa paginii sau una de sub ea, cea mai lungă. */
export function pageAt(pathname: string): { section: Section; page: Page } | undefined {
  const path = pathname.replace(/\/+$/, '')
  return sections
    .flatMap((section) => section.pages.map((page) => ({ section, page })))
    .filter(({ page }) => path === page.href || path.startsWith(page.href + '/'))
    .sort((a, b) => b.page.href.length - a.page.href.length)[0]
}
