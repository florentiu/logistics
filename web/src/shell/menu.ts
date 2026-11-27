// Paginile aplicației, pe secțiuni, în ordinea drumului mărfii: cele mutate în React au `to` (le
// deschide routerul, cu tipurile rutelor), celelalte `href` (pagina Razor, cât mai există). `key` e
// litera scurtăturii (G apoi litera).
import {
  IconArrowsExchange,
  IconBuildingWarehouse,
  IconCalendarEvent,
  IconClipboardList,
  IconDoor,
  IconFileAlert,
  IconGridDots,
  IconHistory,
  IconLayoutDashboard,
  IconLayoutGrid,
  IconListCheck,
  IconPackage,
  IconPackageImport,
  IconPackages,
  IconRoute,
  IconSettings,
  IconShip,
  IconTag,
  IconTruckDelivery,
  IconTruckLoading,
  type Icon,
} from '@tabler/icons-react'
import type { FileRouteTypes } from '../routeTree.gen.ts'

export type Page = { label: string; icon: Icon; key: string } & ({ to: FileRouteTypes['to'] } | { href: string })

export type Section = { title: string; description: string; pages: Page[] }

/** Panoul principal (Acasă). */
export const home: Page = { label: 'Panou principal', icon: IconLayoutDashboard, key: 'a', href: '/' }

/** Secțiunile din bara de sus. */
export const sections: Section[] = [
  {
    title: 'Sosiri',
    description: 'Avize, poartă, rampe, recepție, containere, simulări de încărcare',
    pages: [
      { label: 'Sosiri', icon: IconTruckDelivery, key: 'o', href: '/inbound' },
      { label: 'Rampe', icon: IconDoor, key: 'm', href: '/inbound/docks' },
      { label: 'Neconformități', icon: IconFileAlert, key: 'n', href: '/inbound/issues' },
      { label: 'Containere', icon: IconShip, key: 't', href: '/containers' },
      { label: 'Simulări încărcare', icon: IconPackages, key: 'j', href: '/load-plans' },
    ],
  },
  {
    title: 'Depozit',
    description: 'Stoc, depozitare, locații',
    pages: [
      { label: 'Stoc', icon: IconBuildingWarehouse, key: 'k', href: '/warehouse' },
      { label: 'Depozitare', icon: IconPackageImport, key: 'd', href: '/warehouse/putaway' },
      { label: 'Culegere', icon: IconListCheck, key: 'g', href: '/warehouse/picking' },
      { label: 'Încărcare', icon: IconTruckLoading, key: 'b', href: '/warehouse/loading' },
      { label: 'Locații', icon: IconGridDots, key: 'l', href: '/warehouse/locations' },
      { label: 'Configurație', icon: IconLayoutGrid, key: 'h', href: '/warehouse/layout' },
      { label: 'Mișcări', icon: IconArrowsExchange, key: 'u', href: '/warehouse/moves' },
    ],
  },
  {
    title: 'Transport',
    description: 'Comenzi, plan, curse, expedieri',
    pages: [
      { label: 'Comenzi', icon: IconClipboardList, key: 'c', href: '/orders' },
      { label: 'Planificare', icon: IconCalendarEvent, key: 'p', href: '/planning' },
      { label: 'Curse', icon: IconRoute, key: 'r', href: '/trips' },
      { label: 'Expedieri', icon: IconPackage, key: 'e', href: '/shipments' },
      { label: 'Foi colete', icon: IconTag, key: 'f', href: '/labels' },
      { label: 'Istoric', icon: IconHistory, key: 'i', to: '/history' },
    ],
  },
]

/** Administrarea, din meniul contului. */
export const administration: Section = {
  title: 'Administrare',
  description: 'Firma și regulile',
  pages: [{ label: 'Setări', icon: IconSettings, key: 's', href: '/settings' }],
}

/** Toate paginile cu scurtătură: Acasă, secțiunile, administrarea. */
export const allPages: Page[] = [home, ...sections.flatMap((section) => section.pages), ...administration.pages]

export const pathOf = (page: Page) => ('to' in page ? page.to : page.href)

/** Scurtătura unei pagini, cum se scrie: „G I”. */
export const shortcutOf = (page: Page) => `G ${page.key.toUpperCase()}`

/** Pagina din meniu a unei adrese (și secțiunea ei): adresa paginii sau una de sub ea, cea mai lungă. */
export function pageAt(pathname: string): { section: Section; page: Page } | undefined {
  return [...sections, administration]
    .flatMap((section) => section.pages.map((page) => ({ section, page })))
    .filter(({ page }) => pathname === pathOf(page) || pathname.startsWith(pathOf(page) + '/'))
    .sort((a, b) => pathOf(b.page).length - pathOf(a.page).length)[0]
}
