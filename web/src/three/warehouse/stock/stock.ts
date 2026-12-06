import * as THREE from 'three'
import { SHADOW_ONLY, release } from '../core/kit.ts'
import { COLORS } from '../core/palette.ts'
import { surfaceMaterial, type SurfaceName, type Surfaces } from '../core/surfaces.ts'
import { PALLET, loadPieces, type Piece, type Slot } from '../../../warehouse/layout.ts'

// Stocul de pe rafturi: pe fiecare locație ocupată, ce încape în ea după felul raftului (loadPieces:
// paleți pe raftul de paletizare și la sol, colete pe poliță, un pachet lung pe consolă), ca cutii
// kraft cu bandă adezivă și etichete albe cu dunga în culoarea clasei de marfă; sub cutiile de pe
// paleți, paletul EUR (scândurile de sus, traversele, calupurile și tălpile); pe locațiile
// blocate, un volum roșu transparent, cu contur roșu. Totul e desenat cu instanțe (InstancedMesh):
// câte o piesă desenată pe fel de piesă (cutia, banda, eticheta, dunga, scândura, calupul, paletul ca
// bloc) pentru tot depozitul, deci câteva apeluri de desenare oricâte locații ar fi. Conturul cutiilor
// îl desenează placa video (render/edges.ts). Cu un filtru (căutarea, rândul ales), ce nu se potrivește
// devine aproape transparent: marfa doar se împarte între piesele pline și cele estompate. Cu stratul
// „Texturi” (surfaces.ts): carton ondulat, bandă lucioasă, etichete de expediere tipărite, scânduri de
// molid și calupuri din așchii presate, fiecare piesă cu altă porțiune a texturii. Paleții și cartonul
// le folosește și marfa simulărilor de încărcare (three/cargo/goods.ts).
//
// Marfa e împărțită pe celule de CELL m, ca rafturile (racks/racks.ts). O dată pe cadru, chiar înaintea
// desenului (update), se hotărăște pe fiecare celulă dacă e în cadru și cât detaliu are, după cât s-ar
// vedea pe ecran de la colțul ei cel mai apropiat: cât golul pentru furci al paletului are măcar
// DETAIL_PIXELS pixeli, paletul e în piese și cutiile au bandă (piesele astea se calculează doar
// pentru celulele apropiate); mai departe, paletul e un singur bloc; de unde eticheta (cel mult LABEL m)
// ar avea sub un pixel, rămân cutia și paletul ca bloc. Instanțele celulelor alese se copiază apoi în
// piesele desenate, pe bucăți întregi.
//
// Umbra mărfii e a cutiei și a paletului ca un bloc, nu a scândurilor și calupurilor: din 2 piese
// pe palet în loc de 21. Cu cutia deasupra, prin palet nu trece lumină (golurile pentru furci sunt
// tuneluri joase, lungi cât paletul); doar la gura lor ar intra câțiva centimetri, iar acolo
// umbra blocului e plină. Umbra o fac piese care doar fac umbră (SHADOW_ONLY), cu aceleași matrici ca
// cutia și blocul paletului, nedecupate după camera scenei: umbra unei cutii din afara cadrului poate
// cădea în el. Marfa estompată nu face umbră.

const unit = new THREE.BoxGeometry(1, 1, 1)
const unitEdges = new THREE.EdgesGeometry(unit, 15)
const _matrix = new THREE.Matrix4()
const _place = new THREE.Matrix4()
const _piece = new THREE.Matrix4()
const _scale = new THREE.Matrix4()
const _color = new THREE.Color()
const _up = new THREE.Vector3(0, 1, 0)
const _v = new THREE.Vector3()
const _eye = new THREE.Vector3()
const _frustum = new THREE.Frustum()
const _projection = new THREE.Matrix4()
const _box = new THREE.Box3()
const _at = new THREE.Vector3()

/** Grosimea scândurilor paletului EUR (m). */
const BOARD = 0.022

/** Golul pentru furci, cât calupul de înalt (m): cel mai mic lucru pe care îl arată doar paletul în piese. */
const FORK_GAP = PALLET.h - 3 * BOARD

/** Sub atâția pixeli pe ecran, golul nu se mai deosebește de scânduri: paletul se desenează ca un bloc. */
const DETAIL_PIXELS = 2

/** Eticheta cea mai mare (m): de unde ar avea sub un pixel pe ecran, etichetele și dungile lor nu se mai desenează. */
const LABEL = 0.22

/** Latura celulelor (m), ca la rafturi. */
const CELL = 32

/** Matricea locației: mijlocul de pe grindă și rotația raftului. */
function placeOf(slot: Pick<Slot, 'angle' | 'x' | 'y' | 'z'>, target: THREE.Matrix4) {
  return target.makeRotationAxis(_up, slot.angle).setPosition(slot.x, slot.y, slot.z)
}

/** Matricea unei piese: așezarea, mutarea în sistemul locației și mărimea. */
function compose(place: THREE.Matrix4, x: number, y: number, z: number, w: number, h: number, d: number) {
  _piece.makeTranslation(x, y, z)
  _scale.makeScale(w, h, d)
  return _matrix.multiplyMatrices(place, _piece).multiply(_scale)
}

/** Conturul roșu al volumelor blocate, într-o singură linie (sunt puține: pozițiile se calculează aici). */
function edgesFor(matrices: THREE.Matrix4[], material: THREE.LineBasicMaterial) {
  const source = unitEdges.attributes.position
  const positions = new Float32Array(matrices.length * source.count * 3)
  let offset = 0
  for (const matrix of matrices) {
    for (let i = 0; i < source.count; i++) {
      _v.fromBufferAttribute(source, i).applyMatrix4(matrix)
      positions[offset++] = _v.x
      positions[offset++] = _v.y
      positions[offset++] = _v.z
    }
  }
  const geometry = new THREE.BufferGeometry()
  geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3))
  geometry.userData.owned = true
  return new THREE.LineSegments(geometry, material)
}

/**
 * Cât din locație se vede plin, după ocupare (1 = plină; null: nu se știe, se vede plină): din
 * mai multe piese (colete, paleți la sol), atâtea câte sunt ocupate; dintr-una, mai joasă.
 */
export function filled(pieces: Piece[], fill: number | null): Piece[] {
  if (fill == null) return pieces
  const ratio = Math.min(1, Math.max(0, fill))
  if (pieces.length > 1) return pieces.slice(0, Math.max(1, Math.ceil(pieces.length * ratio - 1e-9)))
  return pieces.map((piece) => ({ ...piece, h: piece.h * Math.max(0.15, ratio) }))
}

/** O piesă de palet: mijlocul [x, y, z] și laturile [w, h, d] (m). */
export type PalletPart = [x: number, y: number, z: number, w: number, h: number, d: number]

/**
 * Piesele unui palet EUR (în sistemul locației, cu mijlocul paletului în x, z), după mărimea lui: de sus în jos,
 * cinci scânduri pe adâncime, trei traverse de-a latul, nouă calupuri (trei rânduri de câte trei, cu golurile pentru
 * furci între ele) și trei tălpi. Grosimile sunt ale paletului EUR (22 mm scândurile, 78 mm calupurile: 144 mm cu
 * totul). y e mijlocul piesei.
 */
export function palletParts(x: number, z: number, { w, d }: { w: number; d: number }): { boards: PalletPart[]; blocks: PalletPart[] } {
  const deckW = Math.min(0.145, w * 0.18)
  const blockW = Math.min(0.145, w * 0.18)
  const blockD = Math.min(0.1, d * 0.12)
  const across = [-1, 0, 1].map((k) => x + k * (w / 2 - blockW / 2))
  const along = [-1, 0, 1].map((k) => z + k * (d / 2 - blockD / 2))
  const boards: PalletPart[] = [
    // scândurile de sus, pe adâncime, cu marginile pe muchiile paletului
    ...[0, 1, 2, 3, 4].map((k): PalletPart => [x - w / 2 + deckW / 2 + (k * (w - deckW)) / 4, PALLET.h - BOARD / 2, z, deckW, BOARD, d]),
    // traversele, de-a latul, peste calupuri
    ...along.map((bz): PalletPart => [x, BOARD + FORK_GAP + BOARD / 2, bz, w, BOARD, blockD]),
    // tălpile, pe adâncime, sub calupuri
    ...across.map((bx): PalletPart => [bx, BOARD / 2, z, blockW, BOARD, d]),
  ]
  const blocks = across.flatMap((bx) => along.map((bz): PalletPart => [bx, BOARD + FORK_GAP / 2, bz, blockW, FORK_GAP, blockD]))
  return { boards, blocks }
}


/**
 * Materialele unui set de cutii (pline sau estompate), cu suprafețele lor: corpul, banda, eticheta, dunga ei,
 * scândurile și calupurile paletului. Sunt ale celui care le cere: le eliberează el, cu surfaces.detach, la
 * dispose().
 */
export function cartonLook(dim: boolean, surfaces: Surfaces | null) {
  const look = (color: number, roughness: number, surface: SurfaceName | null = null) => {
    const parameters: THREE.MeshStandardMaterialParameters = {
      color,
      roughness,
      metalness: color === COLORS.boxKraft ? 0.04 : 0,
      transparent: dim,
      opacity: dim ? 0.12 : 1,
      depthWrite: !dim,
    }
    if (!surface) return new THREE.MeshStandardMaterial(parameters)
    const material = surfaceMaterial(surface, parameters)
    surfaces?.attach(material, surface)
    return material
  }
  return {
    body: look(COLORS.boxKraft, 0.88, 'cardboard'),
    tape: look(COLORS.boxTape, 0.9, 'tape'),
    label: look(COLORS.label, 0.8, 'label'),
    stripe: look(0xffffff, 0.55),
    board: look(COLORS.palletBoard, 0.92, 'palletWood'),
    block: look(COLORS.palletBlock, 0.95, 'palletBlock'),
  }
}

type CartonLook = ReturnType<typeof cartonLook>

/** O locație ocupată: culoarea clasei de marfă și ocuparea (1 = plină; null: nu se știe, se vede plină). */
export type StockItem = { slot: Slot; color: number; fill: number | null }

/** O cutie din stoc, în locația ei. */
type Placed = { slot: Slot; color: number; piece: Piece }

/** O cutie pe palet. */
type OnPallet = Placed & { piece: Required<Pick<Piece, 'pallet'>> & Piece }

/** Cât detaliu are o celulă: 0 aproape (paletul în piese, banda), 1 (etichetele cu dunga, paletul ca bloc), 2 departe. */
type Tier = 0 | 1 | 2

/** Piesele de pe oricare treaptă (calculate pentru toată marfa) și cele doar de aproape (pentru celulele apropiate). */
const FAR = ['body', 'label', 'stripe', 'whole'] as const
const NEAR = ['tape', 'board', 'block'] as const
type FarPart = (typeof FAR)[number]
type NearPart = (typeof NEAR)[number]
type Part = FarPart | NearPart
const PARTS: readonly Part[] = [...FAR, ...NEAR]

/** Pe ce trepte se desenează fiecare piesă. */
const TIERS: Record<Part, readonly Tier[]> = { body: [0, 1, 2], label: [0, 1], stripe: [0, 1], whole: [1, 2], tape: [0], board: [0], block: [0] }

/** Marfa plină și cea estompată (de un filtru). */
type Look = 'normal' | 'dim'
const LOOKS: readonly Look[] = ['normal', 'dim']

/** Instanțele unei piese într-o celulă: matricile la rând (16 numere fiecare) și, la dungi, culorile (3 numere). */
type Batch = { matrices: Float32Array; colors: Float32Array | null; count: number }

const batch = (count: number, colored = false): Batch => ({
  matrices: new Float32Array(16 * count),
  colors: colored ? new Float32Array(3 * count) : null,
  count: 0,
})

function write(into: Batch, matrix: THREE.Matrix4, color?: THREE.Color) {
  matrix.toArray(into.matrices, into.count * 16)
  if (color && into.colors) color.toArray(into.colors, into.count * 3)
  into.count++
}

/** O celulă: marfa din ea (plină și estompată), cutia ei, piesele ei și ce s-a hotărât ultima dată (null: încă nimic). */
type Cell = {
  items: Record<Look, StockItem[]>
  box: THREE.Box3
  far: Record<Look, Record<FarPart, Batch>>
  near: Record<Look, Record<NearPart, Batch>> | null
  visible: boolean | null
  tier: Tier | null
}

const placedOf = (items: StockItem[]) =>
  items.flatMap(({ slot, color, fill }) => filled(loadPieces(slot), fill).map((piece): Placed => ({ slot, color, piece })))

/** Cutia (în lume) a unei piese de marfă cu paletul ei, de la podea până peste bandă. */
function expandBy(box: THREE.Box3, { slot, piece }: Placed) {
  const w = Math.max(piece.w, piece.pallet?.w ?? 0) / 2
  const d = Math.max(piece.d, piece.pallet?.d ?? 0) / 2
  const [cos, sin] = [Math.abs(Math.cos(slot.angle)), Math.abs(Math.sin(slot.angle))]
  const center = _v.set(piece.x, 0, piece.z).applyAxisAngle(_up, slot.angle).add(_at.set(slot.x, 0, slot.z))
  const bottom = slot.y + (piece.pallet ? 0 : piece.y)
  _box.min.set(center.x - (cos * w + sin * d), bottom, center.z - (sin * w + cos * d))
  _box.max.set(center.x + (cos * w + sin * d), slot.y + piece.y + piece.h + 0.02, center.z + (sin * w + cos * d))
  box.union(_box)
}

/** Piesele de pe oricare treaptă: cutiile, etichetele cu dungile lor și paletul ca bloc. */
function farOf(items: StockItem[], box: THREE.Box3): Record<FarPart, Batch> {
  const placed = placedOf(items)
  const pallets = placed.filter((each) => each.piece.pallet !== undefined).length
  const out = { body: batch(placed.length), label: batch(2 * placed.length), stripe: batch(2 * placed.length, true), whole: batch(pallets) }
  for (const each of placed) {
    const { slot, color, piece } = each
    const { x, y, z, w, h, d } = piece
    expandBy(box, each)
    placeOf(slot, _place)
    write(out.body, compose(_place, x, y + h / 2, z, w, h, d))
    // eticheta (cu dunga deasupra) în colțul de sus, pe fața și pe spatele cutiei; mai mică la colete
    const labelW = Math.min(0.28, w * 0.45)
    const labelH = Math.min(LABEL, h * 0.35)
    const stripeH = (labelH * 3) / 11
    const top = y + h - Math.min(0.18, h * 0.22)
    const lx = x + w / 2 - Math.min(0.14, w * 0.15) - labelW / 2
    _color.setHex(color)
    for (const side of [1, -1]) {
      write(out.label, compose(_place, lx, top - labelH / 2, z + side * (d / 2 + 0.006), labelW, labelH, 0.012))
      write(out.stripe, compose(_place, lx, top - stripeH / 2, z + side * (d / 2 + 0.008), labelW, stripeH, 0.016), _color)
    }
    if (piece.pallet) write(out.whole, compose(_place, x, PALLET.h / 2, z, piece.pallet.w, PALLET.h, piece.pallet.d))
  }
  return out
}

/** Piesele de aproape: banda de pe cutii și paleții în piese (scândurile și calupurile). */
function nearOf(items: StockItem[]): Record<NearPart, Batch> {
  const placed = placedOf(items)
  const shapes = placed
    .filter((each): each is OnPallet => each.piece.pallet !== undefined)
    .map((each) => ({ slot: each.slot, ...palletParts(each.piece.x, each.piece.z, each.piece.pallet) }))
  const out = {
    tape: batch(placed.length),
    board: batch(shapes.reduce((n, shape) => n + shape.boards.length, 0)),
    block: batch(shapes.reduce((n, shape) => n + shape.blocks.length, 0)),
  }
  for (const { slot, piece } of placed) {
    const { x, y, z, w, h, d } = piece
    write(out.tape, compose(placeOf(slot, _place), x, y + h + 0.005, z, w + 0.008, 0.015, Math.min(0.14, d * 0.3)))
  }
  for (const { slot, boards, blocks } of shapes) {
    placeOf(slot, _place)
    for (const [x, y, z, w, h, d] of boards) write(out.board, compose(_place, x, y, z, w, h, d))
    for (const [x, y, z, w, h, d] of blocks) write(out.block, compose(_place, x, y, z, w, h, d))
  }
  return out
}

/** Instanțele piesei din celulă, pe înfățișarea dată (cele de aproape, doar cât celula e aproape). */
function piecesOf(cell: Cell, look: Look, part: Part): Batch | null {
  if ((FAR as readonly string[]).includes(part)) return cell.far[look][part as FarPart]
  return cell.near?.[look][part as NearPart] ?? null
}

/** Fără umbre: nici nu face, nici nu primește (banda, etichetele, volumele blocate). */
const UNSHADED = { castShadow: false, receiveShadow: false }

/** O piesă desenată: cutii de 1 m, scalate și așezate de matricea fiecărei instanțe. */
type Drawn = THREE.InstancedMesh<THREE.BufferGeometry, THREE.Material>

/** surfaces: texturile scenei (stratul „Texturi”); fără ele, cutiile rămân desenul CAD. */
export function createStockLayer(surfaces: Surfaces | null = null) {
  const group = new THREE.Group()
  const looks: Record<Look, CartonLook> = { normal: cartonLook(false, surfaces), dim: cartonLook(true, surfaces) }
  const blockedLook = {
    volume: new THREE.MeshBasicMaterial({ color: COLORS.red, transparent: true, opacity: 0.16, depthWrite: false }),
    edges: new THREE.LineBasicMaterial({ color: COLORS.red }),
  }
  // ce doar face umbră (nu se desenează): cutia, ca ea (umbra de pe fețele dinspre spate), și blocul paletului, a
  // cărui umbră pornește de pe fețele lui dinspre soare, ca la paletul plin, deci și marginea care iese peste grindă
  // o umbrește
  const shade = new THREE.MeshBasicMaterial()
  const silhouette = new THREE.MeshBasicMaterial({ shadowSide: THREE.FrontSide })

  // piesele desenate: câte una pe fel de piesă și înfățișare, pentru tot depozitul (cât încap: se măresc la nevoie)
  const layers: Record<Look, THREE.Group> = { normal: new THREE.Group(), dim: new THREE.Group() }
  const shadows = new THREE.Group()
  let blockedParts = new THREE.Group()
  group.add(layers.normal, layers.dim, shadows, blockedParts)

  /** Cum arată și ce umbre are fiecare piesă desenată. */
  function made(look: Look, part: Part, capacity: number): Drawn {
    const material = part === 'whole' ? looks[look].block : looks[look][part]
    const mesh: Drawn = new THREE.InstancedMesh(unit, material, Math.max(1, capacity))
    mesh.name = part
    const unshaded = part === 'tape' || part === 'label' || part === 'stripe'
    Object.assign(mesh, unshaded ? UNSHADED : { castShadow: false, receiveShadow: true })
    if (part === 'stripe') mesh.instanceColor = new THREE.InstancedBufferAttribute(new Float32Array(3 * Math.max(1, capacity)), 3)
    mesh.frustumCulled = false // cuprinde tot depozitul: se decupează pe celule
    mesh.count = 0
    mesh.visible = false
    layers[look].add(mesh)
    return mesh
  }

  function shadowOf(material: THREE.Material, name: string, capacity = 1): Drawn {
    const mesh: Drawn = new THREE.InstancedMesh(unit, material, Math.max(1, capacity))
    Object.assign(mesh, { name, castShadow: true, receiveShadow: false, frustumCulled: false, count: 0, visible: false })
    mesh.layers.set(SHADOW_ONLY)
    shadows.add(mesh)
    return mesh
  }

  const meshes = {} as Record<Look, Record<Part, Drawn>>
  for (const look of LOOKS) {
    meshes[look] = {} as Record<Part, Drawn>
    for (const part of PARTS) meshes[look][part] = made(look, part, 0)
  }
  const casters = { body: shadowOf(shade, 'carton-shadow'), whole: shadowOf(silhouette, 'pallet-shadow') }

  let items: StockItem[] = []
  let blocked: Slot[] = []
  let filter: Set<string> | null = null
  let cells: Cell[] = []
  let dirty = false

  /** O piesă desenată în care încap `count` instanțe: ea, sau una nouă, mai mare, în locul ei. */
  function room(mesh: Drawn, count: number, remake: (capacity: number) => Drawn) {
    if (count <= mesh.instanceMatrix.count) return mesh
    const bigger = remake(Math.max(count, 2 * mesh.instanceMatrix.count))
    mesh.removeFromParent()
    mesh.dispose()
    return bigger
  }

  /** Copiază în piesa desenată instanțele date, la rând. */
  function copy(mesh: Drawn, batches: Batch[]) {
    let at = 0
    for (const { matrices, colors, count } of batches) {
      mesh.instanceMatrix.array.set(matrices.subarray(0, 16 * count), 16 * at)
      if (colors && mesh.instanceColor) mesh.instanceColor.array.set(colors.subarray(0, 3 * count), 3 * at)
      at += count
    }
    mesh.count = at
    mesh.visible = at > 0
    for (const attribute of [mesh.instanceMatrix, mesh.instanceColor]) {
      if (!attribute) continue
      attribute.clearUpdateRanges()
      attribute.addUpdateRange(0, at * attribute.itemSize)
      attribute.needsUpdate = true
    }
  }

  /** Piesele desenate, din celulele în cadru, fiecare pe treptele ei. */
  function fill() {
    for (const look of LOOKS) {
      for (const part of PARTS) {
        const batches = cells.flatMap((cell) => {
          if (cell.visible !== true || cell.tier === null || !TIERS[part].includes(cell.tier)) return []
          return piecesOf(cell, look, part) ?? []
        })
        const count = batches.reduce((n, each) => n + each.count, 0)
        meshes[look][part] = room(meshes[look][part], count, (capacity) => made(look, part, capacity))
        copy(meshes[look][part], batches)
      }
    }
  }

  /** Umbra mărfii pline, din toate celulele: se schimbă doar cu marfa sau cu filtrul. */
  function fillShadows() {
    for (const part of ['body', 'whole'] as const) {
      const batches = cells.map((cell) => cell.far.normal[part])
      const count = batches.reduce((n, each) => n + each.count, 0)
      casters[part] = room(casters[part], count, (capacity) => shadowOf(casters[part].material, casters[part].name, capacity))
      copy(casters[part], batches)
    }
  }

  function blockedVolumes(slots: Slot[]) {
    release(blockedParts)
    blockedParts = new THREE.Group()
    group.add(blockedParts)
    if (slots.length === 0) return
    const volumes = new THREE.InstancedMesh(unit, blockedLook.volume, slots.length)
    Object.assign(volumes, UNSHADED)
    const outlines: THREE.Matrix4[] = []
    slots.forEach((slot, i) => {
      placeOf(slot, _place)
      const h = Math.max(0.2, slot.clearance - 0.12)
      volumes.setMatrixAt(i, compose(_place, 0, h / 2 + 0.02, 0, slot.width - 0.16, h, slot.depth + 0.04))
      outlines.push(_matrix.clone())
    })
    volumes.instanceMatrix.needsUpdate = true
    volumes.computeBoundingSphere()
    blockedParts.add(volumes, edgesFor(outlines, blockedLook.edges))
  }

  /** Celulele, din marfă și filtru: marfa grupată după loc, plină sau estompată, cu piesele de pe oricare treaptă. */
  function build() {
    const grid = new Map<string, Record<Look, StockItem[]>>()
    for (const item of items) {
      const key = `${Math.floor(item.slot.x / CELL)}:${Math.floor(item.slot.z / CELL)}`
      let looks = grid.get(key)
      if (!looks) grid.set(key, (looks = { normal: [], dim: [] }))
      looks[!filter || filter.has(item.slot.code) ? 'normal' : 'dim'].push(item)
    }
    cells = [...grid.values()].map((looks): Cell => {
      const box = new THREE.Box3()
      return { items: looks, box, far: { normal: farOf(looks.normal, box), dim: farOf(looks.dim, box) }, near: null, visible: null, tier: null }
    })
    fillShadows()
    blockedVolumes(filter ? blocked.filter((slot) => filter!.has(slot.code)) : blocked)
    dirty = true
  }

  return {
    group,
    cartonMaterial: looks.normal.body,
    /**
     * Locațiile cu marfă (occupied) și cele blocate; codes: cele care rămân pline (căutarea, rândul ales), celelalte se
     * estompează (null: toate pline).
     */
    set(occupied: StockItem[], blockedSlots: Slot[], codes: Set<string> | null = null) {
      items = occupied
      blocked = blockedSlots
      filter = codes
      build()
    },
    /** Doar alt filtru, pe aceeași marfă: codurile care rămân pline (null: toate). */
    setFilter(codes: Set<string> | null) {
      filter = codes
      build()
    },
    /**
     * Ce se vede din camera dată, înaintea desenului: celulele în cadru și detaliul fiecăreia, de la colțul ei cel mai
     * apropiat. height: înălțimea desenului, în pixeli (ai plăcii video, nu CSS). Întoarce true dacă s-a schimbat ceva.
     */
    update(camera: THREE.PerspectiveCamera, height: number) {
      camera.updateMatrixWorld()
      _frustum.setFromProjectionMatrix(_projection.multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse))
      camera.getWorldPosition(_eye)
      const pixel = (2 * Math.tan(THREE.MathUtils.degToRad(camera.getEffectiveFOV()) / 2)) / height // m pe pixel, la 1 m
      const near = FORK_GAP / (pixel * DETAIL_PIXELS) // până unde golul pentru furci are DETAIL_PIXELS pixeli
      const labels = LABEL / pixel // până unde eticheta are un pixel
      let changed = dirty
      for (const cell of cells) {
        const visible = _frustum.intersectsBox(cell.box)
        const distance = cell.box.distanceToPoint(_eye)
        const tier: Tier = distance <= near ? 0 : distance <= labels ? 1 : 2
        if (visible === cell.visible && tier === cell.tier) continue
        cell.visible = visible
        cell.tier = tier
        // banda și paletul în piese: doar cât celula e aproape
        if (tier === 0) cell.near ??= { normal: nearOf(cell.items.normal), dim: nearOf(cell.items.dim) }
        else cell.near = null
        changed = true
      }
      if (changed) fill()
      dirty = false
      return changed
    },
    dispose() {
      release(group)
      for (const look of [looks.normal, looks.dim, blockedLook]) {
        for (const material of Object.values(look)) {
          surfaces?.detach(material)
          material.dispose()
        }
      }
      shade.dispose()
      silhouette.dispose()
    },
  }
}
