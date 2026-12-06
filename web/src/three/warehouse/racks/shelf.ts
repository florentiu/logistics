import * as THREE from 'three'
import { COLORS } from '../core/palette.ts'
import type { Kit } from '../core/kit.ts'
import { MM, rackLength, type LayoutRack } from '../../../warehouse/layout.ts'
import { frameXs, rowSign } from './parts.ts'

// Raftul cu polițe (colete, marfă mică): montanți subțiri din tablă la fiecare capăt de coloană,
// legați jos și sus pe adâncime, polițe pline pe toată lungimea la fiecare nivel, contravântuiri în
// X pe spatele coloanelor de la capete și plăcuța rândului.

const POST = 0.035

/** Structura, în sistemul raftului. */
export function shelfStructure(kit: Kit, rack: LayoutRack) {
  const L = rackLength(rack) * MM
  const D = rack.depth * MM
  const H = rack.height * MM
  const elevations = rack.levels.map((level) => level.elevation * MM)

  const steel = kit.material(COLORS.steelDark, { roughness: 0.6, metalness: 0.3, surface: 'paint' })
  const panel = kit.material(COLORS.shelfPanel, { roughness: 0.7, metalness: 0.15, surface: 'paint' })

  const structure = new THREE.Group()
  const half = D / 2 - POST / 2
  const xs = frameXs(rack)

  for (const x of xs) {
    for (const z of [-half, half]) {
      const post = kit.mesh(kit.box(POST, H, POST), steel, { castShadow: false })
      post.position.set(x, H / 2, z)
      structure.add(post)
    }
    for (const y of [0.04, H - 0.02]) {
      const tie = new THREE.Mesh(kit.box(0.025, 0.025, D - POST), steel)
      tie.position.set(x, y, 0)
      structure.add(tie)
    }
  }

  for (const y of elevations) {
    const shelf = kit.mesh(kit.box(Math.max(0.1, L), 0.025, Math.max(0.1, D - 0.01)), panel, { castShadow: false })
    shelf.position.set(0, y - 0.0125, 0)
    structure.add(shelf)
  }

  // contravântuirile în X, pe spate, la coloanele de la capete
  const ends =
    // xs are cel puțin două axe: un raft are cel puțin o coloană
    xs.length > 2
      ? [
          [xs[0]!, xs[1]!],
          [xs.at(-2)!, xs.at(-1)!],
        ]
      : [[xs[0]!, xs.at(-1)!]]
  for (const [a, b] of ends) {
    const width = b - a
    const rise = H - 0.1
    const length = Math.hypot(width, rise)
    for (const direction of [1, -1]) {
      const rod = new THREE.Mesh(kit.box(length, 0.012, 0.012), steel)
      rod.position.set((a + b) / 2, H / 2, half)
      rod.rotation.z = direction * Math.atan2(rise, width)
      structure.add(rod)
    }
  }

  return structure
}

/** Plăcuța rândului, sus, cât adâncimea raftului. */
export const shelfSign = (kit: Kit, rack: LayoutRack) =>
  rowSign(kit, rack, Math.max(0.5, rack.height * MM - 0.27), { width: Math.max(0.3, rack.depth * MM - 0.06) })
