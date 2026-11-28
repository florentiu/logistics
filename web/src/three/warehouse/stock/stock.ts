import * as THREE from 'three'
import { SHADOW_ONLY, release } from '../core/kit.ts'
import { COLORS } from '../core/palette.ts'
import { surfaceMaterial, type SurfaceName, type Surfaces } from '../core/surfaces.ts'
import { PALLET, loadPieces, type Piece, type Slot } from '../../../warehouse/layout.ts'

// Stocul de pe rafturi: pe fiecare locație ocupată, ce încape în ea după felul raftului (loadPieces:
// paleți pe raftul de paletizare și la sol, colete pe poliță, un pachet lung pe consolă), ca cutii
// kraft cu bandă adezivă și etichete albe cu dunga în culoarea clasei de marfă; sub cutiile de pe
// paleți, paletul EUR (scândurile de sus, traversele, calupurile și tălpile); pe locațiile
// blocate, un volum roșu transparent, cu contur roșu. Totul e desenat cu instanțe (InstancedMesh),
// câte un set pe rând de raft: câteva apeluri de desenare pe rând, oricâte locații ar avea, iar
// rândurile din afara cadrului nu se desenează (three.js le decupează, fiecare după cutia lui).
// Conturul cutiilor îl desenează placa video (render/edges.ts). Cu un filtru (căutarea), ce nu se
// potrivește devine aproape transparent. Cu stratul „Texturi” (surfaces.ts): carton ondulat, bandă
// lucioasă, etichete de expediere tipărite, scânduri de molid și calupuri din așchii presate,
// fiecare piesă cu altă porțiune a texturii. Paleții și cartonul le folosește și marfa simulărilor
// de încărcare (three/cargo/goods.ts).
//
// Detaliul, pe fiecare rând, după cât s-ar vedea pe ecran (update, la fiecare cadru): cât golul
// pentru furci al paletului are măcar DETAIL_PIXELS pixeli, de la capătul cel mai apropiat al
// rândului, paletul e în piese și cutiile au bandă; mai departe, paletul e un singur bloc, fără bandă.
// Cutiile și etichetele cu dunga clasei rămân de oriunde.
//
// Umbra mărfii e a cutiei și a paletului ca un bloc, nu a scândurilor și calupurilor: din 2 piese
// pe palet în loc de 21. Cu cutia deasupra, prin palet nu trece lumină (golurile pentru furci sunt
// tuneluri joase, lungi cât paletul); doar la gura lor ar intra câțiva centimetri, iar acolo
// umbra blocului e plină. Blocul paletului doar face umbră (SHADOW_ONLY): nu se desenează.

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

/** Grosimea scândurilor paletului EUR (m). */
const BOARD = 0.022

/** Golul pentru furci, cât calupul de înalt (m): cel mai mic lucru pe care îl arată doar paletul în piese. */
const FORK_GAP = PALLET.h - 3 * BOARD

/** Sub atâția pixeli pe ecran, golul nu se mai deosebește de scânduri: paletul se desenează ca un bloc. */
const DETAIL_PIXELS = 2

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

/** Fără umbre: nici nu face, nici nu primește (banda, etichetele, volumele blocate). */
const UNSHADED = { castShadow: false, receiveShadow: false }

function instanced(material: THREE.Material, count: number, { castShadow = true, receiveShadow = true }: { castShadow?: boolean; receiveShadow?: boolean } = {}) {
  const mesh = new THREE.InstancedMesh(unit, material, count)
  mesh.castShadow = castShadow && !material.transparent
  mesh.receiveShadow = receiveShadow
  return mesh
}

/**
 * Marfa unui rând de raft: în group ce se vede de oriunde (cutiile, etichetele cu dunga), în near ce
 * se vede doar de aproape (banda, paletul în piese), în far ce îl înlocuiește de departe (paletul ca
 * un bloc). box cuprinde toată marfa rândului: de la el se măsoară cât de departe e camera.
 */
function rackStock() {
  const group = new THREE.Group()
  const near = new THREE.Group()
  const far = new THREE.Group()
  far.visible = false
  group.add(near, far)
  return { group, near, far, box: new THREE.Box3() }
}

type Chunk = ReturnType<typeof rackStock>

/** Instanțele sunt așezate: limitele lor (după care three.js decupează), în cutia rândului și în grup. */
function finish(mesh: THREE.InstancedMesh, chunk: Chunk, parent: THREE.Group) {
  mesh.instanceMatrix.needsUpdate = true
  mesh.computeBoundingSphere()
  mesh.computeBoundingBox()
  chunk.box.union(mesh.boundingBox!) // tocmai calculată
  parent.add(mesh)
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

/** surfaces: texturile scenei (stratul „Texturi”); fără ele, cutiile rămân desenul CAD. */
export function createStockLayer(surfaces: Surfaces | null = null) {
  const group = new THREE.Group()
  const looks = { normal: cartonLook(false, surfaces), dim: cartonLook(true, surfaces) }
  const blockedLook = {
    volume: new THREE.MeshBasicMaterial({ color: COLORS.red, transparent: true, opacity: 0.16, depthWrite: false }),
    edges: new THREE.LineBasicMaterial({ color: COLORS.red }),
  }
  // blocul care doar face umbră (nu se desenează): umbra pornește de pe fețele lui dinspre soare, ca
  // la paletul plin, deci și marginea care iese peste grindă o umbrește
  const silhouette = new THREE.MeshBasicMaterial({ shadowSide: THREE.FrontSide })
  let parts = new THREE.Group()
  group.add(parts)
  let chunks: Chunk[] = [] // marfa pe rânduri (rackStock), cu detaliul ales în update

  /** Cutiile unui set (normal sau estompat) de pe un rând: corpul, banda, etichetele și dungile colorate. */
  function cartons(items: StockItem[], look: CartonLook, chunk: Chunk) {
    const pieces = items.flatMap(({ slot, color, fill }) => filled(loadPieces(slot), fill).map((piece): Placed => ({ slot, color, piece })))
    if (pieces.length === 0) return
    const body = instanced(look.body, pieces.length)
    const tape = instanced(look.tape, pieces.length, UNSHADED)
    const labels = instanced(look.label, pieces.length * 2, UNSHADED)
    const stripes = instanced(look.stripe, pieces.length * 2, UNSHADED)

    pieces.forEach(({ slot, color, piece }, i) => {
      const { x, y, z, w, h, d } = piece
      placeOf(slot, _place)
      body.setMatrixAt(i, compose(_place, x, y + h / 2, z, w, h, d))
      tape.setMatrixAt(i, compose(_place, x, y + h + 0.005, z, w + 0.008, 0.015, Math.min(0.14, d * 0.3)))
      // eticheta (cu dunga deasupra) în colțul de sus, pe fața și pe spatele cutiei; mai mică la colete
      const labelW = Math.min(0.28, w * 0.45)
      const labelH = Math.min(0.22, h * 0.35)
      const stripeH = (labelH * 3) / 11
      const top = y + h - Math.min(0.18, h * 0.22)
      const lx = x + w / 2 - Math.min(0.14, w * 0.15) - labelW / 2
      _color.setHex(color)
      ;[1, -1].forEach((side, j) => {
        labels.setMatrixAt(i * 2 + j, compose(_place, lx, top - labelH / 2, z + side * (d / 2 + 0.006), labelW, labelH, 0.012))
        stripes.setMatrixAt(i * 2 + j, compose(_place, lx, top - stripeH / 2, z + side * (d / 2 + 0.008), labelW, stripeH, 0.016))
        stripes.setColorAt(i * 2 + j, _color)
      })
    })

    for (const mesh of [body, labels, stripes]) finish(mesh, chunk, chunk.group)
    finish(tape, chunk, chunk.near)
    if (stripes.instanceColor) stripes.instanceColor.needsUpdate = true
    pallets(
      pieces.filter((placed): placed is OnPallet => placed.piece.pallet !== undefined),
      look,
      chunk,
    )
  }

  /**
   * Paleții de sub cutii: de aproape scândurile și calupurile, câte o instanță pe piesă; de departe,
   * câte un bloc pe palet, în culoarea calupurilor (ele și golurile dintre ele sunt cea mai mare
   * parte a feței paletului: scândurile sunt doar sus și jos). Umbra o face, de oriunde, un bloc
   * cât paletul, care nu se desenează (marfa estompată nu face umbră).
   */
  function pallets(pieces: OnPallet[], look: CartonLook, chunk: Chunk) {
    if (pieces.length === 0) return
    const shapes = pieces.map(({ slot, piece }) => ({ slot, piece, ...palletParts(piece.x, piece.z, piece.pallet) }))
    const boards = instanced(
      look.board,
      shapes.reduce((n, s) => n + s.boards.length, 0),
      { castShadow: false },
    )
    const blocks = instanced(
      look.block,
      shapes.reduce((n, s) => n + s.blocks.length, 0),
      { castShadow: false },
    )
    const whole = instanced(look.block, shapes.length, { castShadow: false })
    const shadow = look.block.transparent ? null : instanced(silhouette, shapes.length, { receiveShadow: false })
    shadow?.layers.set(SHADOW_ONLY)
    let b = 0
    let k = 0
    shapes.forEach(({ slot, piece, boards: planks, blocks: feet }, i) => {
      placeOf(slot, _place)
      for (const [x, y, z, w, h, d] of planks) boards.setMatrixAt(b++, compose(_place, x, y, z, w, h, d))
      for (const [x, y, z, w, h, d] of feet) blocks.setMatrixAt(k++, compose(_place, x, y, z, w, h, d))
      const block = compose(_place, piece.x, PALLET.h / 2, piece.z, piece.pallet.w, PALLET.h, piece.pallet.d)
      whole.setMatrixAt(i, block)
      shadow?.setMatrixAt(i, block)
    })
    finish(boards, chunk, chunk.near)
    finish(blocks, chunk, chunk.near)
    finish(whole, chunk, chunk.far)
    if (shadow) finish(shadow, chunk, chunk.group)
  }

  function blockedVolumes(slots: Slot[]) {
    if (slots.length === 0) return
    const volumes = instanced(blockedLook.volume, slots.length, UNSHADED)
    const outlines: THREE.Matrix4[] = []
    slots.forEach((slot, i) => {
      placeOf(slot, _place)
      const h = Math.max(0.2, slot.clearance - 0.12)
      volumes.setMatrixAt(i, compose(_place, 0, h / 2 + 0.02, 0, slot.width - 0.16, h, slot.depth + 0.04))
      outlines.push(_matrix.clone())
    })
    volumes.instanceMatrix.needsUpdate = true
    volumes.computeBoundingSphere()
    parts.add(volumes, edgesFor(outlines, blockedLook.edges))
  }

  return {
    group,
    cartonMaterial: looks.normal.body,
    /**
     * Locațiile cu marfă (occupied) și cele blocate; filter: codurile care rămân pline, celelalte se estompează (null:
     * toate pline).
     */
    set(occupied: StockItem[], blocked: Slot[], filter: Set<string> | null = null) {
      release(parts)
      parts = new THREE.Group()
      group.add(parts)
      const rows = new Map<string, { shown: StockItem[]; faded: StockItem[] }>() // id-ul raftului → marfa lui, plină și estompată
      for (const item of occupied) {
        let row = rows.get(item.slot.rack)
        if (!row) rows.set(item.slot.rack, (row = { shown: [], faded: [] }))
        ;(!filter || filter.has(item.slot.code) ? row.shown : row.faded).push(item)
      }
      chunks = [...rows.values()].map(({ shown, faded }) => {
        const chunk = rackStock()
        cartons(shown, looks.normal, chunk)
        cartons(faded, looks.dim, chunk)
        parts.add(chunk.group)
        return chunk
      })
      blockedVolumes(filter ? blocked.filter((slot) => filter.has(slot.code)) : blocked)
    },
    /**
     * Detaliul fiecărui rând, din camera care desenează: paletul în piese cât golul lui pentru furci
     * are pe ecran măcar DETAIL_PIXELS pixeli, de la capătul rândului cel mai apropiat de cameră. height: înălțimea
     * desenului, în pixeli (ai plăcii video, nu CSS).
     */
    update(camera: THREE.PerspectiveCamera, height: number) {
      const fov = THREE.MathUtils.degToRad(camera.getEffectiveFOV())
      const reach = (FORK_GAP * height) / (2 * Math.tan(fov / 2) * DETAIL_PIXELS)
      camera.getWorldPosition(_eye)
      for (const chunk of chunks) {
        const near = chunk.box.distanceToPoint(_eye) <= reach
        chunk.near.visible = near
        chunk.far.visible = !near
      }
    },
    dispose() {
      release(group)
      for (const look of [looks.normal, looks.dim, blockedLook]) {
        for (const material of Object.values(look)) {
          surfaces?.detach(material)
          material.dispose()
        }
      }
      silhouette.dispose()
    },
  }
}
