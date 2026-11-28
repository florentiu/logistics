import * as THREE from 'three'
import { mergeGeometries } from 'three/addons/utils/BufferGeometryUtils.js'
import { surfaceMaterial, type SurfaceName, type Surfaces } from './surfaces.ts'

// Trusa unei scene de depozit: geometriile și materialele, refolosite între piese (o singură cutie 0,09 × 5 × 0,09
// pentru toți stâlpii, un singur material albastru). Conturul CAD al pieselor îl desenează placa video
// (render/edges.ts); materialul spune doar cât de tare e (userData.edges). Un material poate fi dintr-o suprafață
// reală (surfaces.ts: vopsea, beton, cauciuc…): cu stratul „Texturi” pornit, primește texturile ei. Fiecare scenă
// are trusa ei; dispose() eliberează tot ce a făcut trusa.

/** Conturul șters: structura halei, șipcile benzii, ce trebuie să rămână în fundal. */
export const SOFT_EDGES = 0.3

/**
 * Stratul (layers) pieselor care doar fac umbră: le vede camera umbrei soarelui, nu și camera scenei, deci nu se
 * desenează, nu au contur și nu primesc clicuri.
 */
export const SHADOW_ONLY = 1

/**
 * Ce e pe jos, de jos în sus (renderOrder): terenul, umbrele de pe el, placa halei, umplutura zonelor, urmele de
 * roți, marcajele (marginile zonelor, locurile de la sol, liniile rampelor) și plăcuțele cu nume. Sunt în același
 * plan, iar câțiva milimetri de înălțime nu le-ar despărți: de la câteva zeci de metri, placa video nu-i mai
 * deosebește și două marcaje suprapuse „se bat” pixel cu pixel. Așa că se desenează în ordinea asta, primele, fără
 * să se compare între ele după adâncime (floorLayer); tot ce stă deasupra podelei vine după ele și le acoperă unde e
 * în față.
 */
export const FLOOR = { ground: -70, shadow: -60, slab: -50, fill: -40, wear: -30, mark: -20, plate: -10 }

/**
 * Un material care se amestecă cu ce e sub el (după alfa) rămânând printre piesele opace (transparent: false), pe
 * care three.js le desenează în ordinea renderOrder și apoi a materialului, aceeași din orice unghi; cele
 * transparente le-ar sorta după distanță. Amestecul îl cere anume (three.js îl oprește pe cel obișnuit la
 * materialele netransparente), cu alfa imaginii păstrat ca la amestecul obișnuit: altfel desenul ar deveni
 * transparent acolo și s-ar vedea pagina prin el.
 */
export function blendOver<M extends THREE.Material>(material: M) {
  material.transparent = false
  material.blending = THREE.CustomBlending
  material.blendSrc = THREE.SrcAlphaFactor // culoarea: sursa × alfa + destinația × (1 − alfa)
  material.blendDst = THREE.OneMinusSrcAlphaFactor
  material.blendSrcAlpha = THREE.OneFactor // alfa: rămâne 1 peste ce e opac
  material.blendDstAlpha = THREE.OneMinusSrcAlphaFactor
  return material
}

/**
 * Materialul unui strat de pe jos (FLOOR): fără test de adâncime și fără să scrie adâncime, amestecat cu ce e sub
 * el (blendOver: umplutura zonelor cu texturile, urmele de roți).
 */
export function floorLayer<M extends THREE.Material>(material: M) {
  material.depthTest = false
  material.depthWrite = false
  return blendOver(material)
}

const round = (n: number) => Math.round(n * 1e4) / 1e4

/**
 * Materialul unei piese: rugozitatea, metalul, transparența, lumina proprie, fața desenată; edges: cât de tare e
 * conturul (0…1); live: e al piesei (o culoare care se schimbă, un LED); surface: din ce e făcută piesa, pentru
 * stratul „Texturi”; onFloor: e un strat de pe jos (floorLayer; renderOrder-ul îl dă piesa, din FLOOR).
 */
export type MaterialOptions = {
  roughness?: number
  metalness?: number
  transparent?: boolean
  opacity?: number
  emissive?: boolean
  emissiveIntensity?: number
  side?: THREE.Side
  depthWrite?: boolean
  edges?: number
  live?: boolean
  surface?: SurfaceName | null
  onFloor?: boolean
}

/** O piesă: tăria conturului, suprafața (cu o culoare) și umbrele. */
export type MeshOptions = { edges?: number; surface?: SurfaceName; castShadow?: boolean; receiveShadow?: boolean }

/** `surfaces`: texturile scenei; fără ele (editorul, testele), piesele rămân desenul CAD. */
export function createKit(surfaces: Surfaces | null = null) {
  const geometries = new Map<string, THREE.BufferGeometry>()
  const materials = new Map<string, THREE.Material>()
  const unique = new Set<THREE.Material>() // materialele care își schimbă culoarea (LED-uri), una pe piesă

  /** Materialul nou, din suprafața lui (dacă are), cu texturile ei la cerere. */
  function made(parameters: THREE.MeshStandardMaterialParameters, surface: SurfaceName | null) {
    if (!surface) return new THREE.MeshStandardMaterial(parameters)
    const material = surfaceMaterial(surface, parameters)
    surfaces?.attach(material, surface)
    return material
  }

  function cached<T>(map: Map<string, T>, key: string, create: () => T): T {
    let value = map.get(key)
    if (value === undefined) {
      value = create()
      map.set(key, value)
    }
    return value
  }

  const box = (w: number, h: number, d: number) => cached(geometries, `box:${round(w)}:${round(h)}:${round(d)}`, () => new THREE.BoxGeometry(w, h, d))

  // Cilindru culcat pe z (roți, role) cu axis = "z"
  const cylinder = (top: number, bottom: number, h: number, segments = 12, axis: 'y' | 'z' = 'y') =>
    cached(geometries, `cyl:${round(top)}:${round(bottom)}:${round(h)}:${segments}:${axis}`, () => {
      const geometry = new THREE.CylinderGeometry(top, bottom, h, segments)
      if (axis === 'z') geometry.rotateX(Math.PI / 2)
      return geometry
    })

  // Plan culcat pe podea (fața în sus)
  const floorPlane = (w: number, d: number) => cached(geometries, `floor:${round(w)}:${round(d)}`, () => new THREE.PlaneGeometry(w, d).rotateX(-Math.PI / 2))

  /**
   * Material CAD (MeshStandardMaterial), comun tuturor pieselor cu aceeași culoare și aceleași opțiuni. Cu live:
   * true e al piesei. Vezi MaterialOptions.
   */
  function material(
    color: number,
    {
      roughness = 0.85,
      metalness = 0.06,
      transparent = false,
      opacity = 1,
      emissive = false,
      emissiveIntensity = 0.75,
      side = THREE.FrontSide,
      depthWrite = !transparent,
      edges = 1,
      live = false,
      surface = null,
      onFloor = false,
    }: MaterialOptions = {},
  ): THREE.MeshStandardMaterial {
    const create = () => {
      const fresh = made(
        {
          color,
          roughness,
          metalness,
          transparent,
          opacity,
          side,
          depthWrite,
          emissive: emissive ? color : 0x000000,
          emissiveIntensity: emissive ? emissiveIntensity : 1,
        },
        surface,
      )
      if (edges !== 1) fresh.userData.edges = edges
      return onFloor ? floorLayer(fresh) : fresh
    }
    if (live) {
      const own = create()
      unique.add(own)
      return own
    }
    const key = [color, roughness, metalness, transparent, opacity, emissive, emissiveIntensity, side, depthWrite, edges, surface, onFloor].join(':')
    return cached(materials, key, create) as THREE.MeshStandardMaterial
  }

  // Culoare plină, fără lumină (fundalul plăcuțelor cu text)
  const flat = (color: number) => cached(materials, `flat:${color}`, () => new THREE.MeshBasicMaterial({ color })) as THREE.MeshBasicMaterial

  /**
   * Vopsea pe podea (marcajele, zonele, fundalul plăcuțelor de pe jos): culoare plină, fără lumină, într-un strat de
   * pe jos (floorLayer; renderOrder-ul îl dă piesa, din FLOOR). opacity < 1: se vede podeaua prin ea.
   */
  const floorPaint = (color: number, { opacity = 1 }: { opacity?: number } = {}) =>
    cached(materials, `floor:${color}:${opacity}`, () => floorLayer(new THREE.MeshBasicMaterial({ color, opacity }))) as THREE.MeshBasicMaterial

  /**
   * Materialul de bază al textului de pe jos: transparent la marginile literelor, desenat după straturile podelei
   * și ascuns de ce stă în fața lui; tras spre cameră față de placă, ca să nu se bată cu ea de departe.
   */
  const floorText = () =>
    cached(
      materials,
      'floor-text',
      () =>
        new THREE.MeshBasicMaterial({
          transparent: true,
          depthWrite: false,
          polygonOffset: true,
          polygonOffsetFactor: -1,
          polygonOffsetUnits: -4,
        }),
    ) as THREE.MeshBasicMaterial

  /**
   * Ce luminează (dispersorul lămpilor): alb plin, de `white` ori albul (peste ce strânge tone mapping-ul,
   * palette.ts), fără umbre; cu stratul „Texturi”, cu textura suprafeței date.
   */
  const glow = (white: number, surface: SurfaceName) =>
    cached(materials, `glow:${white}:${surface}`, () => {
      const lit = new THREE.MeshBasicMaterial({ color: new THREE.Color().setScalar(white) })
      surfaces?.attach(lit, surface)
      return lit
    }) as THREE.MeshBasicMaterial

  /**
   * O piesă, în culoarea dată (sau cu materialul dat). edges: cât de tare e conturul (0: deloc); e al materialului,
   * deci piesele cu același material au același contur. surface: din ce e făcută piesa în culoarea dată.
   */
  function mesh(geometry: THREE.BufferGeometry, look: number | THREE.Material, { edges, surface, castShadow = true, receiveShadow = true }: MeshOptions = {}) {
    const mat = look instanceof THREE.Material ? look : material(look, { edges, surface })
    if (edges !== undefined) mat.userData.edges = edges
    const piece = new THREE.Mesh(geometry, mat)
    piece.castShadow = castShadow && !mat.transparent
    piece.receiveShadow = receiveShadow
    return piece
  }

  function dispose() {
    for (const geometry of geometries.values()) geometry.dispose()
    for (const mat of [...materials.values(), ...unique]) {
      surfaces?.detach(mat)
      mat.dispose()
    }
    geometries.clear()
    materials.clear()
    unique.clear()
  }

  return { box, cylinder, floorPlane, material, flat, floorPaint, floorText, glow, mesh, dispose }
}

export type Kit = ReturnType<typeof createKit>

/** O piesă cu geometrie și material (plasă, linie, puncte), oricare ar fi felul ei. */
type Drawn = THREE.Object3D & { geometry?: THREE.BufferGeometry; material?: THREE.Material | THREE.Material[] }

/**
 * Unește piesele statice ale unui grup: o plasă pe material, în locul a sute de piese. Un raft de 30 de coloane
 * rămâne câteva apeluri de desenare, deci scena merge și cu sute de rafturi. Ce are userData.live (uși, LED-uri,
 * plăcuțe ascunse la cerere) rămâne neatins, cu tot ce e sub el.
 */
export function bake<G extends THREE.Object3D>(group: G): G {
  group.updateMatrixWorld(true)
  const toGroup = new THREE.Matrix4().copy(group.matrixWorld).invert()
  type Bucket = { material: THREE.Material; castShadow: boolean; receiveShadow: boolean; renderOrder: number; parts: THREE.BufferGeometry[] }
  const buckets = new Map<string, Bucket>()
  const baked: THREE.Object3D[] = []

  ;(function collect(object: THREE.Object3D) {
    for (const child of object.children) {
      if (child.userData.live) continue
      const piece = child as THREE.Mesh
      const mergeable = piece.isMesh && !(piece as THREE.InstancedMesh).isInstancedMesh
      if (mergeable && piece.geometry && !Array.isArray(piece.material)) {
        // ordinea de desenare (renderOrder: straturile podelei, FLOOR) rămâne a piesei
        const key = `${piece.material.uuid}:${piece.castShadow}:${piece.receiveShadow}:${piece.renderOrder}:${piece.geometry.index ? 1 : 0}`
        let bucket = buckets.get(key)
        if (!bucket) {
          bucket = { material: piece.material, castShadow: piece.castShadow, receiveShadow: piece.receiveShadow, renderOrder: piece.renderOrder, parts: [] }
          buckets.set(key, bucket)
        }
        bucket.parts.push(piece.geometry.clone().applyMatrix4(new THREE.Matrix4().multiplyMatrices(toGroup, piece.matrixWorld)))
        baked.push(piece)
      }
      collect(child)
    }
  })(group)

  for (const object of baked) object.removeFromParent()
  // ce a rămas gol după mutare (grupuri ajutătoare) iese din scenă
  ;(function prune(object: THREE.Object3D) {
    for (const child of [...object.children]) {
      prune(child)
      if (child.type === 'Group' && child.children.length === 0 && !child.userData.live) child.removeFromParent()
    }
  })(group)

  for (const bucket of buckets.values()) {
    const geometry = mergeGeometries(bucket.parts, false)
    for (const part of bucket.parts) part.dispose()
    if (!geometry) continue
    geometry.userData.baked = true
    const merged = new THREE.Mesh(geometry, bucket.material)
    merged.castShadow = bucket.castShadow
    merged.receiveShadow = bucket.receiveShadow
    merged.renderOrder = bucket.renderOrder
    group.add(merged)
  }
  return group
}

/**
 * Scoate un grup din scenă și eliberează ce e doar al lui: geometriile unite, instanțele și ce e marcat cu
 * userData.owned (făcut pe loc, nu din trusă). Ce vine din trusă rămâne, pentru alte piese.
 */
export function release(group: THREE.Object3D) {
  group.removeFromParent()
  group.traverse((object) => {
    const piece = object as Drawn
    if (piece.geometry?.userData.baked || piece.geometry?.userData.owned) piece.geometry.dispose()
    for (const material of [piece.material ?? []].flat()) {
      if (material.userData.owned) material.dispose()
    }
    if ((object as THREE.InstancedMesh).isInstancedMesh) (object as THREE.InstancedMesh).dispose()
  })
}

/** Marchează geometria și materialul unei piese făcute pe loc: release() le eliberează. */
export function owned<O extends THREE.Object3D>(object: O): O {
  const piece = object as O & Drawn
  if (piece.geometry) piece.geometry.userData.owned = true
  for (const material of [piece.material ?? []].flat()) material.userData.owned = true
  return object
}
