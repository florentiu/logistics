import * as THREE from 'three'
import { FLOOR, type Kit } from '../core/kit.ts'
import { COLORS } from '../core/palette.ts'
import { MM, rackLength, type LayoutRack } from '../../../warehouse/layout.ts'
import { firstEnd, frameXs, rowSign } from './parts.ts'

// Stivuirea la sol: fără structură. Locurile sunt marcate pe podea cu linii galbene (față, spate
// și despărțiturile dintre locuri; stratul marcajelor, FLOOR.mark), cu o dungă mai lată pe față,
// spre culoar. Rândul are plăcuța pe un stâlpișor, lângă locul 01.

const LINE = 0.06
const FRONT = 0.12
const Y = 0.011

/** Marcajele de pe podea și stâlpișorul plăcuței, în sistemul raftului. */
export function floorStructure(kit: Kit, rack: LayoutRack) {
  const L = rackLength(rack) * MM
  const D = rack.depth * MM
  const paint = kit.floorPaint(COLORS.floorMark)

  const structure = new THREE.Group()
  const stripe = (x: number, z: number, w: number, d: number) => {
    const mark = new THREE.Mesh(kit.floorPlane(w, d), paint)
    mark.position.set(x, Y, z)
    mark.renderOrder = FLOOR.mark
    structure.add(mark)
  }

  stripe(0, -D / 2 + FRONT / 2, L, FRONT) // fața, spre culoar
  stripe(0, D / 2 - LINE / 2, L, LINE) // spatele
  for (const x of frameXs(rack)) {
    const inside = Math.min(L / 2 - LINE / 2, Math.max(-L / 2 + LINE / 2, x))
    stripe(inside, 0, LINE, D)
  }

  // stâlpișorul plăcuței, lângă locul 01, spre culoar
  const end = firstEnd(rack)
  const pole = kit.mesh(kit.box(0.06, 2.1, 0.06), COLORS.steelDark, { surface: 'paint' })
  pole.position.set(end * (L / 2 + 0.25), 1.05, -D / 2 + 0.2)
  structure.add(pole)

  return structure
}

/** Plăcuța rândului, pe stâlpișor. */
export const floorSign = (kit: Kit, rack: LayoutRack) => rowSign(kit, rack, 1.86, { gap: 0.25, width: 0.6, z: (-rack.depth * MM) / 2 + 0.2 })
