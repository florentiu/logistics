import * as THREE from 'three'
import { bake, type Kit } from '../warehouse/core/kit.ts'
import { COLORS, RAL } from '../warehouse/core/palette.ts'
import { createCab } from '../warehouse/equipment/cab.ts'
import { TRUCK_FLOOR } from '../warehouse/equipment/truck.ts'
import type { CargoBody, Interior } from './container.ts'

// Semiremorca unei simulări, cu tractorul ei: cu prelată (stâlpii de colț și din mijloc, obloanele de aluminiu,
// prelata gri pe laterale și pe acoperiș, ușile din spate închise) sau izotermă (pereți albi izolați, ușile din spate
// deschise la 270°, agregatul de frig pe peretele din față). Dedesubt: lonjeroanele, trei osii cu aripi, picioarele de
// sprijin și bara de protecție; în față, tractorul cu cabina camionului din depozit (equipment/cab.ts).
//
// Sistemul (m) e cel al containerului (container.ts): interiorul pe x ∈ [-L/2, L/2] (cabina spre +x, ușile spre -x),
// z ∈ [-W/2, W/2], podeaua la TRUCK_FLOOR. Peretele dinspre privitor și acoperișul se pot ascunde (cutaway); la
// prelată, cel ascuns e prelata trasă spre capete.

const WALL = 0.05 // pereții (prelata, panourile izolate fac 0,08)
const POST = 0.1
const WHEEL_R = 0.48
const AXLES = 1.31 // distanța dintre osii
const CAB_GAP = 0.85 // de la peretele din față al semiremorcii la spatele cabinei

type Add = (parent: THREE.Object3D, mesh: THREE.Object3D, x: number, y: number, z?: number) => THREE.Object3D
type Piece = (l: number, h: number, w: number, look: number | THREE.Material) => THREE.Mesh

export function createTrailer(kit: Kit, { body, length: L, width: W, height: H }: Interior<'curtain' | 'insulated'>): CargoBody {
  const group = new THREE.Group()
  const fixed = new THREE.Group()
  const insulated = body === 'insulated'
  const floor = TRUCK_FLOOR
  const top = floor + H
  const wall = insulated ? 0.08 : WALL
  const aluminium = kit.material(COLORS.steelLight, { surface: 'aluminium' })
  const panel = kit.material(COLORS.trailerWhite, { surface: 'plastic' })
  const tarp = kit.material(RAL.lightGrey, { surface: 'plastic', roughness: 0.9 })
  const dark = kit.material(COLORS.steelDark, { surface: 'paint' })
  const black = kit.material(COLORS.cabTrim, { surface: 'plastic' })

  const add: Add = (parent, mesh, x, y, z = 0) => {
    mesh.position.set(x, y, z)
    parent.add(mesh)
    return mesh
  }
  const piece: Piece = (l, h, w, look) => kit.mesh(kit.box(l, h, w), look)

  // --- podeaua, obloanele de pe margini, peretele din față ---
  add(fixed, piece(L, 0.04, W, kit.material(insulated ? COLORS.steelLight : COLORS.palletBoard, { surface: insulated ? 'aluminium' : 'palletWood' })), 0, floor - 0.02)
  for (const side of [-1, 1]) add(fixed, piece(L + 2 * POST, 0.16, 0.04, aluminium), 0, floor - 0.06, side * (W / 2 + wall))
  add(fixed, piece(0.08, H, W + 2 * wall, insulated ? panel : aluminium), L / 2 + 0.04, floor + H / 2)

  // --- pereții laterali (cel dinspre privitor se ascunde) și acoperișul ---
  const walls = [-1, 1].map((side) => {
    const sideWall = new THREE.Group()
    sideWall.userData.live = true
    if (insulated) {
      add(sideWall, piece(L, H, wall, panel), 0, floor + H / 2, side * (W / 2 + wall / 2))
    } else {
      // prelata, cu chingile de strângere la fiecare 0,6 m
      add(sideWall, piece(L, H - 0.12, 0.02, tarp), 0, floor + H / 2 + 0.03, side * (W / 2 + wall))
      for (let x = -L / 2 + 0.3; x < L / 2; x += 0.6) add(sideWall, piece(0.04, H - 0.12, 0.012, dark), x, floor + H / 2 + 0.03, side * (W / 2 + wall + 0.015))
    }
    group.add(sideWall)
    return sideWall
  }) as [THREE.Group, THREE.Group]
  // prelata trasă: strânsă la capete, pe partea ascunsă
  const drawn = [-1, 1].map((side) => {
    const bunch = new THREE.Group()
    bunch.userData.live = true
    bunch.visible = false
    if (!insulated) {
      for (const x of [-L / 2 + 0.2, L / 2 - 0.2]) add(bunch, piece(0.3, H - 0.12, 0.08, tarp), x, floor + H / 2 + 0.03, side * (W / 2 + wall + 0.02))
    }
    group.add(bunch)
    return bunch
  }) as [THREE.Group, THREE.Group]
  const roof = add(group, piece(L + 2 * POST, 0.04, W + 2 * wall, insulated ? panel : tarp), 0, top + 0.02)
  roof.userData.live = true

  // --- cadrul: stâlpii de colț și din mijloc, grinzile de sus, rama din spate ---
  for (const side of [-1, 1]) {
    for (const x of [-L / 2 - POST / 2, L / 2 + POST / 2, ...(insulated ? [] : [-L / 6, L / 6])]) {
      add(fixed, piece(POST, H + 0.06, POST * 0.8, insulated ? panel : aluminium), x, floor + H / 2, side * (W / 2 + wall - POST * 0.4))
    }
    add(fixed, piece(L + 2 * POST, 0.1, 0.08, aluminium), 0, top - 0.02, side * (W / 2 + wall - 0.02))
  }
  add(fixed, piece(POST, 0.14, W + 2 * wall, aluminium), -L / 2 - POST / 2, top - 0.05)
  if (insulated) addRearDoors(fixed, kit, { L, W, H, floor, wall, panel, dark, add, piece })
  else {
    // ușile din spate ale prelatei, închise, cu barele lor
    add(fixed, piece(0.04, H - 0.14, W + 2 * wall - 0.1, aluminium), -L / 2 - POST, floor + H / 2 - 0.05)
    for (const z of [-W * 0.38, -W * 0.12, W * 0.12, W * 0.38]) add(fixed, kit.mesh(kit.cylinder(0.014, 0.014, H - 0.1, 10), dark), -L / 2 - POST - 0.04, floor + H / 2 - 0.05, z)
  }
  if (insulated) addCoolingUnit(fixed, kit, { L, W, top, add, piece })

  // --- dedesubt: lonjeroanele, bara din spate, picioarele, protecțiile laterale, osiile ---
  for (const z of [-0.5, 0.5]) add(fixed, piece(L - 0.4, 0.32, 0.14, dark), 0.2, floor - 0.26, z)
  add(fixed, piece(0.12, 0.12, W - 0.1, dark), -L / 2 + 0.05, 0.55)
  add(fixed, piece(0.2, 0.08, W + 2 * wall, black), -L / 2 - 0.02, floor - 0.12)
  for (const z of [-0.95, 0.95]) {
    add(fixed, piece(0.1, floor - 0.45, 0.1, dark), L / 2 - 2.4, (floor - 0.45) / 2 + 0.2, z)
    add(fixed, piece(0.26, 0.04, 0.26, dark), L / 2 - 2.4, 0.2, z)
  }
  const firstAxle = -L / 2 + 1.7
  const guard = [firstAxle + 2 * AXLES + 0.7, L / 2 - 2.6] as const // protecția laterală: de la osii la picioare
  for (const side of [-1, 1]) {
    add(fixed, piece(guard[1] - guard[0], 0.05, 0.04, aluminium), (guard[0] + guard[1]) / 2, 0.75, side * (W / 2 + wall - 0.05))
    add(fixed, piece(2 * AXLES + 1.1, 0.04, 0.32, black), firstAxle + AXLES, WHEEL_R * 2 + 0.12, side * (W / 2 - 0.12))
  }
  for (let i = 0; i < 3; i++) wheelPair(fixed, kit, firstAxle + i * AXLES, W / 2 - 0.12)

  // --- tractorul: șasiul, rezervorul, cabina și cele două osii ---
  const cabX = L / 2 + CAB_GAP
  add(fixed, piece(cabX + 2.3 - (L / 2 - 1.2), 0.3, 0.9, dark), (cabX + 2.3 + L / 2 - 1.2) / 2, 0.85)
  const tank = kit.mesh(kit.cylinder(0.3, 0.3, 1.1, 20, 'z'), aluminium)
  tank.rotation.y = Math.PI / 2
  add(fixed, tank, cabX + 0.55, 0.62, 1.0)
  const cab = createCab(kit)
  cab.position.set(cabX, 1.02, 0)
  fixed.add(cab)
  for (const x of [L / 2 - 0.35, cabX + 1.6]) wheelPair(fixed, kit, x, 1.02)

  group.add(bake(fixed))

  return {
    group,
    floor,
    front: cabX + 2.4,
    rear: -L / 2 - POST - 0.2,
    width: W + 2 * wall + 0.3,
    height: top + 0.1,
    setCutaway(side) {
      walls[0].visible = side !== -1
      walls[1].visible = side !== 1
      drawn[0].visible = side === -1
      drawn[1].visible = side === 1
      roof.visible = side === null
    },
  }
}

type DoorParts = { L: number; W: number; H: number; floor: number; wall: number; panel: THREE.Material; dark: THREE.Material; add: Add; piece: Piece }

/** Ușile din spate ale semiremorcii izoterme, deschise la 270°, lipite de laterale, cu barele lor. */
function addRearDoors(parent: THREE.Object3D, kit: Kit, { L, W, H, floor, wall, panel, dark, add, piece }: DoorParts) {
  const leafW = W / 2 + wall
  for (const side of [-1, 1]) {
    const leaf = new THREE.Group()
    add(leaf, piece(leafW, H - 0.1, 0.08, panel), leafW / 2, (H - 0.1) / 2, 0.04)
    for (const at of [0.3, 0.75]) add(leaf, kit.mesh(kit.cylinder(0.014, 0.014, H - 0.05, 10), dark), leafW * at, (H - 0.1) / 2, 0.1)
    leaf.position.set(-L / 2 - POST, side > 0 ? floor : floor + H - 0.1, side * (W / 2 + wall + 0.02))
    leaf.rotation.x = side > 0 ? 0 : Math.PI
    parent.add(leaf)
  }
}

/** Agregatul de frig, sus pe peretele din față: carcasa, grila și ventilatoarele. */
function addCoolingUnit(parent: THREE.Object3D, kit: Kit, { L, W, top, add, piece }: { L: number; W: number; top: number; add: Add; piece: Piece }) {
  const x = L / 2 + 0.28
  add(parent, piece(0.4, 1.1, W * 0.85, kit.material(COLORS.trailerWhite, { surface: 'plastic' })), x, top - 0.6)
  add(parent, piece(0.02, 0.7, W * 0.7, kit.material(COLORS.steelDark, { surface: 'paint' })), x + 0.21, top - 0.6)
  for (const z of [-W * 0.18, W * 0.18]) {
    const fan = kit.mesh(kit.cylinder(0.26, 0.26, 0.03, 24), kit.material(COLORS.cabTrim, { surface: 'plastic' }))
    fan.rotation.z = Math.PI / 2
    add(parent, fan, x + 0.22, top - 0.6, z)
  }
}

/** Două roți pe aceeași osie, la ±offset pe z: anvelopa, janta. */
function wheelPair(parent: THREE.Object3D, kit: Kit, x: number, offset: number) {
  for (const side of [-1, 1]) {
    const tire = kit.mesh(kit.cylinder(WHEEL_R, WHEEL_R, 0.3, 28, 'z'), kit.material(COLORS.tire, { surface: 'rubber' }))
    tire.position.set(x, WHEEL_R, side * offset)
    const rim = kit.mesh(kit.cylinder(0.27, 0.27, 0.32, 16, 'z'), kit.material(COLORS.rim, { surface: 'aluminium' }))
    rim.position.copy(tire.position)
    parent.add(tire, rim)
  }
}
