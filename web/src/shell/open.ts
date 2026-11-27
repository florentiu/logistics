import type { AnyRouter } from '@tanstack/react-router'

/** Deschide o adresă a aplicației venită de la server (un rezultat al căutării, „De rezolvat”), prin router. */
export function openAddress(router: AnyRouter, href: string): void {
  void router.navigate({ href })
}
