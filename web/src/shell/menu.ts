// Paginile aplicației, pe secțiuni, în ordinea drumului mărfii, fiecare cu ruta ei (tipurile vin din
// rute). `key` e litera scurtăturii (G apoi litera). O pagină apare aici odată cu ruta ei.
import {
  IconArrowsExchange,
  IconBuildingWarehouse,
  IconClipboardList,
  IconDoor,
  IconFileAlert,
  IconHistory,
  IconLayoutDashboard,
  IconListCheck,
  IconPackage,
  IconPackageImport,
  IconTruckDelivery,
  IconTruckLoading,
  type Icon,
} from '@tabler/icons-react'
import type { FileRouteTypes } from '../routeTree.gen.ts'

export type Page = { label: string; icon: Icon; key: string; to: FileRouteTypes['to'] }

export type Section = { title: string; description: string; pages: Page[] }

/** Panoul principal (Acasă). */
export const home: Page = { label: 'Panou principal', icon: IconLayoutDashboard, key: 'a', to: '/' }

/** Secțiunile din bara de sus. */
export const sections: Section[] = [
  {
    title: 'Sosiri',
    description: 'Avize, poartă, rampe, recepție',
    pages: [
      { label: 'Sosiri', icon: IconTruckDelivery, key: 'o', to: '/inbound' },
      { label: 'Rampe', icon: IconDoor, key: 'm', to: '/inbound/docks' },
      { label: 'Neconformități', icon: IconFileAlert, key: 'n', to: '/inbound/issues' },
    ],
  },
  {
    title: 'Depozit',
    description: 'Stoc, depozitare, culegere, încărcare',
    pages: [
      { label: 'Stoc', icon: IconBuildingWarehouse, key: 'k', to: '/warehouse' },
      { label: 'Depozitare', icon: IconPackageImport, key: 'd', to: '/warehouse/putaway' },
      { label: 'Culegere', icon: IconListCheck, key: 'g', to: '/warehouse/picking' },
      { label: 'Încărcare', icon: IconTruckLoading, key: 'b', to: '/warehouse/loading' },
      { label: 'Mișcări', icon: IconArrowsExchange, key: 'u', to: '/warehouse/moves' },
    ],
  },
  {
    title: 'Transport',
    description: 'Comenzi, expedieri, istoric',
    pages: [
      { label: 'Comenzi', icon: IconClipboardList, key: 'c', to: '/orders' },
      { label: 'Expedieri', icon: IconPackage, key: 'e', to: '/shipments' },
      { label: 'Istoric', icon: IconHistory, key: 'i', to: '/history' },
    ],
  },
]

/** Toate paginile cu scurtătură: Acasă și secțiunile. */
export const allPages: Page[] = [home, ...sections.flatMap((section) => section.pages)]

/** Scurtătura unei pagini, cum se scrie: „G I”. */
export const shortcutOf = (page: Page) => `G ${page.key.toUpperCase()}`

/** Pagina din meniu a unei adrese (și secțiunea ei): adresa paginii sau una de sub ea, cea mai lungă. */
export function pageAt(pathname: string): { section: Section; page: Page } | undefined {
  return sections
    .flatMap((section) => section.pages.map((page) => ({ section, page })))
    .filter(({ page }) => pathname === page.to || pathname.startsWith(page.to + '/'))
    .sort((a, b) => b.page.to.length - a.page.to.length)[0]
}
