import * as THREE from 'three'
import { SOFT_EDGES, bake, owned, type Kit } from '../core/kit.ts'
import { COLORS, GLOW_WHITE } from '../core/palette.ts'
import { MM, rackFootprint, type Layout } from '../../../warehouse/layout.ts'
import { doorHeight } from './dock.ts'

// Hala închisă, pentru plimbare: pereții din panouri sandwich pe un soclu de beton prefabricat (cu
// golurile ușilor de la rampe, prin care se văd camioanele), acoperișul de tablă cutată peste ferme
// și lămpile LED (corp de aluminiu, dispersor opal) atârnate sub el. Se vede doar în plimbare: din
// ansamblu ar ascunde tot ce e înăuntru. Piesele se unesc (bake), deci și o hală mare rămâne câteva
// apeluri de desenare.

const WALL_IN = 0.11 // m de la marginea plăcii la fața dinăuntru a panoului (plăcuța rampei e în fața lui)
const PANEL = 0.12 // grosimea panoului
const OUT = WALL_IN + PANEL // fața dinafară
const PLINTH = 1.2 // soclul de beton, jos: gros cât tot peretele, lipit de placă
const ROOF = 0.45 // acoperișul, peste ferme și pane (m peste înălțimea halei)
const LAMP_SPACING = 6 // m între lămpi, pe ambele direcții
const LAMP_DROP = 0.8 // cât atârnă lampa sub înălțimea halei
const LAMP = { length: 1.2, width: 0.3 } // corpul lămpii (m), lung pe x

/** Un gol de ușă într-un perete (m de-a lungul lui) și înălțimea ușii. */
type Opening = { from: number; to: number; height: number }

type Wall = 'N' | 'S' | 'E' | 'W'

/**
 * Golurile ușilor de rampă din fiecare perete, în m de-a lungul lui (x pentru N și S, z pentru V și
 * E), în ordine: { N: [{ from, to, height }], S: […], E: […], W: […] }.
 */
export function wallOpenings(layout: Pick<Layout, 'building' | 'docks'>) {
  const openings: Record<Wall, Opening[]> = { N: [], S: [], E: [], W: [] }
  const height = doorHeight(layout.building)
  for (const dock of layout.docks) {
    const at = dock.offset * MM
    const half = (dock.width * MM) / 2
    const wall: Wall = dock.wall === 'N' || dock.wall === 'S' || dock.wall === 'W' ? dock.wall : 'E'
    openings[wall].push({ from: at - half, to: at + half, height })
  }
  for (const list of Object.values(openings)) list.sort((a, b) => a.from - b.from)
  return openings
}

/** Bucățile pline ale unui perete între start și end (m), printre golurile date (în ordine). */
export function solidSpans(start: number, end: number, openings: Opening[]) {
  const spans: { from: number; to: number }[] = []
  let at = start
  for (const opening of openings) {
    const from = Math.min(end, Math.max(at, opening.from))
    if (from > at) spans.push({ from: at, to: from })
    at = Math.max(at, Math.min(end, opening.to))
  }
  if (end > at) spans.push({ from: at, to: end })
  return spans
}

/**
 * Unde atârnă lămpile: un caroiaj de cam LAMP_SPACING m peste toată hala, la înălțimea y (m). Unde
 * dedesubt e un raft prea înalt pentru o lampă, ea lipsește (lămpile stau deasupra culoarelor).
 */
export function lampSpots(layout: Pick<Layout, 'building' | 'racks'>) {
  const L = layout.building.length * MM
  const W = layout.building.width * MM
  const y = layout.building.height * MM - LAMP_DROP
  const nx = Math.max(1, Math.round(L / LAMP_SPACING))
  const nz = Math.max(1, Math.round(W / LAMP_SPACING))
  const tall = layout.racks
    .filter((rack) => rack.height * MM > y - 0.4)
    .map((rack) => {
      const f = rackFootprint(rack)
      return { minX: f.x * MM, minZ: f.z * MM, maxX: (f.x + f.length) * MM, maxZ: (f.z + f.width) * MM }
    })
  const spots: { x: number; z: number }[] = []
  for (let i = 0; i < nx; i++) {
    for (let j = 0; j < nz; j++) {
      const x = ((i + 0.5) * L) / nx
      const z = ((j + 0.5) * W) / nz
      const over = tall.some(
        (r) => x + LAMP.length / 2 > r.minX && x - LAMP.length / 2 < r.maxX && z + LAMP.width / 2 > r.minZ && z - LAMP.width / 2 < r.maxZ,
      )
      if (!over) spots.push({ x, z })
    }
  }
  return { y, spots }
}

/** Linii (m): perechi de puncte [x1, y1, z1, x2, y2, z2], ca LineSegments care se eliberează cu grupul. */
function lines(points: number[], material: THREE.Material) {
  const geometry = new THREE.BufferGeometry()
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(points, 3))
  return owned(new THREE.LineSegments(geometry, material))
}

/** Hala închisă: pereții, acoperișul și lămpile, din configurație. */
export function createHallShell(kit: Kit, layout: Layout) {
  const group = new THREE.Group()
  group.name = 'hall-shell'
  const L = layout.building.length * MM
  const W = layout.building.width * MM
  const top = layout.building.height * MM + ROOF

  // nimic din carcasă nu aruncă umbre: lumina vine de sus, prin acoperiș
  const piece = (geometry: THREE.BufferGeometry, look: THREE.Material) => kit.mesh(geometry, look, { edges: SOFT_EDGES, castShadow: false })
  const panel = kit.material(COLORS.wallPanel, { roughness: 0.9, surface: 'wallPanel' })
  const ceiling = kit.material(COLORS.roofPanel, { roughness: 0.95, surface: 'roofPanel' })
  const plinth = kit.material(COLORS.wallPlinth, { roughness: 0.95, surface: 'plinth' })
  const solid = new THREE.Group()

  // Pereții: N și S pe x, V și E pe z. edge = marginea plăcii, out = încotro e afară (-1 sau +1).
  // Capetele lor trec de colțuri, ca să se închidă.
  type Side = { side: Wall; axis: 'x' | 'z'; edge: number; out: number; length: number }
  const walls: Side[] = [
    { side: 'N', axis: 'x', edge: 0, out: -1, length: L },
    { side: 'S', axis: 'x', edge: W, out: 1, length: L },
    { side: 'W', axis: 'z', edge: 0, out: -1, length: W },
    { side: 'E', axis: 'z', edge: L, out: 1, length: W },
  ]
  const openings = wallOpenings(layout)

  /** O cutie a peretelui: de la a la b de-a lungul lui, de la y0 la y1, între d0 și d1 m în afara plăcii. */
  function block(wall: Side, a: number, b: number, y0: number, y1: number, d0: number, d1: number, look: THREE.Material) {
    const len = b - a
    const thick = d1 - d0
    const mid = (a + b) / 2
    const across = wall.edge + wall.out * ((d0 + d1) / 2)
    const mesh = piece(wall.axis === 'x' ? kit.box(len, y1 - y0, thick) : kit.box(thick, y1 - y0, len), look)
    if (wall.axis === 'x') mesh.position.set(mid, (y0 + y1) / 2, across)
    else mesh.position.set(across, (y0 + y1) / 2, mid)
    solid.add(mesh)
  }

  for (const wall of walls) {
    const start = -OUT
    const end = wall.length + OUT
    const doors = openings[wall.side]
    for (const span of solidSpans(start, end, doors)) {
      block(wall, span.from, span.to, 0, PLINTH, 0, OUT, plinth) // soclul, lipit de placă
      block(wall, span.from, span.to, PLINTH, top, WALL_IN, OUT, panel)
    }
    for (const door of doors) {
      const a = Math.max(start, door.from)
      const b = Math.min(end, door.to)
      if (b <= a || door.height >= top) continue
      block(wall, a, b, door.height, top, WALL_IN, OUT, panel) // peste ușă
    }
  }

  // acoperișul: peste ferme și pane, cât toată hala cu pereți cu tot
  const roof = piece(kit.box(L + 2 * OUT, 0.12, W + 2 * OUT), ceiling)
  roof.position.set(L / 2, top + 0.06, W / 2)
  solid.add(roof)

  // lămpile: corpul închis la culoare, cu dispersorul alb dedesubt (luminează, deci fără umbre, și
  // alb plin: GLOW_WHITE), atârnate de acoperiș în două cabluri
  const { y, spots } = lampSpots(layout)
  const housing = kit.material(COLORS.lampBody, { surface: 'aluminium' })
  const glow = kit.glow(GLOW_WHITE, 'diffuser')
  const wires: number[] = []
  for (const spot of spots) {
    const body = piece(kit.box(LAMP.length, 0.08, LAMP.width), housing)
    body.position.set(spot.x, y, spot.z)
    const light = kit.mesh(kit.box(LAMP.length - 0.08, 0.02, LAMP.width - 0.08), glow, { edges: 0, castShadow: false, receiveShadow: false })
    light.position.set(spot.x, y - 0.05, spot.z)
    solid.add(body, light)
    for (const dx of [-0.45, 0.45]) wires.push(spot.x + dx, y + 0.04, spot.z, spot.x + dx, top, spot.z)
  }

  group.add(bake(solid))
  if (wires.length) group.add(lines(wires, new THREE.LineBasicMaterial({ color: COLORS.wire, transparent: true, opacity: 0.45 })))
  return group
}
