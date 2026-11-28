import type * as THREE from 'three'

// Desenarea la cerere (viewport.ts, cu onDemand): o piesă care se schimbă singură, în afara funcțiilor scenei (o
// animație, literele gata, un echipament mișcat de pagină), își anunță scena, iar scena se desenează din nou la
// cadrul următor.

/** Evenimentul de pe scenă: ceva din ea s-a schimbat și trebuie desenat din nou. */
export const REDRAW = 'redraw'

declare module 'three' {
  interface Object3DEventMap {
    [REDRAW]: object
  }
}

/** Anunță scena piesei (urcând prin părinți) că trebuie desenată din nou; în afara unei scene, nimic. */
export function redraw(object: THREE.Object3D) {
  let root = object
  while (root.parent) root = root.parent
  if ((root as THREE.Scene).isScene) root.dispatchEvent({ type: REDRAW })
}
