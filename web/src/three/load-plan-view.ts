import * as THREE from 'three'
import { createContainer, type CargoBody } from './cargo/container.ts'
import { createGoods, type PlacedPiece } from './cargo/goods.ts'
import { createTrailer } from './cargo/trailer.ts'
import { frame, zoom as zoomCamera } from './framing.ts'
import { createLandmarks } from './landmarks.ts'
import { createViewport } from './viewport.ts'
import { createKit, owned, release } from './warehouse/core/kit.ts'
import { BACKGROUND_LINEAR, COLORS, EXPOSURE } from './warehouse/core/palette.ts'
import { createSurfaces } from './warehouse/core/surfaces.ts'
import { createEffects } from './warehouse/render/effects.ts'
import { createEnvironment } from './warehouse/render/environment.ts'
import { QUALITY, deviceQuality } from './warehouse/render/quality.ts'

// Vederea 3D a unei simulări de încărcare: containerul sau semiremorca (three/cargo), marfa așezată (cargo/goods.ts)
// și centrul ei de greutate, pe un platou de beton. Se desenează ca depozitul cu stratul „Texturi”
// (warehouse/core/surfaces.ts): vopsea, lemn, carton, aluminiu, cu reflexiile mediului și umbra de contact
// (render/effects.ts). Peretele lateral dinspre cameră și acoperișul se ascund, ca să se vadă marfa (setClosed(true)
// le arată).
//
// Vederea doar desenează și spune ce face mouse-ul: alegerea unei bucăți (onSelect), tragerea ei (onDrag, cu colțul
// unde ar ajunge, în mm, în axele așezării) și lăsarea ei (onDrop). Regulile și lipirea le aplică pagina, care
// desenează apoi poziția cu updateBox.

const MM = 0.001
const DRAG_FROM = 4 // de la câți pixeli de mișcare un clic devine tragere

/** De unde se privește: ansamblu, de sus, lateral, dinspre uși. */
export type Perspective = 'overview' | 'top' | 'side' | 'doors'

const directions: Record<Perspective, THREE.Vector3> = {
  overview: new THREE.Vector3(0.7, 0.5, 0.95).normalize(),
  top: new THREE.Vector3(0, 1, 0.012).normalize(),
  side: new THREE.Vector3(0, 0.2, 1).normalize(),
  doors: new THREE.Vector3(-0.95, 0.35, 0.4).normalize(),
}

/** Spațiul de desenat: caroseria (containerul uscat sau reefer, prelata sau izoterma) și interiorul (mm). */
export type HoldSpace = { body: 'dry' | 'reefer' | 'curtain' | 'insulated'; length: number; width: number; height: number }

/** Cât de departe e centrul de greutate de mijloc (culoarea semnului); fără: camionul, după diagrama lui. */
export type BalanceLevel = 'ok' | 'spreader' | 'off' | 'diagram'

export type PlanViewEvents = {
  onSelect(index: number | null): void
  onDrag(index: number, corner: { x: number; z: number }): void
  onDrop(index: number): void
}

/**
 * `container`: elementul scenei; `labels`: etichetele de la capete (față, uși), puse de pagină în el.
 * Aruncă o eroare fără WebGL.
 */
export function createPlanView<I extends { kind: 'pallet' | 'box' }>(container: HTMLElement, labels: [HTMLElement, HTMLElement], { onSelect, onDrag, onDrop }: PlanViewEvents) {
  const look = QUALITY[deviceQuality()]
  const landmarks = createLandmarks(labels)
  let width = 0
  let height = 0
  let body: CargoBody | null = null // containerul sau semiremorca
  let closed = false
  let perspective: Perspective = 'overview'
  let size = { L: 0, W: 0 } // interiorul, în m
  const viewport = createViewport(container, {
    background: new THREE.Color().setRGB(...BACKGROUND_LINEAR),
    fov: 36,
    exposure: EXPOSURE,
    pixelRatio: look.pixelRatio,
    effects: (scene, camera) => {
      const effects = createEffects(scene, camera, look)
      effects.edges.enabled = false // cu texturile, fără contururile desenului CAD (ca în depozit)
      return effects.passes
    },
    powerPreference: 'high-performance',
    onResize(w, h) {
      width = w
      height = h
      if (body) setPerspective(perspective)
    },
    onUpdate: () => cutaway(),
    onFrame: () => landmarks.update(camera, width, height),
  })
  const { scene, camera, renderer, controls } = viewport
  controls.dampingFactor = 0.08

  const surfaces = createSurfaces({ anisotropy: Math.min(8, renderer.capabilities.getMaxAnisotropy()) })
  surfaces.setTextured(true)
  const environment = createEnvironment(renderer)
  scene.environment = environment.texture
  scene.environmentIntensity = 0.45

  // lumina de afară, ca la depozit: soarele cu umbre și o lumină rece din partea opusă
  const sun = new THREE.DirectionalLight(0xffffff, 1.6)
  sun.castShadow = true
  sun.shadow.mapSize.setScalar(look.shadowMap)
  sun.shadow.bias = -0.0006
  sun.position.set(-9, 18, 12)
  Object.assign(sun.shadow.camera, { left: -13, right: 13, top: 9, bottom: -9, near: 1, far: 60 })
  const fill = new THREE.DirectionalLight(0xe0f2fe, 0.4)
  fill.position.set(10, 8, -12)
  scene.add(sun, fill)

  let kit = createKit(surfaces)
  const yard = createKit(surfaces) // platoul de beton: cât trăiește vederea
  scene.add(yard.mesh(yard.floorPlane(80, 80), yard.material(COLORS.ground, { surface: 'concrete' }), { castShadow: false }))

  const hold = new THREE.Group() // containerul sau semiremorca
  const cargo = new THREE.Group() // marfa, cu podeaua la y = 0
  const marks = new THREE.Group() // banda bună pentru centrul de greutate și semnul lui
  scene.add(hold, cargo, marks)
  const goods = createGoods<I>(surfaces)
  cargo.add(goods.group)

  let boxes: PlacedPiece<I>[] = []
  let colorOf: (item: I) => THREE.ColorRepresentation = () => COLORS.unassigned
  const selection = new THREE.LineSegments(
    new THREE.EdgesGeometry(new THREE.BoxGeometry(1, 1, 1)),
    new THREE.LineBasicMaterial({ color: COLORS.selection, depthTest: false }),
  )
  selection.renderOrder = 10
  selection.visible = false
  const refused = new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), new THREE.MeshBasicMaterial({ color: COLORS.red, transparent: true, opacity: 0.35, depthWrite: false }))
  refused.visible = false
  cargo.add(selection, refused)
  let selected: number | null = null

  /** Desenează spațiul și potrivește camera. */
  function setSpace(space: HoldSpace) {
    for (const child of [...hold.children]) release(child)
    kit.dispose()
    kit = createKit(surfaces)
    size = { L: space.length * MM, W: space.width * MM }
    const interior = { length: size.L, width: size.W, height: space.height * MM }
    body =
      space.body === 'dry' || space.body === 'reefer'
        ? createContainer(kit, { ...interior, body: space.body })
        : createTrailer(kit, { ...interior, body: space.body })
    hold.add(body.group)
    cargo.position.y = body.floor
    marks.position.y = body.floor
    landmarks.place(0, body.front, body.height + 0.25, 0)
    landmarks.place(1, body.rear, body.height + 0.25, 0)
    cutaway(true)
    setPerspective(perspective)
  }

  // peretele dinspre cameră (și acoperișul) ascuns, cât nu e cerut închis
  let shownSide: 1 | -1 | null | undefined
  function cutaway(force = false) {
    if (!body) return
    const side = closed ? null : camera.position.z >= 0 ? 1 : -1
    if (side === shownSide && !force) return
    shownSide = side
    body.setCutaway(side)
  }

  /** Închis (true): pereții și acoperișul se văd toți, ca la un container adevărat. */
  function setClosed(value: boolean) {
    closed = value
    cutaway(true)
  }

  /** Desenează marfa așezată (mm), fiecare bucată cu culoarea mărfii ei. */
  function setBoxes(placed: PlacedPiece<I>[], color: (item: I) => THREE.ColorRepresentation) {
    boxes = [...placed] // copia vederii: pagina hotărăște ce rămâne după o tragere
    colorOf = color
    goods.set(boxes, colorOf, size)
    refused.visible = false
    select(null)
  }

  // o cutie din scenă pe bucata dată (în mm, axele mărfii), mai mare cu `grow` mm de jur împrejur
  function fit(object: THREE.Object3D, box: PlacedPiece<I>, grow: number) {
    object.scale.set((box.l + 2 * grow) * MM, (box.h + 2 * grow) * MM, (box.w + 2 * grow) * MM)
    object.position.set(size.L / 2 - (box.x + box.l / 2) * MM, (box.y + box.h / 2) * MM, -size.W / 2 + (box.z + box.w / 2) * MM)
  }

  /** Bucata i desenată la altă poziție (în timpul tragerii), cu roșu peste ea dacă acolo nu are voie să stea. */
  function updateBox(i: number, box: PlacedPiece<I>, allowed: boolean) {
    boxes[i] = box
    goods.set(boxes, colorOf, size)
    refused.visible = !allowed
    if (!allowed) fit(refused, box, 8)
    if (selected === i) fit(selection, box, 12)
  }

  /** Conturul de alegere în jurul bucății i (null: niciuna). */
  function select(i: number | null) {
    selected = i
    const box = i === null ? undefined : boxes[i]
    selection.visible = box !== undefined
    if (box) fit(selection, box, 12)
  }

  /**
   * Centrul de greutate (mm, sau null) și, la container, banda bună din mijloc (5% din lungime) și cea acceptată doar
   * cu spreadere (10%). `level` dă culoarea semnului.
   */
  function setBalance(centre: { x: number; y: number; z: number } | null, { level, bands }: { level: BalanceLevel | undefined; bands: boolean }) {
    for (const child of [...marks.children]) release(child)
    if (bands) {
      for (const [ratio, color, opacity] of [
        [0.1, COLORS.amber, 0.18],
        [0.05, COLORS.green, 0.3],
      ] as const) {
        const band = new THREE.Mesh(
          new THREE.PlaneGeometry(size.L * ratio, size.W).rotateX(-Math.PI / 2),
          new THREE.MeshBasicMaterial({ color, transparent: true, opacity, depthWrite: false }),
        )
        band.position.y = 0.003 + ratio * 0.01
        marks.add(owned(band))
      }
    }
    if (!centre) return
    const color = level === 'ok' ? COLORS.green : level === 'spreader' ? COLORS.amber : level === 'off' ? COLORS.red : COLORS.cyan
    const [x, y, z] = [size.L / 2 - centre.x * MM, centre.y * MM, -size.W / 2 + centre.z * MM]
    const mark = new THREE.Mesh(new THREE.SphereGeometry(0.09, 20, 14), new THREE.MeshBasicMaterial({ color, depthTest: false }))
    mark.position.set(x, y, z)
    mark.renderOrder = 11
    const line = new THREE.Line(
      new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(x, 0.01, z), new THREE.Vector3(x, y, z)]),
      new THREE.LineBasicMaterial({ color, depthTest: false }),
    )
    line.renderOrder = 11
    marks.add(owned(mark), owned(line))
  }

  function setPerspective(angle: Perspective) {
    perspective = angle
    if (body) frame(camera, controls, body, directions[angle])
  }

  // --- mouse-ul: alegerea și tragerea unei bucăți ---

  const raycaster = new THREE.Raycaster()
  const pointer = new THREE.Vector2()
  const plane = new THREE.Plane(new THREE.Vector3(0, 1, 0), 0)
  const hit = new THREE.Vector3()
  type Gesture = { index: null; from: { x: number; y: number } } | { index: number; from: { x: number; y: number }; grab: { dx: number; dz: number }; dragging: boolean }
  let gesture: Gesture | null = null

  function ray(event: PointerEvent) {
    const rect = renderer.domElement.getBoundingClientRect()
    pointer.set(((event.clientX - rect.left) / rect.width) * 2 - 1, -((event.clientY - rect.top) / rect.height) * 2 + 1)
    raycaster.setFromCamera(pointer, camera)
  }

  // punctul de pe planul tragerii, în axele mărfii (mm): x de la capăt spre uși, z pe lățime
  function onPlane() {
    if (!raycaster.ray.intersectPlane(plane, hit)) return null
    return { x: (size.L / 2 - hit.x) * 1000, z: (hit.z + size.W / 2) * 1000 }
  }

  function down(event: PointerEvent) {
    if (event.button !== 0 || !goods.hits) return
    ray(event)
    const [first] = raycaster.intersectObject(goods.hits, false)
    const box = first?.instanceId === undefined ? undefined : boxes[first.instanceId]
    if (!first || !box) {
      gesture = { index: null, from: { x: event.clientX, y: event.clientY } }
      return
    }
    // ținută de mână: camera nu se mai rotește până la ridicarea butonului
    controls.enabled = false
    plane.constant = -first.point.y
    const point = onPlane() ?? { x: box.x, z: box.z }
    gesture = { index: first.instanceId!, from: { x: event.clientX, y: event.clientY }, grab: { dx: point.x - box.x, dz: point.z - box.z }, dragging: false }
    renderer.domElement.setPointerCapture(event.pointerId)
  }

  function move(event: PointerEvent) {
    if (gesture?.index == null) return
    if (!gesture.dragging && Math.hypot(event.clientX - gesture.from.x, event.clientY - gesture.from.y) < DRAG_FROM) return
    if (!gesture.dragging) {
      gesture.dragging = true
      onSelect(gesture.index)
    }
    ray(event)
    const point = onPlane()
    if (point) onDrag(gesture.index, { x: Math.round(point.x - gesture.grab.dx), z: Math.round(point.z - gesture.grab.dz) })
  }

  function up(event: PointerEvent) {
    if (!gesture) return
    const ended = gesture
    gesture = null
    controls.enabled = true
    if (ended.index !== null && ended.dragging) onDrop(ended.index)
    else if (Math.hypot(event.clientX - ended.from.x, event.clientY - ended.from.y) < DRAG_FROM) onSelect(ended.index)
  }

  // înaintea controalelor camerei (faza de captură), ca să le poată opri când se ține o bucată
  container.addEventListener('pointerdown', down, { capture: true })
  renderer.domElement.addEventListener('pointermove', move)
  renderer.domElement.addEventListener('pointerup', up)
  renderer.domElement.addEventListener('pointercancel', up)

  function dispose() {
    container.removeEventListener('pointerdown', down, { capture: true })
    landmarks.hide()
    goods.dispose()
    for (const child of [...hold.children, ...marks.children]) release(child)
    kit.dispose()
    yard.dispose()
    scene.environment = null
    environment.dispose()
    surfaces.dispose()
    viewport.dispose()
  }

  return {
    setSpace,
    setBoxes,
    updateBox,
    select,
    setBalance,
    setClosed,
    setPerspective,
    zoom: (factor: number) => zoomCamera(camera, controls, factor),
    dispose,
  }
}

export type PlanView<I extends { kind: 'pallet' | 'box' }> = ReturnType<typeof createPlanView<I>>
