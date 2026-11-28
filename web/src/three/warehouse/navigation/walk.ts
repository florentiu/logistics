import * as THREE from 'three'
import type { OrbitControls } from 'three/addons/controls/OrbitControls.js'
import { MM, walkObstacles, type Bounds, type Layout } from '../../../warehouse/layout.ts'

// Plimbarea prin depozit, la ochii unui om de 1,7 m: W/S sau săgețile sus/jos merg înainte și
// înapoi, A/D pășesc în lături, săgețile stânga/dreapta (sau Q/E) întorc, Shift aleargă; trasul cu
// mouse-ul (sau cu degetul) privește în jur. Nu se trece prin rafturi, stâlpi, echipamente sau
// pereții halei. Camera merge singură (controalele de orbită sunt oprite cât ține plimbarea).
// Rotița, ca în Street View: înainte mărește (zoom, până la ~×4), înapoi micșorează la loc, iar de
// acolo încă puțin înapoi ridică lin camera deasupra locului unde e omul, în vederea obișnuită.

/** Ochii unui om de 1,7 m (m). */
export const EYE = 1.6

const RADIUS = 0.3 // cât ocupă omul (m)
const WALK = 1.4 // m/s
const RUN = 3.6
const TURN = 1.9 // rad/s, cu săgețile
const LOOK = 0.0035 // rad pe pixel, cu mouse-ul
const PITCH = 1.3 // cât poate privi în sus sau în jos (rad)
const FOV = 70 // unghiul de vedere al unui om (camera de ansamblu are unul îngust)
const ZOOM_FOV = 17 // cel mai mărit (≈ ×4)
const ZOOM_STEP = 0.85 // un clic de rotiță: unghiul de vedere ori atât
const EXIT_PULL = 140 // cât se mai trage înapoi de la vederea întreagă ca să iasă (deltaY, ~un clic și jumătate)
const EXIT_TIME = 1.1 // s: ridicarea până deasupra
const AERIAL = { ahead: 2.5, back: 12, up: 12 } // m: unde ajunge camera, față de om

/** Ce face omul: tastele și butoanele de pe ecran (press). */
export type WalkAction = 'forward' | 'back' | 'left' | 'right' | 'turnLeft' | 'turnRight' | 'run'

const KEYS: Partial<Record<string, WalkAction>> = {
  KeyW: 'forward',
  ArrowUp: 'forward',
  KeyS: 'back',
  ArrowDown: 'back',
  KeyA: 'left',
  KeyD: 'right',
  ArrowLeft: 'turnLeft',
  KeyQ: 'turnLeft',
  ArrowRight: 'turnRight',
  KeyE: 'turnRight',
  ShiftLeft: 'run',
  ShiftRight: 'run',
}

/** Un punct pe podea (m). */
type Spot = { x: number; z: number }

/** Unde e omul (m) și încotro privește (radiani). */
export type WalkState = { x: number; z: number; yaw: number; pitch: number }

/**
 * element: desenul scenei (trasul cu mouse-ul, rotița); onExit: plimbarea s-a încheiat singură (Esc, rotița);
 * keys: unde se ascultă tastele (fereastra; în teste, altceva).
 */
export type WalkOptions = {
  camera: THREE.PerspectiveCamera
  controls: OrbitControls
  element: HTMLElement
  onExit?: () => void
  keys?: Pick<Window, 'addEventListener' | 'removeEventListener'>
}

/** Tasta e pentru un câmp de scris, nu pentru scenă. */
const typing = (target: EventTarget | null) => {
  const element = target as Partial<HTMLElement> | null
  return Boolean(element?.isContentEditable) || /^(INPUT|TEXTAREA|SELECT)$/.test(element?.tagName ?? '')
}

export function createWalk({ camera, controls, element, onExit, keys = globalThis.window }: WalkOptions) {
  let active = false
  let obstacles: Bounds[] = []
  let hall = { L: 0, W: 0 }
  let yaw = 0
  let pitch = 0
  const held = new Set<WalkAction>()
  const position = new THREE.Vector3()
  const look = new THREE.Vector3()
  const saved = { position: new THREE.Vector3(), target: new THREE.Vector3(), fov: camera.fov }
  let drag: { x: number; y: number } | null = null
  let fovGoal = FOV
  let pull = 0 // cât s-a tras înapoi de la vederea întreagă
  let pullAt = 0
  // ieșirea spre ansamblu, în curs: cât a trecut (0…1), de unde pleacă camera și unde privea, unde ajunge și ce privește
  let leaving: { t: number; from: THREE.Vector3; look: THREE.Vector3; fov: number; to: THREE.Vector3; target: THREE.Vector3 } | null = null
  const now = () => globalThis.performance?.now() ?? Date.now()

  /** Punctul (m) e liber: în hală și nu peste ceva. */
  function free(x: number, z: number) {
    if (x < RADIUS || z < RADIUS || x > hall.L - RADIUS || z > hall.W - RADIUS) return false
    return !obstacles.some((o) => x > o.minX - RADIUS && x < o.maxX + RADIUS && z > o.minZ - RADIUS && z < o.maxZ + RADIUS)
  }

  /** Cel mai apropiat loc liber de (x, z), căutat pe cercuri tot mai mari. */
  function nearestFree(x: number, z: number): Spot {
    if (free(x, z)) return { x, z }
    for (let r = 0.25; r < 40; r += 0.25) {
      const steps = Math.max(8, Math.round((2 * Math.PI * r) / 0.25))
      for (let i = 0; i < steps; i++) {
        const a = (i / steps) * Math.PI * 2
        const px = x + Math.cos(a) * r
        const pz = z + Math.sin(a) * r
        if (free(px, pz)) return { x: px, z: pz }
      }
    }
    return { x: hall.L / 2, z: hall.W / 2 }
  }

  function aim() {
    look.set(-Math.sin(yaw) * Math.cos(pitch), Math.sin(pitch), -Math.cos(yaw) * Math.cos(pitch)).add(position)
    camera.position.copy(position)
    camera.lookAt(look)
  }

  function onKeyDown(event: KeyboardEvent) {
    if (typing(event.target) || event.ctrlKey || event.metaKey || event.altKey) return
    if (event.code === 'Escape') {
      event.preventDefault()
      stop()
      onExit?.()
      return
    }
    const action = KEYS[event.code]
    if (!action) return
    event.preventDefault() // săgețile nu mai derulează pagina
    held.add(action)
  }

  function onKeyUp(event: KeyboardEvent) {
    const action = KEYS[event.code]
    if (action) held.delete(action)
  }

  const clear = () => held.clear()

  function onPointerDown(event: PointerEvent) {
    if (event.button !== 0) return
    drag = { x: event.clientX, y: event.clientY }
  }

  function onPointerMove(event: PointerEvent) {
    if (!drag || !event.buttons) {
      drag = null
      return
    }
    const sensitivity = LOOK * (camera.fov / FOV) // mărit: mai fin
    yaw -= (event.clientX - drag.x) * sensitivity
    pitch = THREE.MathUtils.clamp(pitch - (event.clientY - drag.y) * sensitivity, -PITCH, PITCH)
    drag = { x: event.clientX, y: event.clientY }
    aim()
  }

  const onPointerUp = () => {
    drag = null
  }

  /** Rotița: mărește, micșorează, iar de la vederea întreagă, încă înapoi, iese spre ansamblu. */
  function onWheel(event: WheelEvent) {
    if (!active || leaving) return
    event.preventDefault()
    const delta = event.deltaY * (event.deltaMode === 1 ? 16 : event.deltaMode === 2 ? 100 : 1)
    const steps = Math.min(3, Math.abs(delta) / 100) // un clic de mouse ≈ 100; un trackpad, mai puțin, des
    if (delta < 0) {
      fovGoal = Math.max(ZOOM_FOV, fovGoal * ZOOM_STEP ** steps)
      pull = 0
    } else if (fovGoal < FOV - 0.01) {
      fovGoal = Math.min(FOV, fovGoal / ZOOM_STEP ** steps)
      pull = 0
    } else if (delta > 0) {
      if (now() - pullAt > 700) pull = 0 // o tragere nouă
      pullAt = now()
      pull += delta
      if (pull >= EXIT_PULL) leave()
    }
  }

  /** Spre ansamblu: camera urcă lin deasupra locului unde e omul, privind încotro privea el. */
  function leave() {
    const dx = -Math.sin(yaw)
    const dz = -Math.cos(yaw)
    const target = new THREE.Vector3(
      THREE.MathUtils.clamp(position.x + dx * AERIAL.ahead, 0, hall.L),
      0,
      THREE.MathUtils.clamp(position.z + dz * AERIAL.ahead, 0, hall.W),
    )
    leaving = {
      t: 0,
      from: camera.position.clone(),
      look: look.clone(),
      fov: camera.fov,
      to: target.clone().add(new THREE.Vector3(-dx * AERIAL.back, AERIAL.up, -dz * AERIAL.back)),
      target,
    }
    held.clear()
    drag = null
  }

  /**
   * Pornește plimbarea: din punctul dat (at), cu fața spre facing, sau, cu state, de unde era omul înainte; fără
   * ele, din punctul privit acum.
   */
  function start(layout: Layout, { at = null, facing = null, state = null }: { at?: Spot | null; facing?: Spot | null; state?: WalkState | null } = {}) {
    leaving = null
    pull = 0
    fovGoal = FOV
    obstacles = walkObstacles(layout)
    hall = { L: layout.building.length * MM, W: layout.building.width * MM }
    saved.position.copy(camera.position)
    saved.target.copy(controls.target)
    saved.fov = camera.fov
    controls.enabled = false
    camera.fov = FOV
    camera.updateProjectionMatrix()

    // de unde pornește: punctul dat sau cel privit acum, pe podea; cu fața ca privirea de acum
    const from = at ?? { x: controls.target.x, z: controls.target.z }
    const spot = nearestFree(from.x, from.z)
    position.set(spot.x, EYE, spot.z)
    if (facing) {
      yaw = Math.atan2(-(facing.x - spot.x), -(facing.z - spot.z))
    } else {
      const direction = camera.getWorldDirection(new THREE.Vector3())
      yaw = Math.atan2(-direction.x, -direction.z)
    }
    pitch = facing ? -0.12 : 0
    if (state) {
      // unde era omul înainte (pagina luată din nou)
      const back = nearestFree(state.x, state.z)
      position.set(back.x, EYE, back.z)
      yaw = state.yaw
      pitch = state.pitch
    }
    held.clear()
    active = true
    aim()

    keys.addEventListener('keydown', onKeyDown)
    keys.addEventListener('keyup', onKeyUp)
    keys.addEventListener('blur', clear)
    element.addEventListener('pointerdown', onPointerDown)
    element.addEventListener('pointermove', onPointerMove)
    element.addEventListener('pointerup', onPointerUp)
    element.addEventListener('wheel', onWheel, { passive: false })
  }

  /**
   * Oprește plimbarea. Implicit camera se întoarce unde era înainte; cu `target`, rămâne unde e
   * (după ieșirea spre ansamblu) și privește punctul dat.
   */
  function stop({ target = null }: { target?: THREE.Vector3 | null } = {}) {
    if (!active) return
    active = false
    held.clear()
    drag = null
    keys.removeEventListener('keydown', onKeyDown)
    keys.removeEventListener('keyup', onKeyUp)
    keys.removeEventListener('blur', clear)
    element.removeEventListener('pointerdown', onPointerDown)
    element.removeEventListener('pointermove', onPointerMove)
    element.removeEventListener('pointerup', onPointerUp)
    element.removeEventListener('wheel', onWheel)
    leaving = null
    if (target) {
      controls.target.copy(target)
    } else {
      // camera înapoi unde era, cu orbita pornită
      camera.position.copy(saved.position)
      controls.target.copy(saved.target)
    }
    camera.fov = saved.fov
    camera.updateProjectionMatrix()
    controls.enabled = true
    controls.update()
  }

  /** Mută omul după tastele ținute; alunecă pe lângă ce nu se poate traversa. */
  function update(dt: number) {
    if (!active || dt <= 0) return
    if (leaving) {
      // urcă întâi (înălțimea mai repede), apoi se trage înapoi; unghiul de vedere, înapoi la cel de ansamblu
      leaving.t = Math.min(1, leaving.t + dt / EXIT_TIME)
      const k = leaving.t
      const smooth = k * k * (3 - 2 * k)
      const rise = 1 - (1 - k) ** 3
      camera.position.lerpVectors(leaving.from, leaving.to, smooth)
      camera.position.y = leaving.from.y + (leaving.to.y - leaving.from.y) * rise
      camera.lookAt(look.lerpVectors(leaving.look, leaving.target, smooth))
      camera.fov = leaving.fov + (saved.fov - leaving.fov) * smooth
      camera.updateProjectionMatrix()
      if (k >= 1) {
        stop({ target: leaving.target })
        onExit?.()
      }
      return
    }
    if (Math.abs(camera.fov - fovGoal) > 0.01) {
      camera.fov += (fovGoal - camera.fov) * (1 - Math.exp(-12 * dt))
      camera.updateProjectionMatrix()
    }
    if (held.has('turnLeft')) yaw += TURN * dt
    if (held.has('turnRight')) yaw -= TURN * dt
    const ahead = (held.has('forward') ? 1 : 0) - (held.has('back') ? 1 : 0)
    const side = (held.has('right') ? 1 : 0) - (held.has('left') ? 1 : 0)
    if (ahead || side) {
      const speed = ((held.has('run') ? RUN : WALK) * dt) / (ahead && side ? Math.SQRT2 : 1)
      const dx = (-Math.sin(yaw) * ahead + Math.cos(yaw) * side) * speed
      const dz = (-Math.cos(yaw) * ahead - Math.sin(yaw) * side) * speed
      if (free(position.x + dx, position.z)) position.x += dx
      if (free(position.x, position.z + dz)) position.z += dz
    }
    aim()
  }

  return {
    start,
    stop,
    update,
    /** Butoanele de pe ecran (tabletă): o acțiune ținută sau lăsată. */
    press(action: WalkAction, on: boolean) {
      if (on) held.add(action)
      else held.delete(action)
    },
    get active() {
      return active
    },
    /** Iese acum spre ansamblu (rotița trasă înapoi). */
    get leaving() {
      return Boolean(leaving)
    },
    /** Unde e omul (m) și încotro privește, ca plimbarea să continue după ce pagina se ia din nou. */
    get state(): WalkState | null {
      return active ? { x: position.x, z: position.z, yaw, pitch } : null
    },
    dispose: () => stop(),
  }
}
