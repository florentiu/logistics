import * as THREE from 'three'
import { bake, type Kit } from '../core/kit.ts'
import { signBox } from '../core/text.ts'
import { MM, rackColumns, rackFrame, rackLength, type LayoutRack } from '../../../warehouse/layout.ts'

// Ce au în comun desenele rafturilor (pallet.ts, shelf.ts, floor.ts, cantilever.ts, din
// același folder): unde sunt stâlpii, plăcuța rândului și așezarea pe hală. Fiecare raft e
// desenat în sistemul lui (coloanele pe x, de la -L/2 la L/2; fața spre culoar spre -z; y în sus).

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

/**
 * Plăcuța rândului, la capătul cu coloana 01, la înălțimea y (m), cu `gap` (m) față de capăt; se
 * poate ascunde (stratul etichetelor), deci nu se unește cu structura. E ținta clicului care alege
 * tot rândul (userData.entity), nu o locație.
 */
export function rowSign(kit: Kit, rack: LayoutRack, y: number, { gap = 0.06, width, z = 0 }: { gap?: number; width?: number; z?: number } = {}) {
  const labels = new THREE.Group()
  labels.userData.live = true
  const L = rackLength(rack) * MM
  const D = rack.depth * MM
  const sign = signBox(kit, rack.row, [0.06, 0.44, width ?? Math.max(0.3, D - 0.16)], { background: '#0f172a', color: '#ffffff' })
  sign.position.set(firstEnd(rack) * (L / 2 + gap), y, z)
  labels.add(sign)
  labels.userData.entity = { type: 'rack', id: rack.id, row: rack.row } satisfies RackEntity // un clic pe ea alege rândul
  return labels
}

/**
 * Raftul gata: structura unită (câteva apeluri de desenare, oricât de lung ar fi), plăcuța și
 * așezarea pe hală. userData: { rack: id, labels }.
 */
export function finishRack(rack: LayoutRack, structure: THREE.Group, labels: THREE.Group) {
  const group = new THREE.Group()
  group.add(bake(structure), labels)
  const frame = rackFrame(rack)
  group.position.set(frame.x, 0, frame.z)
  group.rotation.y = frame.angle
  group.userData = { rack: rack.id, labels }
  return group
}
