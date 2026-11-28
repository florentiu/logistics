import * as THREE from 'three'
import { bake, type Kit, type MeshOptions } from '../core/kit.ts'
import { COLORS } from '../core/palette.ts'
import { redraw } from '../../redraw.ts'
import { createCab } from './cab.ts'

// Un camion cu semiremorcă (generic), tras cu spatele la rampă. În sistemul lui: spatele la x = 0,
// cabina spre +x, podeaua remorcii la TRUCK_FLOOR. Peretele dinspre privitor (+z) e de sticlă
// (secțiune), ca să se vadă marfa; setCutaway(false) îl face plin. Ușile din spate se deschid cu
// setDoors(0…1), roțile se rotesc cu roll(dx). Cu gantry: true are și podul rulant care așază
// marfa în remorcă (setGantry). Podeaua remorcii e aceeași la semiremorca din simulări
// (three/cargo/trailer.ts).

/** Podeaua remorcii (m). */
export const TRUCK_FLOOR = 1.2
export const TRUCK_CARGO = { length: 6.08, width: 2.86, height: 2.84 } // spațiul de marfă (m)

const DOOR_WIDTH = 1.38
const DOOR_OPEN = (245 * Math.PI) / 180
const WHEEL_R = 0.52

/** gantry: podul rulant; gripper: mărimea prinderii lui (m). */
export type TruckOptions = { gantry?: boolean; gripper?: { x: number; z: number } }

export function createTruck(kit: Kit, { gantry = false, gripper = { x: 0.96, z: 0.78 } }: TruckOptions = {}) {
  const group = new THREE.Group()
  const body = new THREE.Group() // ce nu se mișcă: unit la final
  // id: al echipamentului din document; dock: rampa la care e tras (view.ts, showTruck)
  const entity: { type: 'truck'; id?: string; dock?: string } = { type: 'truck' }
  group.userData = { entity }

  const add = (parent: THREE.Object3D, mesh: THREE.Object3D, x: number, y: number, z = 0) => {
    mesh.position.set(x, y, z)
    parent.add(mesh)
  }
  const piece = (w: number, h: number, d: number, look: number | THREE.Material, options?: MeshOptions) => kit.mesh(kit.box(w, h, d), look, options)
  const panel: MeshOptions = { surface: 'plastic' } // pereții remorcii: panouri compozite albe

  // șasiul și spatele
  add(body, piece(8.5, 0.28, 2.2, COLORS.steelDark, { surface: 'paint' }), 4.35, 0.88)
  add(body, piece(0.18, 0.24, 2.75, COLORS.steelLight, { surface: 'paint' }), -0.02, 0.65)
  for (const z of [-1.08, 1.08]) add(body, piece(0.06, 0.12, 0.32, COLORS.red, { surface: 'plastic' }), -0.1, 0.65, z)

  // remorca: podeaua, acoperișul, peretele din față și cel din spate (dinspre -z)
  add(body, piece(6.08, 0.16, 2.86, COLORS.trailerFloor, { surface: 'treadPlate' }), 3.04, TRUCK_FLOOR - 0.08)
  add(body, piece(6.08, 0.1, 2.86, COLORS.trailerWhite, panel), 3.04, 4.05)
  add(body, piece(0.1, 2.84, 2.86, COLORS.trailerWhite, panel), 6.03, 2.6)
  add(body, piece(6.08, 2.84, 0.08, COLORS.trailerWhite, panel), 3.04, 2.6, -1.39)
  for (const z of [-1.37, 1.37]) add(body, piece(0.12, 2.84, 0.12, COLORS.steelLight, { surface: 'aluminium' }), 0.06, 2.6, z)
  add(body, piece(0.12, 0.12, 2.86, COLORS.steelLight, { surface: 'aluminium' }), 0.06, 3.96)

  // peretele dinspre privitor: sticlă (secțiune) sau plin
  const glass = kit.material(COLORS.glass, { transparent: true, opacity: 0.15, roughness: 0.15, metalness: 0.1 })
  const cutaway = piece(5.88, 2.68, 0.04, glass, { castShadow: false, receiveShadow: false })
  cutaway.userData.live = true
  add(group, cutaway, 3.04, 2.6, 1.39)
  const solid = piece(6.08, 2.84, 0.08, COLORS.trailerWhite, panel)
  solid.userData.live = true
  solid.visible = false
  add(group, solid, 3.04, 2.6, 1.39)

  // ușile din spate, pe balamale
  const door = (side: number) => {
    const pivot = new THREE.Group()
    pivot.userData.live = true
    pivot.position.set(0, 2.58, side * 1.39)
    const leaf = piece(0.08, 2.74, DOOR_WIDTH, COLORS.trailerWhite, panel)
    leaf.position.z = -side * (DOOR_WIDTH / 2)
    const handle = piece(0.05, 1.8, 0.05, COLORS.steelDark, { surface: 'paint' })
    handle.position.set(-0.06, 0, -side * (DOOR_WIDTH / 2 - 0.18))
    leaf.add(handle)
    pivot.add(leaf)
    group.add(pivot)
    return pivot
  }
  const doors = { left: door(-1), right: door(1) }

  // cabina
  const cab = createCab(kit)
  cab.position.set(6.3, 1.02, 0)
  body.add(cab)

  // roțile: trei axe, câte două pe fiecare parte
  const wheels: THREE.Group[] = []
  for (const x of [1.35, 2.65, 7.65]) {
    for (const z of [-1.24, 1.24]) {
      const wheel = new THREE.Group()
      wheel.userData.live = true
      wheel.position.set(x, WHEEL_R, z)
      wheel.add(kit.mesh(kit.cylinder(WHEEL_R, WHEEL_R, 0.34, 20, 'z'), COLORS.tire, { surface: 'rubber' }))
      wheel.add(kit.mesh(kit.cylinder(0.28, 0.28, 0.37, 12, 'z'), COLORS.rim, { surface: 'aluminium' }))
      wheel.add(kit.mesh(kit.box(0.46, 0.06, 0.39), COLORS.steelDark, { edges: 0, surface: 'paint' }))
      group.add(wheel)
      wheels.push(wheel)
    }
  }

  // marfa din remorcă (cutiile încărcate se pun aici, în sistemul camionului)
  const cargo = new THREE.Group()
  cargo.userData.live = true
  group.add(cargo)

  // podul rulant: șinele, puntea pe x, căruciorul pe z, brațul și prinderea
  let crane: { bridge: THREE.Group; trolley: THREE.Group; mast: THREE.Mesh; grip: THREE.Group; carry: THREE.Group } | null = null
  if (gantry) {
    for (const z of [-1.22, 1.22]) add(body, piece(5.55, 0.08, 0.08, COLORS.steelDark, { surface: 'paint' }), 3.05, 3.92, z)
    const bridge = new THREE.Group()
    bridge.userData.live = true
    bridge.position.set(0.78, 3.82, 0)
    bridge.add(piece(0.2, 0.14, 2.58, COLORS.accentYellow, { surface: 'paint' }))
    const trolley = new THREE.Group()
    trolley.position.y = -0.1
    trolley.add(piece(0.32, 0.16, 0.34, COLORS.steelDark, { surface: 'paint' }))
    bridge.add(trolley)
    const mast = piece(0.1, 1.0, 0.1, COLORS.steelLight, { surface: 'aluminium' })
    mast.position.y = -0.25
    trolley.add(mast)
    const grip = new THREE.Group()
    grip.position.y = -0.35
    grip.add(piece(gripper.x * 0.82, 0.08, gripper.z * 0.82, COLORS.accentOrange, { surface: 'paint' }))
    for (const [x, z] of [
      [-0.28, -0.22],
      [0.28, -0.22],
      [-0.28, 0.22],
      [0.28, 0.22],
    ]) {
      add(grip, kit.mesh(kit.cylinder(0.06, 0.07, 0.06, 10), COLORS.tire, { edges: 0, surface: 'rubber' }), x, -0.06, z)
    }
    const carry = new THREE.Group()
    grip.add(carry)
    trolley.add(grip)
    group.add(bridge)
    crane = { bridge, trolley, mast, grip, carry }
  }

  group.add(bake(body))

  return {
    group,
    cargo,
    entity,
    floor: TRUCK_FLOOR,
    /** 0 = închise, 1 = deschise de tot (lipite de pereții remorcii). */
    setDoors(open: number) {
      doors.left.rotation.y = -open * DOOR_OPEN
      doors.right.rotation.y = open * DOOR_OPEN
      redraw(group)
    },
    setCutaway(on: boolean) {
      cutaway.visible = on
      solid.visible = !on
      redraw(group)
    },
    /** Rotește roțile cât a mers camionul (m). */
    roll(dx: number) {
      for (const wheel of wheels) wheel.rotation.z -= dx / WHEEL_R
      redraw(group)
    },
    /**
     * Podul rulant: x și z ale prinderii (m, în sistemul camionului), extend 0…1 cât coboară brațul;
     * held: cât e de la prindere până la mijlocul cutiei ținute (m).
     */
    setGantry({ x, z, extend }: { x: number; z: number; extend: number }, held = 0.41) {
      if (!crane) return
      crane.bridge.position.x = x
      crane.trolley.position.z = z
      const drop = 0.28 + extend * (1.62 - 0.28)
      crane.grip.position.y = -drop
      crane.mast.scale.y = Math.max(0.15, drop)
      crane.mast.position.y = -drop / 2
      crane.carry.position.y = -(0.08 + held)
      redraw(group)
    },
    /** Grupul în care se pune cutia ținută de podul rulant (centrul ei, sub prindere); null fără pod. */
    get carry() {
      return crane?.carry ?? null
    },
  }
}

export type Truck = ReturnType<typeof createTruck>
