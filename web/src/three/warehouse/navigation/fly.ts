import * as THREE from 'three'
import type { OrbitControls } from 'three/addons/controls/OrbitControls.js'
import type { Bounds } from '../../../warehouse/layout.ts'

// Zborul peste depozit din tastatură, în vederea obișnuită (nu în plimbare): W/S sau săgețile
// sus/jos merg înainte și înapoi (încotro privește camera, pe orizontală), A/D sau săgețile
// stânga/dreapta în lături, Q/E rotesc în jurul punctului privit, R/F (sau + și −, PageUp și
// PageDown) apropie și depărtează, Shift grăbește. Camera și punctul privit se mută împreună, la
// aceeași înălțime (unghiul nu se schimbă), mai repede când camera e departe, cu pornire și oprire
// line, și nu ies din hală (cu o margine). Ca la un joc de strategie: mouse-ul rămâne pentru rotit.

type FlyAction = 'forward' | 'back' | 'left' | 'right' | 'turnLeft' | 'turnRight' | 'in' | 'out' | 'fast'

const KEYS: Partial<Record<string, FlyAction>> = {
  KeyW: 'forward',
  ArrowUp: 'forward',
  KeyS: 'back',
  ArrowDown: 'back',
  KeyA: 'left',
  ArrowLeft: 'left',
  KeyD: 'right',
  ArrowRight: 'right',
  KeyQ: 'turnLeft',
  KeyE: 'turnRight',
  KeyR: 'in',
  Equal: 'in',
  NumpadAdd: 'in',
  PageUp: 'in',
  KeyF: 'out',
  Minus: 'out',
  NumpadSubtract: 'out',
  PageDown: 'out',
  ShiftLeft: 'fast',
  ShiftRight: 'fast',
}

const TURN = 1.3 // rad/s
const ZOOM = 1.2 // cât se apropie sau depărtează pe secundă (exponent)
const FAST = 3 // de câte ori, cu Shift
const EASE = 9 // cât de repede ajunge la viteza cerută (1/s)

/**
 * Viteza (m/s) după cât de departe e camera de punctul privit: cam jumătate din ce se vede pe ecran
 * pe secundă (de sus, mai repede; de aproape, încet, ca să nimerești un raft).
 */
export function flySpeed(distance: number) {
  return THREE.MathUtils.clamp(distance * 0.45, 2.5, 40)
}

/** Tasta e pentru un câmp de scris, nu pentru scenă. */
const typing = (target: EventTarget | null) => {
  const element = target as Partial<HTMLElement> | null
  return Boolean(element?.isContentEditable) || /^(INPUT|TEXTAREA|SELECT)$/.test(element?.tagName ?? '')
}

/**
 * keys: unde se ascultă tastele (fereastra; în teste, altceva); enabled: acum se poate zbura (nu în plimbare).
 */
export type FlyOptions = {
  camera: THREE.PerspectiveCamera
  controls: OrbitControls
  keys?: Pick<Window, 'addEventListener' | 'removeEventListener'>
  enabled?: () => boolean
}

export function createFly({ camera, controls, keys = globalThis.window, enabled = () => true }: FlyOptions) {
  const held = new Set<FlyAction>()
  const velocity = new THREE.Vector3() // m/s, pe orizontală
  let spin = 0 // rad/s
  let zoom = 0 // pe secundă
  let bounds: Bounds | null = null // unde poate fi punctul privit (m)
  const up = new THREE.Vector3(0, 1, 0)
  const forward = new THREE.Vector3()
  const right = new THREE.Vector3()
  const wanted = new THREE.Vector3()
  const offset = new THREE.Vector3()
  const step = new THREE.Vector3()

  function onKeyDown(event: KeyboardEvent) {
    if (!enabled() || typing(event.target) || event.ctrlKey || event.metaKey || event.altKey) return
    const action = KEYS[event.code]
    if (!action) return
    event.preventDefault() // săgețile și PageUp/PageDown nu mai derulează pagina
    held.add(action)
  }

  function onKeyUp(event: KeyboardEvent) {
    const action = KEYS[event.code]
    if (action) held.delete(action)
  }

  const clear = () => held.clear()
  keys.addEventListener('keydown', onKeyDown)
  keys.addEventListener('keyup', onKeyUp)
  keys.addEventListener('blur', clear)

  const axis = (plus: FlyAction, minus: FlyAction) => (held.has(plus) ? 1 : 0) - (held.has(minus) ? 1 : 0)

  /** Încotro e „înainte” pe podea: unde privește camera; de drept în sus, susul ecranului. */
  function ahead() {
    camera.getWorldDirection(forward)
    forward.y = 0
    if (forward.lengthSq() < 1e-8) forward.set(0, 1, 0).applyQuaternion(camera.quaternion).setY(0)
    if (forward.lengthSq() < 1e-8) forward.set(0, 0, -1)
    forward.normalize()
    right.set(-forward.z, 0, forward.x)
  }

  return {
    /** Unde poate ajunge punctul privit (m); null = oriunde. */
    setBounds(box: Bounds | null) {
      bounds = box
    },
    /** La fiecare cadru: mută camera după tastele ținute. Întoarce true dacă s-a mișcat. */
    update(dt: number) {
      if (!enabled()) {
        held.clear()
        velocity.set(0, 0, 0)
        spin = 0
        zoom = 0
        return false
      }
      const fast = held.has('fast') ? FAST : 1
      const ease = 1 - Math.exp(-EASE * dt)
      const target = controls.target
      const distance = camera.position.distanceTo(target)

      ahead()
      wanted.set(0, 0, 0).addScaledVector(forward, axis('forward', 'back')).addScaledVector(right, axis('right', 'left'))
      if (wanted.lengthSq() > 0) wanted.normalize().multiplyScalar(flySpeed(distance) * fast)
      velocity.lerp(wanted, ease)
      spin += (axis('turnLeft', 'turnRight') * TURN * Math.min(fast, 2) - spin) * ease
      zoom += (axis('out', 'in') * ZOOM * Math.min(fast, 2) - zoom) * ease
      if (velocity.lengthSq() < 1e-4 && Math.abs(spin) < 1e-3 && Math.abs(zoom) < 1e-3) {
        velocity.set(0, 0, 0)
        spin = 0
        zoom = 0
        return false
      }

      // mutarea: punctul privit (rămâne în hală) și camera, împreună
      step.copy(velocity).multiplyScalar(dt)
      const x = bounds ? THREE.MathUtils.clamp(target.x + step.x, bounds.minX, bounds.maxX) : target.x + step.x
      const z = bounds ? THREE.MathUtils.clamp(target.z + step.z, bounds.minZ, bounds.maxZ) : target.z + step.z
      step.set(x - target.x, 0, z - target.z)
      target.add(step)
      camera.position.add(step)

      // rotitul și apropierea, în jurul punctului privit
      offset.subVectors(camera.position, target)
      if (spin) offset.applyAxisAngle(up, spin * dt)
      if (zoom)
        offset.setLength(THREE.MathUtils.clamp(offset.length() * Math.exp(zoom * dt), controls.minDistance, controls.maxDistance))
      camera.position.copy(target).add(offset)
      camera.lookAt(target)
      return true
    },
    get moving() {
      return held.size > 0 || velocity.lengthSq() > 0 || spin !== 0 || zoom !== 0
    },
    dispose() {
      keys.removeEventListener('keydown', onKeyDown)
      keys.removeEventListener('keyup', onKeyUp)
      keys.removeEventListener('blur', clear)
      held.clear()
    },
  }
}
