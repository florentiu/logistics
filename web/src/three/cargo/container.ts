import * as THREE from 'three'
import { bake, owned, type Kit } from '../warehouse/core/kit.ts'
import { COLORS, RAL } from '../warehouse/core/palette.ts'
import { END, SIDE, corrugatedWall } from './corrugated.ts'

// Containerul maritim al unei simulări: cel uscat, din tablă ondulată vopsită (RAL 3009), sau reefer-ul, alb, cu
// pereții netezi și agregatul de frig în capăt. Cadrul e al containerelor ISO: longeroanele de jos și de sus, stâlpii
// de colț cu colțarele (ISO 1161) în cele opt colțuri, rama ușilor. Ușile sunt deschise la 270°, lipite de laterale,
// fiecare cu cele două bare de închidere (cu came, prinse sus și jos), mânerele și cele patru balamale.
//
// Sistemul (m): interiorul ocupă x ∈ [-L/2, L/2] (capătul închis spre +x, ușile spre -x), z ∈ [-W/2, W/2], de la
// podea (FLOOR) la FLOOR + H. Pereții laterali și acoperișul se pot ascunde (cutaway), ca să se vadă marfa: restul e
// unit (bake), câteva apeluri de desenare.

export const FLOOR = 0.16 // podeaua, peste longeroanele de jos și traverse

const POST = 0.15 // stâlpii de colț
const RAIL = 0.1 // longeroanele de sus
const CASTING = { l: 0.178, h: 0.118, w: 0.162 } // colțarele ISO 1161
const HEADER = 0.18 // grinda de deasupra ușilor
const BAR = 0.0135 // raza barelor de închidere
const REEFER_WALL = 0.07 // peretele izolat al reefer-ului, pe dinafară

/** Interiorul spațiului (m) și caroseria lui. */
export type Interior<Body extends string> = { body: Body; length: number; width: number; height: number }

/**
 * Spațiul desenat: grupul, podeaua, capetele pe x (față, spate), lățimea și înălțimea de încadrat și ascunderea
 * peretelui dinspre `side` (1: +z, -1: -z) și a acoperișului (null: închis).
 */
export type CargoBody = { group: THREE.Group; floor: number; front: number; rear: number; width: number; height: number; setCutaway(side: 1 | -1 | null): void }

type Add = (parent: THREE.Object3D, mesh: THREE.Object3D, x: number, y: number, z?: number) => THREE.Object3D
type Piece = (l: number, h: number, w: number, look: number | THREE.Material) => THREE.Mesh

export function createContainer(kit: Kit, { body, length: L, width: W, height: H }: Interior<'dry' | 'reefer'>): CargoBody {
  const group = new THREE.Group()
  const fixed = new THREE.Group() // ce nu se ascunde: unit la final
  const reefer = body === 'reefer'
  const top = FLOOR + H
  const wall = reefer ? REEFER_WALL : SIDE.depth
  const outerW = W / 2 + wall // fața de afară a pereților laterali
  const paint = kit.material(reefer ? COLORS.trailerWhite : RAL.oxideRed, { surface: reefer ? 'plastic' : 'paint', roughness: 0.55 })
  const frame = reefer ? kit.material(COLORS.steelLight, { surface: 'aluminium' }) : paint
  const dark = kit.material(COLORS.steelDark, { surface: 'paint' })

  const add: Add = (parent, mesh, x, y, z = 0) => {
    mesh.position.set(x, y, z)
    parent.add(mesh)
    return mesh
  }
  const piece: Piece = (l, h, w, look) => kit.mesh(kit.box(l, h, w), look)

  // --- podeaua și structura de sub ea ---
  add(fixed, piece(L, 0.028, W, kit.material(reefer ? COLORS.steelLight : COLORS.palletBoard, { surface: reefer ? 'aluminium' : 'palletWood' })), 0, FLOOR - 0.014)
  for (let x = -L / 2 + 0.3; x < L / 2 - 0.1; x += 0.6) add(fixed, piece(0.05, 0.12, W, dark), x, FLOOR - 0.088)
  for (const side of [-1, 1]) add(fixed, piece(L + 2 * POST, 0.16, 0.05, frame), 0, 0.08, side * (outerW + 0.02))

  // --- pereții laterali (se pot ascunde) și capătul închis ---
  const walls = [-1, 1].map((side) => {
    const sideWall = reefer ? piece(L, H, REEFER_WALL, paint) : owned(kit.mesh(corrugatedWall(L, H, SIDE), paint))
    sideWall.userData.live = true
    if (reefer) add(group, sideWall, 0, top - H / 2, side * (W / 2 + REEFER_WALL / 2))
    else {
      // peretele dinspre +z merge de la -L/2 spre +x; cel dinspre -z e întors (ondulele spre -z)
      add(group, sideWall, (side * -L) / 2, FLOOR, (side * W) / 2)
      if (side < 0) sideWall.rotation.y = Math.PI
    }
    return sideWall
  }) as [THREE.Mesh, THREE.Mesh]
  const roof = add(group, piece(L + 2 * POST, 0.03, W + 2 * wall, paint), 0, top + 0.015)
  roof.userData.live = true
  if (reefer) {
    add(fixed, piece(REEFER_WALL, H, W + 2 * REEFER_WALL, paint), L / 2 + REEFER_WALL / 2, FLOOR + H / 2)
    addReeferUnit(fixed, kit, { L, W, H, add, piece })
  } else {
    const end = owned(kit.mesh(corrugatedWall(W, H, END), paint))
    end.rotation.y = Math.PI / 2 // lungimea de-a latul, ondulele spre +x
    add(fixed, end, L / 2, FLOOR, W / 2)
  }

  // --- cadrul: stâlpii de colț, longeroanele de sus, grinzile din capete și colțarele ---
  const postX = [-L / 2 - POST / 2, L / 2 + POST / 2 + (reefer ? REEFER_WALL : END.depth)] as const
  for (const x of postX) {
    for (const side of [-1, 1]) add(fixed, piece(POST, top + RAIL, POST, frame), x, (top + RAIL) / 2, side * (outerW - POST / 2 + 0.03))
    add(fixed, piece(POST, RAIL, W + 2 * wall, frame), x, top + RAIL / 2 - 0.02)
  }
  for (const side of [-1, 1]) add(fixed, piece(L, RAIL * 0.6, 0.06, frame), 0, top + RAIL * 0.3, side * (outerW - 0.01))
  const casting = kit.material(COLORS.cabTrim, { surface: 'paint' })
  for (const x of postX) {
    for (const side of [-1, 1]) {
      for (const y of [CASTING.h / 2, top + RAIL - CASTING.h / 2 + 0.02]) {
        add(fixed, piece(CASTING.l, CASTING.h, CASTING.w, casting), x, y, side * (outerW - POST / 2 + 0.03))
      }
    }
  }

  // --- ușile din spate: rama, cele două canate deschise, barele de închidere, balamalele ---
  const rear = -L / 2 - POST
  add(fixed, piece(POST, HEADER, W + 2 * wall, frame), rear + POST / 2, top + RAIL - HEADER / 2)
  const doorH = H - HEADER + RAIL
  const leafW = W / 2 + wall
  for (const side of [-1, 1]) {
    const leaf = new THREE.Group()
    const panel = reefer ? piece(leafW, doorH, 0.08, paint) : owned(kit.mesh(corrugatedWall(leafW, doorH, END), paint))
    if (reefer) panel.position.set(leafW / 2, doorH / 2, 0.04)
    leaf.add(panel)
    // barele, pe fața de afară (cea cu ondulele), la un sfert și la trei sferturi din canat
    const outside = reefer ? 0.09 : END.depth + BAR + 0.01
    for (const at of [0.25, 0.7]) {
      const bar = kit.mesh(kit.cylinder(BAR, BAR, doorH + 0.1, 10), kit.material(COLORS.steelLight, { surface: 'aluminium' }))
      bar.position.set(leafW * at, doorH / 2, outside)
      leaf.add(bar)
      const handle = piece(0.05, 0.04, 0.32, dark)
      handle.rotation.y = Math.PI / 2
      handle.position.set(leafW * at + 0.16, doorH * 0.45, outside + 0.03)
      leaf.add(handle)
      for (const y of [0.04, doorH - 0.04]) {
        const keeper = piece(0.09, 0.07, 0.06, dark)
        keeper.position.set(leafW * at, y, outside - 0.01)
        leaf.add(keeper)
      }
    }
    for (let i = 0; i < 4; i++) {
      const hinge = piece(0.08, 0.1, 0.06, dark)
      hinge.position.set(0.02, 0.25 + (i * (doorH - 0.5)) / 3, outside - 0.02)
      leaf.add(hinge)
    }
    // deschis la 270°: lipit de peretele lateral, cu balamalele la colțul din spate și fața de afară spre lume; cel
    // dinspre -z e întors în jurul lungimii (o oglindire ar întoarce fețele pe dos)
    leaf.position.set(rear + POST / 2, side > 0 ? FLOOR : FLOOR + doorH, side * (outerW + 0.02))
    leaf.rotation.x = side > 0 ? 0 : Math.PI
    fixed.add(leaf)
  }

  // pereții ondulați de unit sunt făcuți pe loc: după unire rămân doar copiile lor
  const made: THREE.BufferGeometry[] = []
  fixed.traverse((object) => {
    const geometry = (object as Partial<THREE.Mesh>).geometry
    if (geometry?.userData.owned) made.push(geometry)
  })
  group.add(bake(fixed))
  for (const geometry of made) geometry.dispose()

  return {
    group,
    floor: FLOOR,
    front: postX[1] + POST / 2 + (reefer ? 0.45 : 0),
    rear: rear - 0.05,
    width: 2 * outerW + 0.3,
    height: top + RAIL,
    setCutaway(side) {
      walls[0].visible = side !== -1
      walls[1].visible = side !== 1
      roof.visible = side === null
    },
  }
}

/** Agregatul de frig, în fața peretelui din capăt: carcasa, grila condensatorului și ventilatorul. */
function addReeferUnit(parent: THREE.Object3D, kit: Kit, { L, W, H, add, piece }: { L: number; W: number; H: number; add: Add; piece: Piece }) {
  const x = L / 2 + REEFER_WALL + 0.2
  add(parent, piece(0.4, H * 0.92, W + 2 * REEFER_WALL - 0.1, kit.material(COLORS.steelLight, { surface: 'aluminium' })), x, FLOOR + H * 0.47)
  add(parent, piece(0.02, H * 0.42, W * 0.7, kit.material(COLORS.steelDark, { surface: 'paint' })), x + 0.21, FLOOR + H * 0.62)
  const fan = kit.mesh(kit.cylinder(0.32, 0.32, 0.03, 24), kit.material(COLORS.cabTrim, { surface: 'plastic' }))
  fan.rotation.z = Math.PI / 2
  add(parent, fan, x + 0.22, FLOOR + H * 0.62, W * 0.18)
  add(parent, piece(0.03, 0.28, 0.4, kit.material(COLORS.label, { surface: 'plastic' })), x + 0.21, FLOOR + H * 0.22, -W * 0.25)
}
