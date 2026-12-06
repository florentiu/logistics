import * as THREE from 'three'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { createKit } from '../core/kit.ts'
import type { Surfaces } from '../core/surfaces.ts'
import { rackFrame, type LayoutRack } from '../../../warehouse/layout.ts'
import { rackModel, shapeKey } from './rack.ts'
import { createSigns } from './signs.ts'

// Toate rafturile depozitului, desenate în loturi (BatchedMesh): câte o piesă pentru fiecare material (cu umbrele și
// ordinea lui de desenare), pe tot depozitul, cu câte o instanță pe raft. Așa, rafturile cer câteva apeluri de
// desenare pe trecere, oricâte rânduri ar fi. Structura fiecărei forme de raft (rack.ts, shapeKey) se face o
// singură dată: rafturile la fel au aceeași geometrie.
//
// Ce se vede se hotărăște o dată pe cadru (update), pe celule de CELL m, și servește toate trecerile cadrului
// (umbrele, imaginea, contururile): celulele din afara cadrului nu se desenează, iar în cele de departe lipsesc
// piesele subțiri (sub THIN m), de unde ar avea sub un pixel pe ecran. Ce face umbră (stâlpișorii plăcuțelor de la
// sol) îl decupează three.js pentru fiecare cameră, și pentru a umbrei: umbra unei piese din afara cadrului poate
// cădea în el.
//
// Plăcuțele rândurilor le desenează signs.ts, tot pe tot depozitul. Rândul ales (setFront) se desenează separat,
// întreg, cu plăcuța lui, iar vederea estompează restul (behind).

/** Latura celulelor de decupare (m): câteva rânduri într-o celulă, câteva sute de celule într-o hală mare. */
const CELL = 32

/** Piesele mai subțiri de atât (m) lipsesc de departe: contravântuirile (5 cm), tijele, legăturile; stâlpii și grinzile rămân. */
const THIN = 0.06

/** Cum se desenează piesele unui lot: materialul, umbrele și ordinea de desenare (straturile de pe jos). */
type Look = { material: THREE.Material; castShadow: boolean; receiveShadow: boolean; renderOrder: number }

/** Geometria unei forme într-un lot, în sistemul raftului: întreagă și fără piesele subțiri (null: nimic, de departe). */
type Pieces = { full: THREE.BufferGeometry; thick: THREE.BufferGeometry | null }

/** O formă de raft: piesele ei pe loturi (după cheia lotului) și cutia structurii, în sistemul raftului. */
type Shape = { parts: Map<string, { look: Look; pieces: Pieces }>; box: THREE.Box3 }

/** Un lot: piesa care desenează, pentru toate formele, ce are același Look; geometriile fiecărei forme în ea. */
type Batch = { mesh: THREE.BatchedMesh; casts: boolean; ids: Map<Shape, { full: number; thick: number | null }> }

/** Un raft așezat: forma, locul pe hală, instanța lui din fiecare lot și celula. */
type Placed = {
  rack: LayoutRack
  shape: Shape
  matrix: THREE.Matrix4
  instances: { batch: Batch; id: number; full: number; thick: number | null }[]
  cell: Cell
}

/** O celulă a caroiajului: rafturile din ea, cutia lor și ce s-a hotărât ultima dată (null: încă nimic). */
type Cell = { racks: Placed[]; box: THREE.Box3; visible: boolean | null; detail: boolean | null }

const _frustum = new THREE.Frustum()
const _projection = new THREE.Matrix4()
const _eye = new THREE.Vector3()
const _size = new THREE.Vector3()
const _scale = new THREE.Vector3()

const lotKey = ({ material, castShadow, receiveShadow, renderOrder }: Look) => `${material.uuid}:${castShadow}:${receiveShadow}:${renderOrder}`

/** Grosimea piesei: latura din mijloc a cutiei ei (a unei grinzi, înălțimea; a unei polițe, adâncimea). */
function thickness(piece: THREE.Mesh) {
  if (!piece.geometry.boundingBox) piece.geometry.computeBoundingBox()
  piece.geometry.boundingBox!.getSize(_size).multiply(piece.getWorldScale(_scale))
  return [Math.abs(_size.x), Math.abs(_size.y), Math.abs(_size.z)].sort((a, b) => b - a)[1]!
}

/** Locul raftului pe hală: mutarea și rotația lui. */
function placement(rack: LayoutRack) {
  const frame = rackFrame(rack)
  return new THREE.Matrix4().makeRotationY(frame.angle).setPosition(frame.x, 0, frame.z)
}

/** `surfaces`: texturile scenei; fără ele (editorul, testele), rafturile rămân desenul CAD. */
export function createRackLayer(surfaces: Surfaces | null = null) {
  const kit = createKit(surfaces) // cât trăiește stratul: materialele și formele rămân între configurații
  const group = new THREE.Group()
  const lots = new THREE.Group() // loturile
  const front = new THREE.Group() // rândul ales, desenat separat
  const signs = createSigns(kit)
  group.add(lots, front, signs.group)
  const shapes = new Map<string, Shape>()
  let batches: Batch[] = []
  let placed = new Map<string, Placed>()
  let cells: Cell[] = []
  let chosen: Placed | null = null

  /** Forma raftului: din cele făcute deja, sau desenată acum, din structura felului lui. */
  function shapeOf(rack: LayoutRack) {
    const key = shapeKey(rack)
    const known = shapes.get(key)
    if (known) return known
    const structure = rackModel(rack).structure(kit, rack)
    structure.updateMatrixWorld(true)
    const lists = new Map<string, { look: Look; full: THREE.BufferGeometry[]; thick: THREE.BufferGeometry[] }>()
    const box = new THREE.Box3()
    structure.traverse((object) => {
      const piece = object as THREE.Mesh
      if (!piece.isMesh) return
      const look = { material: piece.material as THREE.Material, castShadow: piece.castShadow, receiveShadow: piece.receiveShadow, renderOrder: piece.renderOrder }
      const key = lotKey(look)
      let list = lists.get(key)
      if (!list) lists.set(key, (list = { look, full: [], thick: [] }))
      const geometry = piece.geometry.clone().applyMatrix4(piece.matrixWorld)
      geometry.computeBoundingBox()
      box.union(geometry.boundingBox!)
      list.full.push(geometry)
      if (thickness(piece) >= THIN) list.thick.push(geometry)
    })
    const parts = new Map<string, { look: Look; pieces: Pieces }>()
    for (const [key, { look, full, thick }] of lists) {
      const whole = mergeGeometries(full, false)!
      const far = thick.length === 0 ? null : thick.length === full.length ? whole : mergeGeometries(thick, false)!
      for (const geometry of full) geometry.dispose()
      parts.set(key, { look, pieces: { full: whole, thick: far } })
    }
    const shape = { parts, box }
    shapes.set(key, shape)
    return shape
  }

  function disposeShape(shape: Shape) {
    for (const { pieces } of shape.parts.values()) {
      pieces.full.dispose()
      pieces.thick?.dispose()
    }
  }

  /** Instanțele raftului, după celula lui: în cadru, întreg sau fără piesele subțiri; rândul ales, nu (e separat). */
  function show(rack: Placed) {
    const { visible, detail } = rack.cell
    for (const { batch, id, full, thick } of rack.instances) {
      const geometry = detail === false ? thick : full
      if (geometry !== null && batch.mesh.getGeometryIdAt(id) !== geometry) batch.mesh.setGeometryIdAt(id, geometry)
      batch.mesh.setVisibleAt(id, geometry !== null && rack !== chosen && (batch.casts || visible === true))
    }
  }

  function clear() {
    for (const batch of batches) {
      batch.mesh.removeFromParent()
      batch.mesh.dispose()
    }
    front.clear()
    batches = []
    placed = new Map()
    cells = []
    chosen = null
  }

  /** Rafturile configurației: loturile se fac din nou, cu formele știute refolosite. */
  function set(racks: LayoutRack[]) {
    clear()
    const forms = racks.map((rack) => ({ rack, shape: shapeOf(rack) }))
    const used = new Set(forms.map(({ shape }) => shape))
    for (const [key, shape] of shapes) {
      if (used.has(shape)) continue
      disposeShape(shape)
      shapes.delete(key)
    }

    // un lot pe Look, cât pentru formele și rafturile lui
    const needs = new Map<string, { look: Look; shapes: Set<Shape>; instances: number }>()
    for (const { shape } of forms) {
      for (const [key, { look }] of shape.parts) {
        let need = needs.get(key)
        if (!need) needs.set(key, (need = { look, shapes: new Set(), instances: 0 }))
        need.shapes.add(shape)
        need.instances++
      }
    }
    const byKey = new Map<string, Batch>()
    for (const [key, { look, shapes: forShapes, instances }] of needs) {
      let vertices = 0
      let indices = 0
      for (const shape of forShapes) {
        const { full, thick } = shape.parts.get(key)!.pieces
        for (const geometry of thick && thick !== full ? [full, thick] : [full]) {
          vertices += geometry.attributes.position!.count
          indices += geometry.index!.count
        }
      }
      const mesh = new THREE.BatchedMesh(instances, vertices, indices, look.material)
      Object.assign(mesh, { castShadow: look.castShadow, receiveShadow: look.receiveShadow, renderOrder: look.renderOrder })
      mesh.frustumCulled = false // cuprinde tot depozitul: se decupează pe raft, nu întreg
      mesh.perObjectFrustumCulled = look.castShadow // ce face umbră, pentru fiecare cameră (sus)
      mesh.sortObjects = false
      const batch: Batch = { mesh, casts: look.castShadow, ids: new Map() }
      for (const shape of forShapes) {
        const { full, thick } = shape.parts.get(key)!.pieces
        const whole = mesh.addGeometry(full)
        batch.ids.set(shape, { full: whole, thick: thick === null ? null : thick === full ? whole : mesh.addGeometry(thick) })
      }
      byKey.set(key, batch)
      batches.push(batch)
      lots.add(mesh)
    }

    // rafturile: câte o instanță în fiecare lot al formei lor, celula și plăcuța
    const grid = new Map<string, Cell>()
    for (const { rack, shape } of forms) {
      const matrix = placement(rack)
      const instances = [...shape.parts.keys()].map((key) => {
        const batch = byKey.get(key)!
        const ids = batch.ids.get(shape)!
        const id = batch.mesh.addInstance(ids.full)
        batch.mesh.setMatrixAt(id, matrix)
        return { batch, id, ...ids }
      })
      const at = `${Math.floor(matrix.elements[12]! / CELL)}:${Math.floor(matrix.elements[14]! / CELL)}`
      let cell = grid.get(at)
      if (!cell) grid.set(at, (cell = { racks: [], box: new THREE.Box3(), visible: null, detail: null }))
      cell.box.union(shape.box.clone().applyMatrix4(matrix))
      const entry: Placed = { rack, shape, matrix, instances, cell }
      cell.racks.push(entry)
      placed.set(rack.id, entry)
    }
    cells = [...grid.values()]
    signs.set(forms.map(({ rack }) => ({ rack, placement: placed.get(rack.id)!.matrix, place: rackModel(rack).sign(rack) })))
  }

  return {
    group,
    /** Plăcuțele rândurilor (signs.ts); se pot ascunde (stratul etichetelor). */
    signs: signs.group,
    set,
    /**
     * Ce se vede din camera dată, înaintea desenului: celulele din cadru și, în fiecare, piesele subțiri doar cât ar
     * avea măcar un pixel. height: înălțimea desenului, în pixeli (ai plăcii video). Întoarce true dacă s-a schimbat ceva.
     */
    update(camera: THREE.PerspectiveCamera, height: number) {
      camera.updateMatrixWorld()
      _frustum.setFromProjectionMatrix(_projection.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse))
      camera.getWorldPosition(_eye)
      const fov = THREE.MathUtils.degToRad(camera.getEffectiveFOV())
      const reach = (THIN * height) / (2 * Math.tan(fov / 2)) // până unde o piesă de THIN m are măcar un pixel
      let changed = false
      for (const cell of cells) {
        const visible = _frustum.intersectsBox(cell.box)
        const detail = cell.box.distanceToPoint(_eye) <= reach
        if (visible === cell.visible && detail === cell.detail) continue
        cell.visible = visible
        cell.detail = detail
        changed = true
        for (const rack of cell.racks) show(rack)
      }
      signs.update(camera, height)
      return changed
    },
    /** Rândul ales (id), desenat separat și întreg; null: niciunul. */
    setFront(id: string | null) {
      const next = (id && placed.get(id)) || null
      if (next === chosen) return
      const before = chosen
      chosen = next
      signs.setFront(chosen?.rack.id ?? null)
      front.clear()
      if (before) show(before)
      if (!chosen) return
      show(chosen)
      for (const { look, pieces } of chosen.shape.parts.values()) {
        const mesh = new THREE.Mesh(pieces.full, look.material)
        Object.assign(mesh, { castShadow: look.castShadow, receiveShadow: look.receiveShadow, renderOrder: look.renderOrder, matrixAutoUpdate: false })
        mesh.matrix.copy(chosen.matrix)
        front.add(mesh)
      }
    },
    /** Ce rămâne în spatele rândului ales, de estompat: loturile și plăcuțele celorlalte rânduri. */
    behind: (): THREE.Object3D[] => [...batches.map((batch) => batch.mesh), ...signs.behind()],
    /** În plimbare: plăcuțele mai sus de y (m) coboară la el, ca să se vadă din culoar; null: la locul lor. */
    lowerSigns: signs.lower,
    /** Rândul plăcuței lovite de o rază (printre signTargets), sau null. */
    signAt: signs.at,
    /** Ce poate lovi un clic care alege rândul: plăcuțele. */
    signTargets: signs.targets,
    /** Rândurile ale căror coduri se văd acum pe plăcuțe. */
    labelled: signs.labelled,
    /** E raftul (id) pe hală? */
    has: (id: string) => placed.has(id),
    dispose() {
      clear()
      signs.dispose()
      for (const shape of shapes.values()) disposeShape(shape)
      shapes.clear()
      group.removeFromParent()
      kit.dispose()
    },
  }
}

export type RackLayer = ReturnType<typeof createRackLayer>
