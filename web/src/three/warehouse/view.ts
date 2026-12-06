import * as THREE from 'three'
import type { WarehouseLayout } from '../../api/generated.ts'
import { createViewport } from '../viewport.ts'
import { SHADOW_ONLY, createKit, owned, release } from './core/kit.ts'
import { BACKGROUND_LINEAR, COLORS, EXPOSURE, hexColor } from './core/palette.ts'
import { createSurfaces } from './core/surfaces.ts'
import {
  MM,
  layoutBounds,
  layoutSlots,
  normalizeLayout,
  piecesBounds,
  rackFrame,
  rackLength,
  rackToWorld,
  dockFrame,
  type Bounds,
  type Layout,
  type LayoutDock,
  type Slot,
} from '../../warehouse/layout.ts'
import { createGround, createZones } from './hall/floor.ts'
import { createHallFloor } from './hall/hall.ts'
import { createHallShell, type HallShell } from './hall/shell.ts'
import { createRackLayer } from './racks/racks.ts'
import type { RackEntity } from './racks/parts.ts'
import { TRUCK_OFFSET, createDock } from './hall/dock.ts'
import { createTruck, type Truck, type TruckOptions } from './equipment/truck.ts'
import { equipmentFactory, type EquipmentPiece } from './equipment/registry.ts'
import { createStockLayer, type StockItem } from './stock/stock.ts'
import { cameraPresets, createCameraRig, type CameraPresets } from './navigation/camera.ts'
import { createWalk, type WalkAction, type WalkState } from './navigation/walk.ts'
import { createWalkLabels } from './navigation/walk-labels.ts'
import { createPointers, pointerSpots } from './stock/pointers.ts'
import { createFly } from './navigation/fly.ts'
import { createGoodsHighlight, goodsOnRay } from './stock/highlight.ts'
import { createGhosts } from './stock/ghosts.ts'
import { createEffects } from './render/effects.ts'
import type { Edges } from './render/edges.ts'
import { createEnvironment } from './render/environment.ts'
import { QUALITY, deviceQuality } from './render/quality.ts'

// Scena unui depozit, din configurația lui (warehouse/layout.ts): hala, zonele, rafturile, rampele și
// echipamentele, cu stocul pe locații deasupra. Pagina îi dă documentul (setLayout), stocul
// (setStock) și ascultă ce se alege cu un clic (onSelect: o locație, un rând, din plăcuța lui de
// sus, un echipament sau nimic). Locația aleasă e scoasă în evidență (select); rândul ales e adus
// în față, cu celelalte rafturi aproape transparente (selectRack).
// Se desenează doar ce s-a schimbat (viewport.ts, onDemand): fiecare funcție de aici care schimbă
// scena cere un cadru nou (viewport.invalidate), iar camera mișcată și piesele care se schimbă
// singure (redraw.ts) sunt prinse de buclă.
// Implicit e un desen CAD; stratul „textures” (setLayers) îl face realist: fiecare piesă cu
// suprafața ei (core/surfaces.ts), reflexiile mediului în locul cerului și fără contururi. Fără
// ceață: depozitul se vede întreg de oricât de departe.
//
// const view = createWarehouseView(element, { onSelect: (hit) => … });
// view.setLayout(layout);
// view.setStock({ occupied: [{ code: "A-01-1", color: 0x2563eb }], blocked: ["B-04-2"] });
// view.select("A-01-1", { focus: true });
// view.selectRack("rack-A");
// …
// view.dispose(); // la plecarea de pe pagină

/** Ce e în scenă cu un nume de clic (userData.entity): plăcuța unui rând, un echipament, camionul unei rampe. */
type SceneEntity = RackEntity | EquipmentPiece['entity']

/**
 * Ce e sub clic sau sub mouse: o locație (cu locul ei în scenă), plăcuța unui rând (tot rândul), un echipament din
 * document (id-ul lui) sau camionul tras la o rampă (rampa lui); object: piesa lovită.
 */
export type Hit = { type: 'location'; code: string; slot: Slot } | (SceneEntity & { object: THREE.Object3D })

/**
 * Stocul pe locații: cele ocupate, cu culoarea clasei de marfă („#2563eb” sau număr) și, dacă se știe, ocuparea
 * (fill, 1 = plină), și codurile celor blocate.
 */
export type StockState = {
  occupied: { code: string; color?: string | number | null; fill?: number | null }[]
  blocked: string[]
}

/** Straturile scenei: hala (stâlpii, pereții și acoperișul), etichetele, texturile (desenul realist) și harta de căldură a ocupării. */
export type Layers = { structure: boolean; labels: boolean; textures: boolean; heat: boolean }

/** Unde e camera și unde privește (m), ca să fie pusă la loc după o reîncărcare a paginii. */
export type CameraState = { position: number[]; target: number[] }

/**
 * onSelect, onHover: ce e sub clic sau sub mouse (null: nimic). keyboard: camera se mută și din tastatură, peste
 * depozit (fly.ts; nu în editor, unde săgețile mută rafturile); quality: cât de bine se desenează
 * (render/quality.ts), implicit după dispozitiv (pe tablete, „low”); grid: caroiajul de 1 m pe teren, doar în
 * editor (acolo se așază lucrurile pe hală); measure: contorul de cadre (stats, viewport.ts).
 */
export type WarehouseViewOptions = {
  onSelect?: (hit: Hit | null) => void
  onHover?: (hit: Hit | null) => void
  keyboard?: boolean
  quality?: keyof typeof QUALITY
  grid?: boolean
  measure?: boolean
}

/** Rampa: documentul ei, piesa din scenă și camionul tras la ea acum (showTruck). */
type DockPlace = { dock: LayoutDock; group: THREE.Group; truck: Truck | null }

/** Piesele unei configurații desenate, după id. labels: tot ce se ascunde cu stratul etichetelor. */
type Parts = {
  docks: Map<string, DockPlace>
  equipment: Map<string, EquipmentPiece>
  labels: THREE.Object3D[]
  zones: ReturnType<typeof createZones>
  shell: HallShell
  heat: THREE.Group
}

const _matrix = new THREE.Matrix4()
const _size = new THREE.Vector3()
const _color = new THREE.Color()
const _up = new THREE.Vector3(0, 1, 0)

/** Un contur de cutie (selecția, hover), desenat peste tot (fără test de adâncime). */
function outlineBox(color: number, opacity = 1) {
  const box = new THREE.LineSegments(
    new THREE.EdgesGeometry(new THREE.BoxGeometry(1, 1, 1)),
    new THREE.LineBasicMaterial({ color, depthTest: false, transparent: opacity < 1, opacity }),
  )
  box.renderOrder = 10
  box.visible = false
  box.matrixAutoUpdate = false
  return box
}

/** Așază conturul pe o locație: ce e în ea (cutia, coletele, paleții), cu puțin loc în jur. */
function wrapSlot(outline: THREE.LineSegments, slot: Slot) {
  const { x, z, w, h, d } = piecesBounds(slot)
  outline.matrix
    .makeRotationAxis(_up, slot.angle)
    .setPosition(slot.x, slot.y, slot.z)
    .multiply(_matrix.makeTranslation(x, h / 2, z))
    .multiply(_matrix.makeScale(w + 0.22, h + 0.22, d + 0.24))
  outline.visible = true
}

export function createWarehouseView(
  container: HTMLElement,
  { onSelect, onHover, keyboard = false, quality = deviceQuality(), grid = false, measure = false }: WarehouseViewOptions = {},
) {
  const look = QUALITY[quality]
  let layout: Layout | null = null
  let presets: CameraPresets | null = null
  let slots: Slot[] = []
  let byCode = new Map<string, Slot>()
  let root = new THREE.Group()
  let parts: Parts | null = null
  let stockState: StockState = { occupied: [], blocked: [] }
  let filter: Set<string> | null = null
  let selected: string | null = null // codul locației alese
  let chosenRack: string | null = null // id-ul rândului ales (în față, celelalte aproape transparente)
  let fitted = false
  const layers: Layers = { structure: true, labels: true, textures: false, heat: false }
  const tickers = new Set<(dt: number) => void>()
  let outlines: Edges | null = null // contururile CAD (render/edges.ts), oprite cu texturile

  const viewport = createViewport(container, {
    background: new THREE.Color().setRGB(...BACKGROUND_LINEAR),
    fov: 36,
    far: 240,
    exposure: EXPOSURE,
    pixelRatio: look.pixelRatio,
    effects: (scene, camera) => {
      const effects = createEffects(scene, camera, look)
      outlines = effects.edges
      return effects.passes
    },
    powerPreference: 'high-performance',
    onDemand: true,
    measure,
    onResize() {
      if (layout) presets = cameraPresets(layout, camera)
    },
    onUpdate(dt) {
      if (walk.active) {
        walk.update(dt)
        const at = walk.state // null dacă plimbarea tocmai s-a încheiat (rotița, spre ansamblu)
        if (at) walkLabels.update(slots, at.x, at.z, layers.labels)
      } else {
        if (fly?.update(dt)) rig.stop() // tastele opresc o mutare în curs sau urmărirea
        rig.update(dt)
      }
      pointers.update(dt, camera)
      chosenGoods.update(dt)
      if (walk.active !== eyeLevel) atEyeLevel(walk.active)
      const inside = walk.active && layers.structure
      if (inside !== indoors) goIndoors(inside)
      for (const tick of tickers) tick(dt)
      cutaway()
    },
    // rafturile și marfa: ce se vede din camera cadrului acesta, cu detaliul cât se vede pe ecran (racks.ts, stock.ts)
    onDraw() {
      racks.update(camera, renderer.domElement.height)
      stock.update(camera, renderer.domElement.height)
    },
  })
  const { scene, camera, controls, renderer } = viewport
  // texturile trăiesc cât scena; trusa (refăcută la fiecare document) le atașează materialele ei
  const surfaces = createSurfaces({
    anisotropy: Math.min(8, renderer.capabilities.getMaxAnisotropy()),
    onChange: () => {
      refreshGhosts()
      viewport.invalidate() // o textură s-a încărcat
    },
  })
  const environment = createEnvironment(renderer)
  let kit = createKit(surfaces)
  const rig = createCameraRig(viewport)
  // plimbarea la ochii unui om (walk.ts); Esc o oprește, iar pagina află prin onWalkExit
  let onWalkExit: (() => void) | null = null
  const walk = createWalk({ camera, controls, element: renderer.domElement, onExit: () => onWalkExit?.() })
  // zborul peste depozit, din tastatură (WASD, săgețile, Q/E, R/F), cât nu e plimbare
  const fly = keyboard ? createFly({ camera, controls, enabled: () => !walk.active && controls.enabled }) : null
  // în plimbare, etichetele la nivelul omului: codurile locațiilor din jur, pe grinzi, și plăcuțele
  // rândurilor coborâte la ochi (sus, pe capătul raftului, nu se văd din culoar)
  const walkLabels = createWalkLabels()
  scene.add(walkLabels.group)
  const SIGN_AT_EYE = 1.95 // m: plăcuța rândului, puțin peste ochi
  let eyeLevel = false

  /** Stratul „Texturi”: suprafețele reale, reflexiile mediului, fără contururi. */
  function updateTextures() {
    viewport.invalidate()
    const on = layers.textures
    surfaces.setTextured(on)
    scene.environment = on ? environment.texture : null
    if (outlines) outlines.enabled = !on
    aimLights()
    parts?.zones.setTextured(on)
  }

  function atEyeLevel(on: boolean) {
    viewport.invalidate()
    eyeLevel = on
    if (!on) walkLabels.clear()
    // în plimbare rafturile sunt toate pline (ca în realitate); după ea, iar rândul ales în față
    focusOn(on ? null : chosenRack)
    racks.lowerSigns(on ? SIGN_AT_EYE : null)
  }
  controls.dampingFactor = 0.06
  controls.maxPolarAngle = Math.PI / 2 - 0.02
  // mutatul cu mouse-ul (clic dreapta, sau Ctrl/Shift + trage) pe podea, nu în planul ecranului:
  // punctul privit rămâne la aceeași înălțime, oricât de aproape ar fi camera
  controls.screenSpacePanning = false

  // lumina de studio: cerul, soarele cu umbre și o lumină rece din partea opusă. În plimbare, hala e
  // închisă (pereți, acoperiș, lămpi: hall/shell.ts) și lumina e a lămpilor: albă, de sus, cu
  // umbrele drept sub rafturi, iar podeaua de beton o întoarce, gri.
  const sky = new THREE.HemisphereLight(0xffffff, 0xdbeafe, 1.08)
  const sun = new THREE.DirectionalLight(0xffffff, 0.9)
  sun.castShadow = true
  sun.shadow.bias = -0.0006
  sun.shadow.camera.layers.enable(SHADOW_ONLY) // și piesele care doar fac umbră (paleții, stock.ts)
  const fill = new THREE.DirectionalLight(0xe0f2fe, 0.35)
  scene.add(sky, sun, sun.target, fill, fill.target, root)
  // environment: cât luminează mediul (render/environment.ts) cu texturile, în locul cerului
  const LIGHTS = {
    outdoors: {
      sky: 0xffffff,
      ground: 0xdbeafe,
      skyIntensity: 1.08,
      sun: new THREE.Vector3(-15, 36, 25).normalize(),
      sunIntensity: 0.9,
      fill: 0.35,
      environment: 0.4,
    },
    indoors: {
      sky: 0xfff8ef,
      ground: 0xc9ced6,
      skyIntensity: 2.1,
      sun: new THREE.Vector3(-0.22, 1, 0.16).normalize(),
      sunIntensity: 1.1,
      fill: 0.25,
      environment: 0.6,
    },
  }
  let indoors = false
  const lit = { cx: 0, cz: 0, radius: 10 }

  /** Lumina după loc: afară (ansamblul) sau înăuntru (plimbarea); cu texturile, mediul în locul cerului. */
  function aimLights() {
    const light = indoors ? LIGHTS.indoors : LIGHTS.outdoors
    sky.color.set(light.sky)
    sky.groundColor.set(light.ground)
    sky.intensity = layers.textures ? 0 : light.skyIntensity
    scene.environmentIntensity = light.environment
    sun.intensity = light.sunIntensity
    fill.intensity = light.fill
    sun.position.set(lit.cx, 0, lit.cz).addScaledVector(light.sun, lit.radius * 1.7)
  }

  function goIndoors(on: boolean) {
    viewport.invalidate()
    indoors = on
    aimLights()
  }

  /** Hala, ca un container în simularea de încărcare: de afară, deschisă spre cameră; în plimbare, închisă. */
  function cutaway() {
    if (parts?.shell.setCutaway(walk.active ? null : camera.position)) viewport.invalidate()
  }

  // rafturile (în loturi, racks.ts) și stocul trăiesc cât scena: o configurație nouă le dă doar ce au de desenat
  const racks = createRackLayer(surfaces)
  const stock = createStockLayer(surfaces)
  const selection = outlineBox(COLORS.selection)
  const hover = outlineBox(COLORS.hover, 0.85)
  scene.add(racks.group, stock.group, selection, hover)

  // marfa de sub mouse și cea a locației alese, scoase în evidență (highlight.ts); pe o locație
  // goală, conturul ei (hover, selection)
  const hoverGoods = createGoodsHighlight({ color: COLORS.hover, opacity: 0.26 })
  const chosenGoods = createGoodsHighlight({ color: COLORS.selection, opacity: 0.26, pulse: 0.3, edges: false })
  scene.add(hoverGoods.group, chosenGoods.group)
  let fills = new Map<string, number | null>() // cod → ocuparea (1 = plină; null: nu se știe), doar locațiile cu marfă
  let hovered: string | null = null

  /** Locația cu codul dat, dacă e pe plan. */
  const slotOf = (code: string | null) => (code ? (byCode.get(code) ?? null) : null)

  // cu o locație aleasă, celelalte rafturi (și marfa lor) aproape transparente: nu mai încurcă
  // vederea (ghosts.ts); nu și în plimbare
  const ghosts = createGhosts()
  let focused: string | null = null // id-ul raftului din față, sau null

  function focusOn(rackId: string | null) {
    const next = walk.active ? null : rackId
    if (next === focused || !parts) return
    focused = next
    fadeOthers()
    stock.setFilter(fullStock())
    viewport.invalidate()
  }

  /** Raftul din față desenat separat, iar celelalte estompate (cu materialele lor de acum). */
  function fadeOthers() {
    ghosts.restore()
    racks.setFront(focused)
    if (focused) ghosts.fade(racks.behind())
  }

  /** Materialele s-au schimbat (texturile): fantomele lor se refac. */
  function refreshGhosts() {
    if (focused) fadeOthers()
  }

  // săgețile roșii deasupra rafturilor cu ce s-a căutat (pointers.ts)
  const pointers = createPointers()
  scene.add(pointers.mesh)
  let pointed: string[] = []

  function placePointers() {
    viewport.invalidate()
    if (layout) pointers.set(pointerSpots(layout, byCode, pointed))
  }

  // locațiile, ca volume invizibile: ținta clicurilor (instanceId = indexul din slots)
  let targets: THREE.InstancedMesh | null = null
  const targetMaterial = new THREE.MeshBasicMaterial({ visible: false })

  function fitLights(bounds: Bounds) {
    const cx = (bounds.minX + bounds.maxX) / 2
    const cz = (bounds.minZ + bounds.maxZ) / 2
    const radius = Math.max(10, Math.hypot(bounds.maxX - bounds.minX, bounds.maxZ - bounds.minZ) / 2)
    Object.assign(lit, { cx, cz, radius })
    sun.target.position.set(cx, 0, cz)
    aimLights()
    const shadow = sun.shadow.camera
    const reach = radius * 1.25
    Object.assign(shadow, { left: -reach, right: reach, top: reach, bottom: -reach, near: 1, far: radius * 4 })
    shadow.updateProjectionMatrix()
    const size = (radius > 60 ? 2 : 1) * look.shadowMap
    if (sun.shadow.mapSize.x !== size) {
      sun.shadow.mapSize.set(size, size)
      sun.shadow.map?.dispose()
      sun.shadow.map = null
    }
    fill.target.position.set(cx, 0, cz)
    fill.position.set(cx, 0, cz).addScaledVector(new THREE.Vector3(22, 16, -22).normalize(), radius * 1.7)

    camera.far = radius * 9
    camera.updateProjectionMatrix()
    controls.minDistance = 3
    controls.maxDistance = radius * 2.75
  }

  function buildTargets() {
    if (targets) {
      targets.removeFromParent()
      targets.geometry.dispose()
      targets.dispose()
    }
    const boxes = new THREE.InstancedMesh(new THREE.BoxGeometry(1, 1, 1), targetMaterial, Math.max(1, slots.length))
    boxes.count = slots.length
    slots.forEach((slot, i) => {
      boxes.setMatrixAt(
        i,
        _matrix
          .makeRotationAxis(_up, slot.angle)
          .setPosition(slot.x, slot.y + slot.clearance / 2, slot.z)
          .multiply(new THREE.Matrix4().makeScale(Math.max(0.1, slot.width - 0.1), Math.max(0.1, slot.clearance - 0.05), slot.depth)),
      )
    })
    boxes.instanceMatrix.needsUpdate = true
    boxes.computeBoundingSphere()
    boxes.computeBoundingBox()
    scene.add(boxes)
    targets = boxes
  }

  /** Harta de căldură, din nou goală (setHeat o umple). */
  function emptyHeat(into: Parts) {
    release(into.heat)
    into.heat = new THREE.Group()
    into.heat.visible = layers.heat
    root.add(into.heat)
    return into.heat
  }

  /** Construiește scena din document. Camera rămâne unde e, în afară de prima dată (sau cu fit). */
  function setLayout(document: WarehouseLayout, { fit = !fitted }: { fit?: boolean } = {}) {
    viewport.invalidate()
    if (walk.active) {
      // alt depozit: plimbarea s-a încheiat (pagina află, ca la Esc) și începe din nou
      walk.stop()
      onWalkExit?.()
    }
    if (eyeLevel) atEyeLevel(false)
    const next = normalizeLayout(document)
    layout = next
    ghosts.dispose() // fantomele sunt ale materialelor vechi
    focused = null
    if (parts) {
      release(root)
      kit.dispose()
      kit = createKit(surfaces)
      root = new THREE.Group()
      scene.add(root)
    }
    const bounds = layoutBounds(next)
    const zones = createZones(kit, next.zones)
    root.add(createGround(bounds, { grid }))
    root.add(createHallFloor(kit, next.building))
    const shell = createHallShell(kit, next)
    shell.group.visible = layers.structure
    root.add(shell.group)
    root.add(zones.group)
    const heat = new THREE.Group()
    heat.visible = layers.heat
    const built: Parts = { docks: new Map(), equipment: new Map(), labels: [zones.labels], zones, shell, heat }
    parts = built
    updateTextures()

    racks.set(next.racks)
    built.labels.push(racks.signs)

    for (const dock of next.docks) {
      const group = createDock(kit, dock, next.building)
      built.labels.push(group.userData.labels)
      root.add(group)
      built.docks.set(dock.id, { dock, group, truck: null })
    }

    for (const item of next.equipment) {
      const factory = equipmentFactory(item.kind)
      if (!factory) continue // un fel pe care scena nu-l știe (din altă versiune): sărit
      const piece = factory(kit, item)
      piece.group.position.set(item.x * MM, 0, item.z * MM)
      piece.group.rotation.y = (item.rotation * Math.PI) / 180
      piece.entity.id = item.id
      built.equipment.set(item.id, piece)
      root.add(piece.group)
    }

    for (const group of built.labels) group.visible = layers.labels
    root.add(heat)

    ;({ slots, byCode } = layoutSlots(next))
    buildTargets()
    placeStock()
    if (selected && !byCode.has(selected)) select(null)
    selectRack(chosenRack) // altă configurație: rândul, dacă mai e, din nou în față
    placePointers()

    fitLights(bounds)
    // zborul: punctul privit rămâne deasupra halei (cu o margine), nu pleacă spre camioane
    fly?.setBounds({ minX: -2, minZ: -2, maxX: next.building.length * MM + 2, maxZ: next.building.width * MM + 2 })
    presets = cameraPresets(next, camera)
    if (fit) {
      rig.moveTo(presets.overview, { instant: true })
      fitted = true
    }
  }

  /** Marfa care rămâne plină: a rândului din față sau, altfel, ce s-a căutat (null: toată). */
  function fullStock() {
    return focused ? new Set(slots.filter((slot) => slot.rack === focused).map((slot) => slot.code)) : filter
  }

  /** Marfa pe locațiile ei, din stoc și configurație. */
  function placeStock() {
    viewport.invalidate()
    const occupied: StockItem[] = []
    for (const { code, color, fill = null } of stockState.occupied) {
      const slot = byCode.get(code)
      if (slot) occupied.push({ slot, color: hexColor(color), fill })
    }
    const blocked = stockState.blocked.flatMap((code) => byCode.get(code) ?? [])
    stock.set(occupied, blocked, fullStock())
    fills = new Map(occupied.map(({ slot, fill }) => [slot.code, fill]))
    // marfa s-a schimbat: și evidențierile
    if (selected) select(selected)
    hoverOn(slotOf(hovered))
  }

  /** Sub mouse: marfa locației, dacă are; altfel conturul ei. Locația aleasă e deja în evidență. */
  function hoverOn(slot: Slot | null) {
    // mouse-ul peste aceeași locație nu schimbă nimic; cine schimbă marfa sau alegerea cere singur
    if ((slot?.code ?? null) !== hovered) viewport.invalidate()
    hovered = slot?.code ?? null
    if (slot && slot.code !== selected) {
      if (fills.has(slot.code)) {
        hoverGoods.show(slot, fills.get(slot.code) ?? null)
        hover.visible = false
      } else {
        hoverGoods.hide()
        wrapSlot(hover, slot)
      }
    } else {
      hoverGoods.hide()
      hover.visible = false
    }
  }

  /** Stocul pe locații (StockState). Întoarce codurile care nu sunt în configurație (locații fără loc pe plan). */
  function setStock({ occupied = [], blocked = [] }: Partial<StockState>) {
    stockState = { occupied, blocked }
    placeStock()
    if (layers.heat) showOccupancy()
    return [...new Set([...occupied.map((o) => o.code), ...blocked])].filter((code) => !byCode.has(code))
  }

  /** Doar locațiile date rămân pline (căutarea); null = toate. */
  function setFilter(codes: string[] | null) {
    filter = codes ? new Set(codes) : null
    stock.setFilter(fullStock())
    viewport.invalidate()
  }

  /**
   * Harta de căldură pe rânduri: o valoare 0…1 pe raft (id), de la albastru (rece) la roșu. Un singur
   * obiect (instanțe), cu culoarea fiecărui raft: un apel de desenare, oricâte rafturi ar fi.
   */
  function setHeat(values: Map<string, number> | null) {
    if (!layout || !parts) return
    viewport.invalidate()
    const heat = emptyHeat(parts)
    if (!values) return
    const racks = layout.racks.filter((rack) => values.has(rack.id))
    if (racks.length === 0) return
    const boxes = owned(
      new THREE.InstancedMesh(
        new THREE.BoxGeometry(1, 1, 1),
        new THREE.MeshBasicMaterial({ transparent: true, opacity: 0.34, depthWrite: false }),
        racks.length,
      ),
    )
    racks.forEach((rack, i) => {
      const frame = rackFrame(rack)
      const height = rack.height * MM
      _size.set(rackLength(rack) * MM + 0.15, height + 0.08, rack.depth * MM + 0.14)
      boxes.setMatrixAt(
        i,
        _matrix
          .makeRotationY(frame.angle)
          .scale(_size)
          .setPosition(frame.x, height / 2, frame.z),
      )
      const value = THREE.MathUtils.clamp(values.get(rack.id) ?? 0, 0, 1)
      boxes.setColorAt(i, _color.setHSL((1 - value) * 0.55, 0.85, 0.5))
    })
    boxes.computeBoundingSphere()
    heat.add(boxes)
  }

  /**
   * O hartă de căldură a paginii (de exemplu activitatea pe rânduri), în locul celei de ocupare:
   * valorile 0…1 pe raft (id); null o ascunde.
   */
  function showHeat(values: Map<string, number> | null) {
    layers.heat = false
    setHeat(values)
    if (parts) parts.heat.visible = Boolean(values)
  }

  /** Căldura după ocupare: cât din locațiile fiecărui rând e plin. */
  function showOccupancy() {
    const total = new Map<string, number>()
    const full = new Map<string, number>()
    const occupied = new Set(stockState.occupied.map((o) => o.code))
    for (const slot of slots) {
      total.set(slot.rack, (total.get(slot.rack) ?? 0) + 1)
      if (occupied.has(slot.code)) full.set(slot.rack, (full.get(slot.rack) ?? 0) + 1)
    }
    setHeat(new Map([...total].map(([rack, n]) => [rack, (full.get(rack) ?? 0) / n])))
  }

  function setLayers(changes: Partial<Layers>) {
    viewport.invalidate()
    Object.assign(layers, changes)
    if (!parts) return
    parts.shell.group.visible = layers.structure
    for (const group of parts.labels) group.visible = layers.labels
    if ('textures' in changes) updateTextures()
    if ('heat' in changes) {
      if (layers.heat) showOccupancy()
      parts.heat.visible = layers.heat
    }
  }

  function select(code: string | null, { focus = false }: { focus?: boolean } = {}) {
    viewport.invalidate()
    const slot = slotOf(code)
    selected = slot ? slot.code : null
    if (!slot) {
      selection.visible = false
      chosenGoods.hide()
      hoverOn(slotOf(hovered))
      return
    }
    // cu marfă: doar marfa ei, care pulsează; goală: conturul locației (unde ar sta marfa)
    if (fills.has(slot.code)) {
      selection.visible = false
      chosenGoods.show(slot, fills.get(slot.code) ?? null)
    } else {
      wrapSlot(selection, slot)
      chosenGoods.hide()
    }
    hoverOn(slotOf(hovered)) // cea de sub mouse poate fi chiar ea, sau cea aleasă înainte
    if (focus) rig.focus(new THREE.Vector3(slot.x, slot.y + 0.4, slot.z))
  }

  /** Rândul ales (id), în față: celelalte rafturi, cu marfa lor, aproape transparente; null = niciunul. */
  function selectRack(id: string | null) {
    chosenRack = id && racks.has(id) ? id : null
    focusOn(chosenRack)
  }

  /**
   * Un camion tras la rampă (de la Sosiri sau Încărcare: cel care e acolo acum), sau niciunul
   * (null). Opțiunile sunt ale camionului (gantry: podul rulant). Întoarce camionul, pentru uși și roți.
   */
  function showTruck(dockId: string, options: TruckOptions | null = {}) {
    viewport.invalidate()
    const place = parts?.docks.get(dockId)
    if (!place || !layout) return null
    if (place.truck) {
      release(place.truck.group)
      place.truck = null
    }
    if (options === null) return null
    const truck = createTruck(kit, options)
    const frame = dockFrame(place.dock, layout.building)
    const at = rackToWorld(frame, TRUCK_OFFSET, 0)
    truck.group.position.set(at.x, 0, at.z)
    truck.group.rotation.y = frame.angle
    truck.entity.dock = dockId
    root.add(truck.group)
    place.truck = truck
    return truck
  }

  /** Unghiul camerei: overview, top, racks, dock (lin, sau pe loc cu instant). */
  function setPerspective(name: keyof CameraPresets, { instant = false }: { instant?: boolean } = {}) {
    if (walk.active) {
      walk.stop()
      onWalkExit?.()
    }
    const preset = presets?.[name]
    if (preset) rig.moveTo(preset, { instant })
  }

  // ---------- clic și hover ----------
  const raycaster = new THREE.Raycaster()
  const ndc = new THREE.Vector2()
  const down = new THREE.Vector2()

  /** Piesa care are numele de clic (userData.entity): ea sau cea mai apropiată dintre cele care o cuprind. */
  function owner(object: THREE.Object3D | null) {
    while (object && !object.userData.entity) object = object.parent
    return object
  }

  function hitAt(event: PointerEvent): Hit | null {
    if (!parts || !targets) return null
    const rect = renderer.domElement.getBoundingClientRect()
    ndc.set(((event.clientX - rect.left) / rect.width) * 2 - 1, -((event.clientY - rect.top) / rect.height) * 2 + 1)
    raycaster.setFromCamera(ndc, camera)
    // plăcuțele rândurilor (alegerea rândului) doar cât se văd: raza nu se uită la ce e ascuns
    const signs: THREE.Object3D[] = layers.labels ? racks.signTargets() : []
    const objects = [
      targets,
      ...signs,
      ...[...parts.equipment.values()].map((e) => e.group),
      ...[...parts.docks.values()].flatMap((d) => (d.truck ? [d.truck.group] : [])),
    ]
    const hits = raycaster.intersectObjects(objects, true).filter((hit) => !(hit.object as THREE.Line).isLine)
    // locațiile sunt volume nevăzute: una din fața plăcuței unui rând o acoperă doar cu marfa ei,
    // altfel prin ea se vede plăcuța, iar clicul e al ei
    const sign = hits.find((hit) => entityOf(hit)?.type === 'rack')
    for (const hit of hits) {
      if (hit.object === targets && hit.instanceId !== undefined) {
        const slot = slots[hit.instanceId]
        const goods = fills.has(slot.code) ? goodsOnRay(slot, fills.get(slot.code) ?? null, raycaster.ray) : null
        if (sign && (goods === null || goods > sign.distance)) continue
        return { type: 'location', code: slot.code, slot }
      }
      const entity = entityOf(hit)
      if (entity) return { ...entity, object: hit.object }
    }
    return null
  }

  /** Ce are nume de clic în locul lovit: plăcuța unui rând (racks.ts) sau piesa cu userData.entity. */
  function entityOf(hit: THREE.Intersection): SceneEntity | null {
    return racks.signAt(hit) ?? (owner(hit.object)?.userData.entity as SceneEntity | undefined) ?? null
  }

  const element = renderer.domElement
  const onDown = (event: PointerEvent) => down.set(event.clientX, event.clientY)
  const onUp = (event: PointerEvent) => {
    if (Math.hypot(event.clientX - down.x, event.clientY - down.y) > 5) return // a rotit camera
    const hit = hitAt(event)
    // pe o locație: doar ea; pe plăcuța unui rând: tot rândul, în față
    select(hit?.type === 'location' ? hit.code : null)
    selectRack(hit?.type === 'rack' ? hit.id : null)
    onSelect?.(hit)
  }
  let pending: number | null = null
  const onMove = (event: PointerEvent) => {
    if (event.pointerType !== 'mouse' || event.buttons) return
    if (pending) return
    pending = requestAnimationFrame(() => {
      pending = null
      const hit = hitAt(event)
      hoverOn(hit?.type === 'location' ? hit.slot : null)
      element.style.cursor = hit ? 'pointer' : ''
      onHover?.(hit)
    })
  }
  const onLeave = () => {
    hoverOn(null)
    element.style.cursor = ''
  }
  element.addEventListener('pointerdown', onDown)
  element.addEventListener('pointerup', onUp)
  element.addEventListener('pointermove', onMove)
  element.addEventListener('pointerleave', onLeave)

  return {
    setRendering: viewport.setRendering,
    /** Cât de bine se desenează: „high” sau „low” (render/quality.ts). */
    quality,
    /** Contorul de cadre, cu measure (viewport.ts): ultima secundă, sau null. */
    get stats() {
      return viewport.stats
    },
    /** S-a desenat ultimul cadru? (false în repaus: nimic nu s-a schimbat) */
    get drawing() {
      return viewport.drawing
    },
    /** Mărimea desenului, în pixelii plăcii video (nu CSS). */
    get pixels() {
      return { width: renderer.domElement.width, height: renderer.domElement.height }
    },
    setLayout,
    setStock,
    setFilter,
    /** Săgeți roșii, plutind deasupra rafturilor locațiilor date (rezultatele căutării); null sau [] = niciuna. */
    point(codes: string[] | null) {
      pointed = codes ?? []
      placePointers()
    },
    setHeat,
    showHeat,
    setLayers,
    select,
    selectRack,
    setPerspective,
    showTruck,
    /**
     * Plimbarea prin depozit, la ochii unui om (true pornește, false oprește). Pornește în fața
     * locației alese, privind spre ea, de unde era omul (state) sau unde privește camera acum. onExit: la Esc.
     */
    walk(on: boolean, { onExit = null, state = null }: { onExit?: (() => void) | null; state?: WalkState | null } = {}) {
      if (!layout) return
      if (!on) {
        walk.stop()
        return
      }
      onWalkExit = onExit
      rig.stop()
      const slot = slotOf(selected)
      if (state) {
        walk.start(layout, { state })
      } else if (slot) {
        // în culoar, în fața locației: fața raftului e spre -z în sistemul lui
        const away = slot.depth / 2 + 1.6
        walk.start(layout, {
          at: { x: slot.x - Math.sin(slot.angle) * away, z: slot.z - Math.cos(slot.angle) * away },
          facing: { x: slot.x, z: slot.z },
        })
      } else {
        walk.start(layout)
      }
    },
    get walking() {
      return walk.active
    },
    /** Unde e omul în plimbare (de dat înapoi lui walk(true, { state })); null fără plimbare. */
    walkState: () => walk.state,
    /** Un buton de mers de pe ecran (forward, back, left, right, turnLeft, turnRight, run), ținut sau lăsat. */
    walkPress: (action: WalkAction, on: boolean) => walk.press(action, on),
    /** Se apropie de o locație. */
    focus(code: string) {
      const slot = byCode.get(code)
      if (slot) rig.focus(new THREE.Vector3(slot.x, slot.y + 0.4, slot.z))
    },
    /** Unde e camera și unde privește (m), ca să fie pusă la loc după o reîncărcare a paginii. */
    cameraState(): CameraState {
      return { position: camera.position.toArray(), target: controls.target.toArray() }
    },
    /** Pune camera unde era (cameraState()), pe loc. */
    restoreCamera(state: CameraState | null) {
      if (!state) return
      rig.moveTo({ position: new THREE.Vector3().fromArray(state.position), target: new THREE.Vector3().fromArray(state.target) }, { instant: true })
    },
    /** Sunt rampe (unghiul „dock” există)? */
    hasPerspective: (name: keyof CameraPresets) => Boolean(presets?.[name]),
    /** Urmărește un obiect (un AGV); null = oprește. offset: de unde e privit (m, față de el). */
    follow: rig.follow,
    get layout() {
      return layout
    },
    get slots() {
      return slots
    },
    /** Materialul cutiilor din stoc și al cutiei din simularea culegerii. */
    cartonMaterial: stock.cartonMaterial,
    /** Texturile scenei (core/surfaces.ts): și piesele altora (simularea culegerii) le primesc. */
    surfaces,
    /** Un echipament din document, după id (cu animațiile lui). */
    equipment: (id: string) => parts?.equipment.get(id) ?? null,
    /** O rampă, după id: documentul ei, piesa din scenă și camionul tras la ea. */
    dock: (id: string) => parts?.docks.get(id) ?? null,
    /** O funcție chemată la fiecare cadru, cu dt (s); întoarce funcția care o oprește. */
    onTick(tick: (dt: number) => void) {
      tickers.add(tick)
      return () => {
        tickers.delete(tick)
      }
    },
    scene,
    camera,
    dispose() {
      if (pending) cancelAnimationFrame(pending)
      element.removeEventListener('pointerdown', onDown)
      element.removeEventListener('pointerup', onUp)
      element.removeEventListener('pointermove', onMove)
      element.removeEventListener('pointerleave', onLeave)
      walk.dispose()
      walkLabels.dispose()
      pointers.dispose()
      hoverGoods.dispose()
      chosenGoods.dispose()
      ghosts.dispose()
      fly?.dispose()
      tickers.clear()
      rig.dispose()
      stock.dispose()
      racks.dispose()
      targets?.geometry.dispose()
      targets?.dispose()
      targetMaterial.dispose()
      kit.dispose()
      scene.environment = null
      environment.dispose()
      surfaces.dispose()
      viewport.dispose()
    },
  }
}

export type WarehouseView = ReturnType<typeof createWarehouseView>
