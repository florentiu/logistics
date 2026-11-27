import type { AnyRouter } from '@tanstack/react-router'

/** Deschide o adresă a aplicației: prin router, dacă e o pagină React; altfel o încarcă browserul (pagina Razor). */
export function openAddress(router: AnyRouter, href: string): void {
  const { pathname } = new URL(href, window.location.origin)
  if (pathname in router.routesByPath) void router.navigate({ href })
  else window.location.assign(href)
}
