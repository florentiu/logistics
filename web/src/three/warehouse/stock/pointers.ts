import * as THREE from 'three'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { COLORS } from '../core/palette.ts'
import { MM, type Layout, type Slot } from '../../../warehouse/layout.ts'
import { redraw } from '../../redraw.ts'

// Săgețile roșii care arată unde e ce s-a căutat: câte una deasupra fiecărei coloane de raft cu o
// locație găsită, cu vârful în jos. Când apar, urcă și coboară o dată, încet, apoi stau (scena nu
// se mai desenează pentru ele). De departe se fac mai mari (ca să se vadă și din ansamblu), dar nu
// trec de acoperiș. Toate sunt o singură plasă (instanțe), iar mișcarea o face placa video:
// procesorul pune locurile o dată (set) și trimite pe cadru doar timpul și locul camerei (update).

const MAX = 240 // câte săgeți, cel mult
const PERIOD = 2.6 // s: o urcare și o coborâre
const LIFT = 0.32 // m: cât urcă (la scara 1)
const GAP = 0.25 // m: între vârf și raft, jos (la scara 1)
const LENGTH = 0.8 // m: săgeata întreagă (la scara 1)

/** Săgeata: un con cu vârful în jos (la y = 0) și coada deasupra lui. */
export function arrowGeometry() {
  const head = new THREE.ConeGeometry(0.26, 0.38, 28).rotateX(Math.PI).translate(0, 0.19, 0)
  const shaft = new THREE.CylinderGeometry(0.085, 0.085, 0.44, 20).translate(0, 0.38 + 0.22, 0)
  const arrow = mergeGeometries([head.toNonIndexed(), shaft.toNonIndexed()])
  head.dispose()
  shaft.dispose()
  arrow.computeVertexNormals()
  return arrow
}

/** Unde stă o săgeată (m): deasupra raftului, cu locul rămas până la acoperiș (room). */
export type PointerSpot = { x: number; y: number; z: number; room: number }

/**
 * Unde stau săgețile locațiilor date (codurile): una deasupra fiecărei coloane de raft (niveluri ale
 * aceleiași coloane, o singură săgeată), puțin peste stâlpi, cu locul rămas până la acoperiș (m).
 * Codurile care nu sunt pe plan se sar.
 */
export function pointerSpots(layout: Pick<Layout, 'racks' | 'building'>, byCode: Map<string, Slot>, codes: string[]) {
  const racks = new Map(layout.racks.map((rack) => [rack.id, rack]))
  const roof = layout.building.height * MM
  const columns = new Map<string, PointerSpot>()
  for (const code of codes) {
    const slot = byCode.get(code)
    if (!slot) continue
    const key = `${slot.rack}:${slot.column}`
    if (columns.has(key)) continue
    const top = Math.max(slot.y + slot.clearance, (racks.get(slot.rack)?.height ?? 0) * MM) + 0.12
    columns.set(key, { x: slot.x, y: top, z: slot.z, room: roof - 0.3 - top })
  }
  return [...columns.values()]
}

/**
 * Mărimea și plutirea, pe placa video (în locul lui begin_vertex din three.js). Săgeata stă la locul
 * ei (instanceMatrix); de departe e mai mare (cel mult de 3 ori), dar încape sub acoperiș (room), și
 * urcă și coboară, fiecare cu faza ei.
 */
const glsl = (n: number) => n.toFixed(4) // un număr GLSL cu zecimale, și când e întreg
const FLOAT = /* glsl */ `
  vec3 spot = (modelMatrix * instanceMatrix * vec4(0.0, 0.0, 0.0, 1.0)).xyz;
  float wanted = clamp(distance(viewer, spot) / 22.0, 1.0, 3.0);
  float scale = max(0.5, min(wanted, room / ${glsl(GAP + LIFT + LENGTH)}));
  float wave = 0.5 + 0.5 * sin((time / ${glsl(PERIOD)} + float(gl_InstanceID) * 0.11) * 6.2831853);
  vec3 transformed = position * scale + vec3(0.0, (${glsl(GAP)} + ${glsl(LIFT)} * wave) * scale, 0.0);
`

type Uniforms = { time: THREE.IUniform<number>; viewer: THREE.IUniform<THREE.Vector3> }

/** Pune plutirea într-un material (al săgeților sau al umbrei lor), cu uniformele comune. */
function floating<M extends THREE.Material>(material: M, uniforms: Uniforms) {
  material.onBeforeCompile = (shader) => {
    Object.assign(shader.uniforms, uniforms)
    shader.vertexShader = shader.vertexShader
      .replace('#include <common>', '#include <common>\nuniform float time;\nuniform vec3 viewer;\nattribute float room;')
      .replace('#include <begin_vertex>', FLOAT)
  }
  return material
}

export function createPointers() {
  const geometry = arrowGeometry()
  const rooms = new THREE.InstancedBufferAttribute(new Float32Array(MAX), 1)
  geometry.setAttribute('room', rooms)
  // viewer: camera care privește (nu cea a umbrei, care desenează și ea săgețile)
  const uniforms: Uniforms = { time: { value: 0 }, viewer: { value: new THREE.Vector3() } }
  const material = floating(
    new THREE.MeshStandardMaterial({ color: COLORS.red, emissive: COLORS.red, emissiveIntensity: 0.4, roughness: 0.4, metalness: 0.05 }),
    uniforms,
  )
  const mesh = new THREE.InstancedMesh(geometry, material, MAX)
  const depth = floating(new THREE.MeshDepthMaterial(), uniforms)
  mesh.customDepthMaterial = depth
  mesh.name = 'pointers'
  mesh.count = 0
  mesh.visible = false
  mesh.castShadow = true // umbra care urcă și coboară pe raft arată și ea locul
  mesh.frustumCulled = false // se mișcă pe placa video: limitele de aici nu știu de asta
  mesh.userData.edges = false // nici conturul (render/edges.ts) nu știe unde e: fără contur
  const place = new THREE.Matrix4()
  let floated = PERIOD // cât au plutit de când au apărut (s); la PERIOD, stau

  return {
    mesh,
    /** Unde stau săgețile (pointerSpots). */
    set(points: PointerSpot[]) {
      const spots = points.slice(0, MAX)
      spots.forEach((spot, i) => {
        mesh.setMatrixAt(i, place.makeTranslation(spot.x, spot.y, spot.z))
        rooms.setX(i, spot.room)
      })
      mesh.instanceMatrix.needsUpdate = true
      rooms.needsUpdate = true
      floated = 0
      uniforms.time.value = 0
      mesh.count = spots.length
      mesh.visible = spots.length > 0
    },
    get count() {
      return mesh.count
    },
    /**
     * La fiecare cadru: locul camerei și, cât plutesc, timpul (restul îl face placa video). Se
     * opresc după o urcare și o coborâre, unde au pornit.
     */
    update(dt: number, camera: THREE.Camera) {
      uniforms.viewer.value.copy(camera.position)
      if (!mesh.visible || floated >= PERIOD) return
      floated = Math.min(PERIOD, floated + dt)
      uniforms.time.value = floated
      redraw(mesh)
    },
    dispose() {
      mesh.removeFromParent()
      geometry.dispose()
      material.dispose()
      depth.dispose()
      mesh.dispose()
    },
  }
}
