import * as THREE from 'three'
import type { OrbitControls } from 'three/addons/controls/OrbitControls.js'
import { dockFrame, layoutBounds, racksBounds, rackToWorld, type Layout } from '../../../warehouse/layout.ts'

// Camera scenei: unghiurile gata făcute (ansamblul, planul de sus, rafturile, prima rampă), calculate
// din mărimea depozitului, mutarea lină între ele, apropierea de un punct și urmărirea unui obiect
// (un AGV). Când omul trage cu mouse-ul, mutarea în curs se oprește.

const VIEWS = {
  overview: new THREE.Vector3(3.5, 21, 31).normalize(),
  racks: new THREE.Vector3(-11, 12.3, 21).normalize(),
  dock: new THREE.Vector3(-6.7, 5.3, 12.8),
}

/** Unde stă camera și unde privește. */
export type CameraView = { position: THREE.Vector3; target: THREE.Vector3 }

/** Unghiurile gata făcute: ansamblul și planul de sus, mereu; rafturile și prima rampă, dacă sunt. */
export type CameraPresets = { overview: CameraView; top: CameraView; racks?: CameraView; dock?: CameraView }

/** Un punct din care se privește, față de ce e privit (m). */
type Offset = { x: number; y: number; z: number }

/** Unde stă camera și unde privește, pentru fiecare unghi. */
export function cameraPresets(layout: Layout, camera: THREE.PerspectiveCamera) {
  const bounds = layoutBounds(layout)
  const cx = (bounds.minX + bounds.maxX) / 2
  const cz = (bounds.minZ + bounds.maxZ) / 2
  const radius = Math.hypot(bounds.maxX - bounds.minX, bounds.maxZ - bounds.minZ) / 2
  const half = Math.tan(THREE.MathUtils.degToRad(camera.fov) / 2)

  const overviewTarget = new THREE.Vector3(cx, 2, cz)
  // de sus: toată hala, cu o margine (lungimea pe orizontala ecranului, lățimea pe verticală)
  const L = layout.building.length / 1000
  const W = layout.building.width / 1000
  const height = Math.max(W / 2 / half, L / 2 / (half * Math.max(0.5, camera.aspect))) * 1.06
  const presets: CameraPresets = {
    overview: { target: overviewTarget, position: overviewTarget.clone().addScaledVector(VIEWS.overview, radius * 1.38) },
    top: { target: new THREE.Vector3(L / 2, 0, W / 2), position: new THREE.Vector3(L / 2, height, W / 2 + 0.1) },
  }

  const racks = racksBounds(layout)
  if (racks) {
    const target = new THREE.Vector3((racks.minX + racks.maxX) / 2, 2.2, (racks.minZ + racks.maxZ) / 2)
    const r = Math.hypot(racks.maxX - racks.minX, racks.maxZ - racks.minZ) / 2
    presets.racks = { target, position: target.clone().addScaledVector(VIEWS.racks, Math.max(8, r * 1.6)) }
  }

  const dock = layout.docks[0]
  if (dock) {
    const frame = dockFrame(dock, layout.building)
    const front = rackToWorld(frame, 1.5, 0)
    const eye = rackToWorld(frame, 1.5 + VIEWS.dock.x, VIEWS.dock.z)
    presets.dock = {
      target: new THREE.Vector3(front.x, 1.9, front.z),
      position: new THREE.Vector3(eye.x, 1.9 + VIEWS.dock.y, eye.z),
    }
  }
  return presets
}

export function createCameraRig({ camera, controls }: { camera: THREE.PerspectiveCamera; controls: OrbitControls }) {
  const transition = { active: false, position: new THREE.Vector3(), target: new THREE.Vector3() }
  const FOLLOW: Offset = { x: 6.5, y: 4.4, z: 7.2 } // din spate și de sus, cât să se vadă un AGV pe culoar
  const followed: { object: THREE.Object3D | null; offset: THREE.Vector3 } = { object: null, offset: new THREE.Vector3(FOLLOW.x, FOLLOW.y, FOLLOW.z) }
  const look = new THREE.Vector3()
  const eye = new THREE.Vector3()

  const stop = () => {
    transition.active = false
  }
  controls.addEventListener('start', stop)

  /** Mută camera (lin, sau pe loc cu instant). */
  function moveTo({ position, target }: CameraView, { instant = false }: { instant?: boolean } = {}) {
    followed.object = null
    if (instant) {
      camera.position.copy(position)
      controls.target.copy(target)
      transition.active = false
      controls.update()
      return
    }
    transition.position.copy(position)
    transition.target.copy(target)
    transition.active = true
  }

  return {
    moveTo,
    /** Se apropie de un punct (m), privit din offset. */
    focus(point: THREE.Vector3, offset = new THREE.Vector3(5.2, 3.2, 5.5)) {
      moveTo({ target: point, position: point.clone().add(offset) })
    },
    /** Urmărește un obiect din scenă (null = oprește), privit din offset (m, față de el). */
    follow(object: THREE.Object3D | null, { offset = FOLLOW }: { offset?: Offset } = {}) {
      followed.object = object
      followed.offset.set(offset.x, offset.y, offset.z)
      transition.active = false
    },
    get following() {
      return followed.object
    },
    /** Oprește mutarea și urmărirea (camera rămâne unde e). */
    stop() {
      transition.active = false
      followed.object = null
    },
    update(dt: number) {
      if (followed.object) {
        const p = followed.object.getWorldPosition(look)
        look.set(p.x, 1.1, p.z)
        eye.copy(look).add(followed.offset)
        const t = Math.min(1, dt * 4.5)
        controls.target.lerp(look, t)
        camera.position.lerp(eye, t)
        return
      }
      if (!transition.active) return
      const t = Math.min(1, dt * 5)
      camera.position.lerp(transition.position, t)
      controls.target.lerp(transition.target, t)
      if (camera.position.distanceTo(transition.position) < 0.05 && controls.target.distanceTo(transition.target) < 0.05) {
        transition.active = false
      }
    },
    dispose() {
      controls.removeEventListener('start', stop)
    },
  }
}
