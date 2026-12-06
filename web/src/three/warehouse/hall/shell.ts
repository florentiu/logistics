import * as THREE from 'three'
import { SOFT_EDGES, bake, owned, type Kit } from '../core/kit.ts'
import { COLORS, GLOW_WHITE } from '../core/palette.ts'
import { MM, rackFootprint, type Layout } from '../../../warehouse/layout.ts'
import { doorHeight } from './dock.ts'
import { createHallColumns, createRoofFrame } from './hall.ts'

// Hala deasupra plăcii: pereții din panouri sandwich pe un soclu de beton prefabricat (cu golurile
// ușilor de la rampe, prin care se văd camioanele), cu stâlpii de lângă ei, acoperișul de tablă
// cutată peste ferme (stâlpii și fermele: hall.ts) și lămpile LED (corp de aluminiu, dispersor opal)
// atârnate sub el. În plimbare hala e închisă; privită de afară se deschide ca un container în
// simularea de încărcare (setCutaway): fără acoperiș și fără pereții (cu stâlpii lor) dintre cameră și
// hală, iar cei din spate rămân. Piesele se unesc (bake), pe fiecare perete și pe acoperiș, deci și o
// hală mare rămâne câteva apeluri de desenare.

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

/**
 * Hala: group, cu pereții (wall-N, wall-S, wall-E, wall-W; cei de nord și de sud, cu șirul lor de stâlpi) și
 * acoperișul (roof) ca piese separate.
 * setCutaway(from): privită din `from` (m, pe placă), se ascund acoperișul și pereții de a căror parte dinafară e
 * `from`, adică cei dintre el și hală; null: închisă (plimbarea). Întoarce true dacă s-a schimbat ce se vede.
 */
export type HallShell = { group: THREE.Group; setCutaway(from: { x: number; z: number } | null): boolean }

/** Hala, din configurație: pereții cu stâlpii lor, acoperișul cu fermele și lămpile. */
export function createHallShell(kit: Kit, layout: Layout): HallShell {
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

  // Pereții: N și S pe x, V și E pe z. edge = marginea plăcii, out = încotro e afară (-1 sau +1).
  // Capetele lor trec de colțuri, ca să se închidă.
  type Side = { name: Wall; axis: 'x' | 'z'; edge: number; out: number; length: number }
  const sides: Side[] = [
    { name: 'N', axis: 'x', edge: 0, out: -1, length: L },
    { name: 'S', axis: 'x', edge: W, out: 1, length: L },
    { name: 'W', axis: 'z', edge: 0, out: -1, length: W },
    { name: 'E', axis: 'z', edge: L, out: 1, length: W },
  ]
  const openings = wallOpenings(layout)

  /** O cutie a peretelui: de la a la b de-a lungul lui, de la y0 la y1, între d0 și d1 m în afara plăcii. */
  function block(wall: THREE.Group, side: Side, a: number, b: number, y0: number, y1: number, d0: number, d1: number, look: THREE.Material) {
    const len = b - a
    const thick = d1 - d0
    const mid = (a + b) / 2
    const across = side.edge + side.out * ((d0 + d1) / 2)
    const mesh = piece(side.axis === 'x' ? kit.box(len, y1 - y0, thick) : kit.box(thick, y1 - y0, len), look)
    if (side.axis === 'x') mesh.position.set(mid, (y0 + y1) / 2, across)
    else mesh.position.set(across, (y0 + y1) / 2, mid)
    wall.add(mesh)
  }

  const walls = sides.map((side) => {
    const wall = new THREE.Group()
    wall.name = `wall-${side.name}`
    const start = -OUT
    const end = side.length + OUT
    const doors = openings[side.name]
    for (const span of solidSpans(start, end, doors)) {
      block(wall, side, span.from, span.to, 0, PLINTH, 0, OUT, plinth) // soclul, lipit de placă
      block(wall, side, span.from, span.to, PLINTH, top, WALL_IN, OUT, panel)
    }
    for (const door of doors) {
      const a = Math.max(start, door.from)
      const b = Math.min(end, door.to)
      if (b <= a || door.height >= top) continue
      block(wall, side, a, b, door.height, top, WALL_IN, OUT, panel) // peste ușă
    }
    bake(wall)
    if (side.name === 'N' || side.name === 'S') wall.add(createHallColumns(kit, layout.building, side.name))
    group.add(wall)
    return { side, wall }
  })

  // acoperișul: tabla peste ferme și pane, cât toată hala cu pereți cu tot
  const roof = new THREE.Group()
  roof.name = 'roof'
  const sheet = piece(kit.box(L + 2 * OUT, 0.12, W + 2 * OUT), ceiling)
  sheet.position.set(L / 2, top + 0.06, W / 2)
  roof.add(sheet)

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
    roof.add(body, light)
    for (const dx of [-0.45, 0.45]) wires.push(spot.x + dx, y + 0.04, spot.z, spot.x + dx, top, spot.z)
  }

  bake(roof)
  roof.add(createRoofFrame(kit, layout.building))
  if (wires.length) roof.add(lines(wires, new THREE.LineBasicMaterial({ color: COLORS.wire, transparent: true, opacity: 0.45 })))
  group.add(roof)

  /** Arată sau ascunde; true dacă s-a schimbat. */
  function show(object: THREE.Object3D, on: boolean) {
    if (object.visible === on) return false
    object.visible = on
    return true
  }

  return {
    group,
    setCutaway(from) {
      let changed = show(roof, from === null)
      for (const { side, wall } of walls) {
        const outside = from !== null && side.out * ((side.axis === 'x' ? from.z : from.x) - side.edge) > 0
        changed = show(wall, !outside) || changed
      }
      return changed
    },
  }
}
