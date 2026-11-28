import * as THREE from 'three'
import { SOFT_EDGES, bake, type Kit, type MeshOptions } from '../core/kit.ts'
import { COLORS } from '../core/palette.ts'
import { redraw } from '../../redraw.ts'

// Un AGV cu furci (stivuitor autonom): șasiul, contragreutatea, lidarul cu girofarul, LED-ul de
// baterie, catargul telescopic și căruciorul cu furci. În sistemul lui, furcile sunt spre +x.
// setFork(y) ridică furcile (m de la podea), setBattery(%) colorează LED-ul, setBeacon(culoare)
// girofarul. Ce ține în furci se pune în carry.

const setColor = (material: THREE.MeshStandardMaterial, hex: number) => {
  material.color.setHex(hex)
  material.emissive.setHex(hex)
}

/** code: codul de pe el (AGV-01); load.y: înălțimea încărcăturii (m). */
export function createAgv(kit: Kit, { code = '', load = { y: 0.82 } }: { code?: string; load?: { y: number } } = {}) {
  const group = new THREE.Group()
  const entity: { type: 'agv'; id?: string; code: string } = { type: 'agv', code }
  group.userData = { entity }
  const body = new THREE.Group()
  const piece = (w: number, h: number, d: number, look: number | THREE.Material, options?: MeshOptions) => kit.mesh(kit.box(w, h, d), look, options)
  const at = (parent: THREE.Object3D, mesh: THREE.Object3D, x: number, y: number, z = 0) => {
    mesh.position.set(x, y, z)
    parent.add(mesh)
  }

  at(body, piece(1.18, 0.34, 0.92, COLORS.agvBody, { surface: 'plastic' }), -0.08, 0.28)
  at(body, piece(1.22, 0.1, 0.96, COLORS.accentYellow, { surface: 'plastic' }), -0.08, 0.14)
  at(body, piece(0.56, 0.52, 0.86, COLORS.cabBlue, { surface: 'plastic' }), -0.36, 0.68)
  at(body, kit.mesh(kit.cylinder(0.11, 0.13, 0.12, 12), COLORS.tire, { surface: 'plastic' }), -0.36, 1.0)

  const beacon = kit.material(COLORS.cyan, { emissive: true, roughness: 0.25, live: true })
  at(group, new THREE.Mesh(kit.cylinder(0.055, 0.055, 0.1, 10), beacon), -0.36, 1.11)
  const battery = kit.material(COLORS.green, { emissive: true, emissiveIntensity: 0.8, live: true })
  at(group, new THREE.Mesh(kit.box(0.04, 0.1, 0.52), battery), -0.65, 0.72)

  for (const [x, z] of [
    [-0.45, -0.44],
    [-0.45, 0.44],
    [0.34, -0.44],
    [0.34, 0.44],
  ]) {
    at(body, kit.mesh(kit.cylinder(0.14, 0.14, 0.11, 12, 'z'), COLORS.tire, { edges: 0, surface: 'rubber' }), x, 0.14, z)
  }

  // catargul fix
  const mastX = 0.46
  for (const z of [-0.26, 0.26]) at(body, piece(0.08, 2.35, 0.08, COLORS.steelDark, { surface: 'paint' }), mastX, 1.28, z)
  at(body, piece(0.08, 0.08, 0.6, COLORS.steelDark, { surface: 'paint' }), mastX, 2.42)

  // catargul telescopic: urcă după furci, când acestea trec de ~1,95 m
  const inner = new THREE.Group()
  inner.userData.live = true
  for (const z of [-0.19, 0.19]) at(inner, piece(0.06, 2.25, 0.06, COLORS.steelLight, { surface: 'paint' }), mastX + 0.03, 1.25, z)
  at(inner, piece(0.06, 0.06, 0.44, COLORS.accentOrange, { surface: 'paint' }), mastX + 0.03, 2.36)
  group.add(inner)

  // căruciorul cu furci
  const carriage = new THREE.Group()
  carriage.userData.live = true
  carriage.position.set(mastX + 0.08, 0.25, 0)
  at(carriage, piece(0.06, 0.46, 0.66, COLORS.accentOrange, { surface: 'paint' }), 0, 0.22)
  for (const z of [-0.22, 0.22]) at(carriage, piece(0.96, 0.04, 0.1, COLORS.steelDark, { surface: 'paint' }), 0.48, -0.02, z)
  const carry = new THREE.Group()
  carry.position.set(0.51, load.y / 2 + 0.005, 0)
  carriage.add(carry)
  group.add(carriage)

  group.add(bake(body))

  return {
    group,
    entity,
    carry,
    /** Înălțimea furcilor (m). */
    setFork(y: number) {
      carriage.position.y = y
      inner.position.y = Math.max(0, y - 1.95)
      redraw(group)
    },
    setBattery(percent: number) {
      setColor(battery, percent <= 22 ? COLORS.red : percent <= 45 ? COLORS.amber : COLORS.green)
      redraw(group)
    },
    setBeacon(hex: number) {
      setColor(beacon, hex)
      redraw(group)
    },
  }
}

// O stație de încărcare pentru AGV: stâlpul cu panoul verde, LED-ul (verde = liberă, galben =
// încarcă) și placa de contact de pe podea, în fața ei (spre -x).
export function createCharger(kit: Kit) {
  const group = new THREE.Group()
  const entity: { type: 'charger'; id?: string } = { type: 'charger' }
  group.userData = { entity }
  const body = new THREE.Group()

  const pedestal = kit.mesh(kit.box(0.42, 1.25, 0.62), COLORS.steelDark, { surface: 'paint' })
  pedestal.position.set(0, 0.625, 0)
  const face = kit.mesh(kit.box(0.06, 0.65, 0.44), COLORS.chargerFace, { surface: 'plastic' })
  face.position.set(-0.22, 0.72, 0)
  const pad = kit.mesh(kit.box(1.3, 0.03, 1.1), COLORS.chargerPad, { edges: SOFT_EDGES, castShadow: false, surface: 'plastic' })
  pad.position.set(-0.95, 0.02, 0)
  body.add(pedestal, face, pad)

  const led = kit.material(COLORS.green, { emissive: true, roughness: 0.25, live: true })
  const light = new THREE.Mesh(kit.cylinder(0.05, 0.05, 0.14, 10), led)
  light.position.set(0, 1.32, 0)
  group.add(light, bake(body))

  return {
    group,
    entity,
    setCharging(on: boolean) {
      setColor(led, on ? COLORS.amber : COLORS.green)
      redraw(group)
    },
  }
}
