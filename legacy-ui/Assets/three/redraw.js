// Desenarea la cerere (viewport.js, cu onDemand): o piesă care se schimbă singură, în afara
// funcțiilor scenei (o animație, literele gata, un echipament mișcat de pagină), își anunță scena,
// iar scena se desenează din nou la cadrul următor.

/** Evenimentul de pe scenă: ceva din ea s-a schimbat și trebuie desenat din nou. */
export const REDRAW = "redraw";

/** Anunță scena piesei (urcând prin părinți) că trebuie desenată din nou; în afara unei scene, nimic. */
export function redraw(object) {
  let root = object;
  while (root.parent) root = root.parent;
  if (root.isScene) root.dispatchEvent({ type: REDRAW });
}
