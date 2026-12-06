import * as THREE from 'three'
import { COLORS } from '../core/palette.ts'
import type { Kit } from '../core/kit.ts'
import { MM, rackLength, type LayoutRack } from '../../../warehouse/layout.ts'
import { frameXs, rowSign } from './parts.ts'

// Raftul consolă (marfă lungă: țevi, profile, plăci): stâlpi albaștri în spate, fiecare cu
// piciorul pe podea spre culoar și cu brațele portocalii la fiecare nivel (cu opritor la vârf),
// legați între ei pe spate. Marfa stă pe brațe, peste mai mulți stâlpi.

const COLUMN = 0.16 // adâncimea stâlpului, la spatele raftului

/** Structura, în sistemul raftului. */
export function cantileverStructure(kit: Kit, rack: LayoutRack) {
  const L = rackLength(rack) * MM
  const D = rack.depth * MM
  const H = rack.height * MM
  const elevations = rack.levels.map((level) => level.elevation * MM)

  const blue = kit.material(COLORS.rackBlue, { roughness: 0.78, metalness: 0.12, surface: 'rackBlue' })
  const orange = kit.material(COLORS.rackOrange, { roughness: 0.75, metalness: 0.08, surface: 'rackOrange' })

  const structure = new THREE.Group()
  const back = D / 2 - COLUMN / 2
  const reach = D - COLUMN // brațul, din fața stâlpului până la culoar
  const armZ = -D / 2 + reach / 2

  for (const x of frameXs(rack)) {
    const column = kit.mesh(kit.box(0.12, H, COLUMN), blue, { castShadow: false })
    column.position.set(x, H / 2, back)
    structure.add(column)
    const foot = kit.mesh(kit.box(0.12, 0.14, D), blue, { castShadow: false })
    foot.position.set(x, 0.07, 0)
    structure.add(foot)
    for (const y of elevations) {
      const arm = kit.mesh(kit.box(0.08, 0.07, reach), orange, { castShadow: false })
      arm.position.set(x, y - 0.035, armZ)
      structure.add(arm)
      const stop = kit.mesh(kit.box(0.08, 0.06, 0.03), orange, { castShadow: false })
      stop.position.set(x, y + 0.03, -D / 2 + 0.015)
      structure.add(stop)
    }
  }

  // legăturile dintre stâlpi, pe spate
  for (const y of [H * 0.35, H * 0.75]) {
    const brace = new THREE.Mesh(kit.box(L, 0.05, 0.04), blue)
    brace.position.set(0, y, D / 2 - 0.02)
    structure.add(brace)
  }

  return structure
}

/** Plăcuța rândului, sus, în fața stâlpilor. */
export const cantileverSign = (kit: Kit, rack: LayoutRack) =>
  rowSign(kit, rack, rack.height * MM - 0.27, { width: 0.5, z: (rack.depth * MM) / 2 - COLUMN / 2 - 0.1 })
