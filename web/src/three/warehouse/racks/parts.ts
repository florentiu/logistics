import { MM, rackColumns, rackLength, type LayoutRack } from '../../../warehouse/layout.ts'

// Ce au în comun desenele rafturilor (pallet.ts, shelf.ts, floor.ts, cantilever.ts, din
// același folder): unde sunt stâlpii și plăcuța rândului. Fiecare raft e desenat în sistemul lui
// (coloanele pe x, de la -L/2 la L/2; fața spre culoar spre -z; y în sus); pe hală îl așază
// racks.ts, iar plăcuța rândului o desenează signs.ts.

/** Axele stâlpilor (m): la începutul raftului și după fiecare coloană. */
export function frameXs(rack: LayoutRack) {
  const xs = [-(rackLength(rack) * MM) / 2]
  let x = xs[0]!
  for (const bay of rack.bays) xs.push((x += bay.width * MM))
  return xs
}

/** Capătul raftului cu coloana 01: -1 (începutul) sau 1 (capătul). */
export function firstEnd(rack: LayoutRack) {
  const first = rackColumns(rack)[0]
  return first ? Math.sign(first.center) || -1 : -1
}

/** Ce alege un clic pe plăcuța rândului: tot rândul (id-ul raftului și codul rândului). */
export type RackEntity = { type: 'rack'; id: string; row: string }

/** Plăcuța rândului: grosimea și înălțimea (m); lățimea ține de felul raftului. */
export const SIGN = { thick: 0.06, height: 0.44 }

/**
 * Unde stă plăcuța rândului, în sistemul raftului: la capătul cu coloana 01, la înălțimea y (m), cu `gap` (m) față de
 * capăt, lată de `width` m (implicit cât adâncimea raftului), la `z` m de mijlocul adâncimii. O desenează signs.ts.
 */
export type SignPlace = { y: number; gap?: number; width?: number; z?: number }

/** Mijlocul plăcuței, în sistemul raftului, și lățimea ei (m). */
export function signSpot(rack: LayoutRack, { y, gap = 0.06, width, z = 0 }: SignPlace) {
  const L = rackLength(rack) * MM
  const D = rack.depth * MM
  return { x: firstEnd(rack) * (L / 2 + gap), y, z, width: width ?? Math.max(0.3, D - 0.16) }
}
