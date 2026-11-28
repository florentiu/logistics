import * as THREE from 'three'
import { diffuserTexture, shippingLabelTexture, tireMarksTexture } from './drawn-textures.ts'
import { RAL } from './palette.ts'
import { SurfaceMaterial } from './surface-material.ts'

// Suprafețele reale ale depozitului, pentru stratul „Texturi”: din ce e făcută fiecare piesă (beton, vopsea în câmp
// electrostatic, panou sandwich, carton, lemn de palet, tablă striată…), cu hărțile ei și cum arată. Fără strat,
// piesele rămân desenul CAD (culorile din palette.ts).
//
// Hărțile sunt fotografii CC0 (ambientCG, Poly Haven) din textures/, pregătite pentru scenă de
// scripts/textures/build.py (rețeta fiecăreia e acolo; tot de acolo se refac): culoarea calibrată la albedo-ul
// materialului real (betonul unei hale e gri mediu, nu închis cum iese din scanare), micșorate cât se repetă fără
// margini (1024 px podeaua, 512 px restul) și cu rugozitatea, ocluzia și metalul într-o singură imagine („orm”: R =
// ocluzia, G = rugozitatea, B = metalul, cum le citește three.js). Eticheta de expediere, dispersorul lămpilor și
// urmele de roți sunt desenate în cod (drawn-textures.ts).
//
// tile: câți metri acoperă textura (coordonatele sunt în metri: surface-material.ts); projection: planar (după
// fețele piesei), grain (fibra pe latura lungă, pe instanțe) sau face (toată textura pe fiecare față: etichetele,
// dispersorul); tint: culoarea rămâne a piesei (vopseaua unui raft e albastră sau portocalie), altfel e a texturii;
// look: cum arată cu texturile (rugozitatea și metalul înmulțesc hărțile, care au deja valorile materialului real:
// 1 le lasă cum sunt).

type MapSlot = 'map' | 'normalMap' | 'roughnessMap' | 'metalnessMap' | 'aoMap'

/** Cum arată materialul (cu texturile, sau desenul CAD de pus la loc). */
type Look = { color?: number; roughness?: number; metalness?: number; normalScale?: number; aoMapIntensity?: number; envMapIntensity?: number }

/** O suprafață: hărțile ei (un fișier din textures/ sau o textură desenată în cod), scara, proiecția și cum arată. */
type Surface = {
  maps?: Partial<Record<MapSlot, string | (() => THREE.Texture)>>
  tile?: number
  projection: 'planar' | 'grain' | 'face'
  tint?: boolean
  look: Look
  source?: string
  license?: string
}

// Vopsea în câmp electrostatic, semilucioasă: dielectric, cu o variație fină a nuanței (±6 %) și a luciului și cu
// zgârieturi fine (de la paleți și furci). În culoarea piesei (paint) sau a vopselei reale a rafturilor (RAL,
// palette.ts).
const POWDER_COAT = {
  maps: { map: 'paint-color', roughnessMap: 'paint-orm' },
  tile: 1,
  projection: 'planar',
  look: { roughness: 1, metalness: 0, envMapIntensity: 1 },
  source: 'https://ambientcg.com/a/Metal029',
  license: 'CC0',
} satisfies Surface

const catalog = {
  concrete: {
    // pardoseala halei: beton elicopterizat și sigilat, folosit (albedo ~0,3, cu un luciu slab), cu rosturile tăiate
    // pe marginea texturii: o placă la fiecare 6 m, cât sunt rosturile în hale
    maps: { map: 'concrete-color', normalMap: 'concrete-normal', roughnessMap: 'concrete-orm', aoMap: 'concrete-orm' },
    tile: 6,
    projection: 'planar',
    look: { roughness: 1, metalness: 0, normalScale: 0.5, aoMapIntensity: 0.6, envMapIntensity: 0.6 },
    source: 'https://ambientcg.com/a/Concrete042A',
    license: 'CC0',
  },
  tireMarks: {
    // urmele de roți ale stivuitoarelor pe culoare (desenate în cod), în transparență peste beton
    maps: { map: tireMarksTexture },
    tile: 4,
    projection: 'planar',
    look: { roughness: 0.95, metalness: 0, envMapIntensity: 0.4 },
  },
  // structura halei, stâlpii rampei, polițele, echipamentele: vopsite în culoarea piesei
  paint: { ...POWDER_COAT, tint: true },
  // rafturile de paletizare și consolă: stâlpii albaștri, grinzile portocalii
  rackBlue: { ...POWDER_COAT, look: { ...POWDER_COAT.look, color: RAL.gentianBlue } },
  rackOrange: { ...POWDER_COAT, look: { ...POWDER_COAT.look, color: RAL.pureOrange } },
  wallPanel: {
    // fața dinăuntru a panourilor sandwich, albă, cu nervurile tablei
    maps: { normalMap: 'wall-panel-normal' },
    tile: 2,
    projection: 'planar',
    tint: true,
    look: { roughness: 0.62, metalness: 0, normalScale: 0.55, envMapIntensity: 0.8 },
    source: 'https://polyhaven.com/a/box_profile_metal_sheet',
    license: 'CC0',
  },
  roofPanel: {
    // tabla cutată a acoperișului, văzută de dedesubt, cu umbra din adânciturile profilului
    maps: { normalMap: 'wall-panel-normal', aoMap: 'ceiling-ao' },
    tile: 2,
    projection: 'planar',
    tint: true,
    look: { roughness: 0.9, metalness: 0, normalScale: 0.8, aoMapIntensity: 0.7, envMapIntensity: 0.6 },
    source: 'https://polyhaven.com/a/box_profile_metal_sheet',
    license: 'CC0',
  },
  plinth: {
    // soclul pereților: panouri de beton prefabricat
    maps: { map: 'plinth-color', normalMap: 'plinth-normal', roughnessMap: 'plinth-orm' },
    tile: 2,
    projection: 'planar',
    look: { roughness: 1, metalness: 0, normalScale: 0.6, envMapIntensity: 0.5 },
    source: 'https://ambientcg.com/a/Concrete034',
    license: 'CC0',
  },
  aluminium: {
    // corpul lămpilor și rolele benzii: aluminiu periat
    maps: { normalMap: 'lamp-housing-normal' },
    tile: 0.24,
    projection: 'planar',
    look: { color: 0xc9ced4, roughness: 0.38, metalness: 1, normalScale: 0.65, envMapIntensity: 1 },
    source: 'https://ambientcg.com/a/Metal050B',
    license: 'CC0',
  },
  diffuser: {
    // dispersorul opal al lămpilor LED: luminează (culoarea piesei, peste alb), cu striații fine
    maps: { map: diffuserTexture },
    projection: 'face',
    tint: true,
    look: {},
  },
  cardboard: {
    // carton ondulat kraft, cu ondulele lui
    maps: { map: 'cardboard-color', normalMap: 'cardboard-normal', roughnessMap: 'cardboard-orm' },
    tile: 0.5,
    projection: 'planar',
    look: { roughness: 1, metalness: 0, normalScale: 0.6, envMapIntensity: 0.5 },
    source: 'https://ambientcg.com/a/Cardboard002',
    license: 'CC0',
  },
  tape: {
    // banda adezivă transparentă, peste carton: aceeași culoare, lucioasă
    projection: 'face',
    look: { color: 0xa8875c, roughness: 0.28, metalness: 0, envMapIntensity: 1 },
  },
  label: {
    // eticheta de expediere, tipărită (desenată în cod), pe hârtie termică
    maps: { map: shippingLabelTexture },
    projection: 'face',
    tint: true,
    look: { roughness: 0.7, metalness: 0, envMapIntensity: 0.5 },
  },
  palletWood: {
    // scândurile paletului EUR: molid geluit brut, puțin folosit; fibra pe lungimea scândurii
    maps: { map: 'pallet-wood-color', normalMap: 'pallet-wood-normal', roughnessMap: 'pallet-wood-orm' },
    tile: 1,
    projection: 'grain',
    look: { roughness: 1, metalness: 0, normalScale: 0.8, envMapIntensity: 0.4 },
    source: 'https://ambientcg.com/a/Wood046',
    license: 'CC0',
  },
  palletBlock: {
    // calupurile paletului: așchii de lemn presate
    maps: { map: 'pallet-block-color', normalMap: 'pallet-block-normal', roughnessMap: 'pallet-block-orm' },
    tile: 0.5,
    projection: 'planar',
    look: { roughness: 1, metalness: 0, normalScale: 0.8, envMapIntensity: 0.4 },
    source: 'https://ambientcg.com/a/Chipboard005',
    license: 'CC0',
  },
  treadPlate: {
    // nivelatorul rampei: tablă striată de oțel
    maps: { map: 'tread-plate-color', normalMap: 'tread-plate-normal', roughnessMap: 'tread-plate-orm', metalnessMap: 'tread-plate-orm' },
    tile: 0.5,
    projection: 'planar',
    look: { roughness: 1, metalness: 1, normalScale: 1, envMapIntensity: 1 },
    source: 'https://ambientcg.com/a/DiamondPlate001',
    license: 'CC0',
  },
  rubber: {
    // tampoanele rampei, roțile, banda transportoare
    maps: { map: 'rubber-color', normalMap: 'rubber-normal', roughnessMap: 'rubber-orm' },
    tile: 0.5,
    projection: 'planar',
    look: { roughness: 1, metalness: 0, normalScale: 0.7, envMapIntensity: 0.4 },
    source: 'https://ambientcg.com/a/Rubber004',
    license: 'CC0',
  },
  plastic: {
    // carcasele de plastic (AGV-ul) și panourile remorcii: culoarea piesei, luciul plasticului
    maps: { roughnessMap: 'plastic-orm' },
    tile: 1,
    projection: 'planar',
    tint: true,
    look: { roughness: 1, metalness: 0, envMapIntensity: 0.8 },
    source: 'https://ambientcg.com/a/Plastic013A',
    license: 'CC0',
  },
  glass: {
    // geamurile cabinei: netede, cu reflexiile mediului
    projection: 'face',
    tint: true,
    look: { roughness: 0.05, metalness: 0, envMapIntensity: 1.5 },
  },
} satisfies Record<string, Surface>

/** Din ce e făcută o piesă: o cheie din SURFACES. */
export type SurfaceName = keyof typeof catalog

export const SURFACES: Record<SurfaceName, Surface> = catalog

/** Un material care primește texturi: al pieselor (standard) sau al celor care luminează (de bază). */
export type DressedMaterial = THREE.MeshStandardMaterial | THREE.MeshBasicMaterial

/**
 * Un material (desenul CAD, cu parametrii dați) al unei piese din suprafața dată: textura în metri pe piesă
 * (SurfaceMaterial) sau, cu proiecția „face”, pe toată fața ei. Îl atașează cine îl face.
 */
export function surfaceMaterial(surface: SurfaceName, parameters: THREE.MeshStandardMaterialParameters) {
  const { projection } = SURFACES[surface]
  return projection === 'face' ? new THREE.MeshStandardMaterial(parameters) : new SurfaceMaterial(parameters, { projection })
}

const SLOTS: MapSlot[] = ['map', 'normalMap', 'roughnessMap', 'metalnessMap', 'aoMap']
const SCALARS = ['roughness', 'metalness', 'aoMapIntensity', 'envMapIntensity'] as const
const WHITE = new THREE.Color(0xffffff)

const textureUrl = (file: string) => new URL(`../textures/${file}.webp`, import.meta.url).href

/** Ce are materialul fără texturi (desenul CAD), ca să fie pus la loc. */
type CadLook = { color: THREE.Color; normalScale: THREE.Vector2 | undefined } & Partial<Record<(typeof SCALARS)[number], number>>

/** Proprietățile materialului după nume (sloturile hărților și valorile lor diferă între standard și de bază). */
const fieldsOf = (material: DressedMaterial) => material as unknown as Record<string, unknown>

function cadLook(material: DressedMaterial): CadLook {
  const look: CadLook = { color: material.color.clone(), normalScale: 'normalScale' in material ? material.normalScale.clone() : undefined }
  for (const key of SCALARS) if (key in material) look[key] = fieldsOf(material)[key] as number
  return look
}

type TextureEntry = { texture: THREE.Texture; ready: boolean }
type Dressing = { name: SurfaceName; cad: CadLook; look: 'cad' | 'textured' }

/**
 * Proprietarul texturilor scenei: le încarcă la cerere (o dată pe fișier, la prima pornire a stratului), le pune
 * pe materialele atașate cât e pornit stratul (o suprafață trece pe texturi doar când are toate hărțile, nu pe
 * jumătate) și le eliberează la dispose(). Materialele sunt ale celor care le fac (trusa, stocul): le atașează
 * (attach) și le scot (detach) când le eliberează. onChange: după ce s-au schimbat materialele (stratul pornit sau
 * oprit, texturi sosite).
 */
export function createSurfaces({ anisotropy = 1, onChange = null }: { anisotropy?: number; onChange?: (() => void) | null } = {}) {
  const loader = new THREE.TextureLoader()
  const textures = new Map<string | (() => THREE.Texture), TextureEntry>() // fișier@tile sau funcția care desenează
  const dressed = new Map<DressedMaterial, Dressing>()
  let textured = false
  let disposed = false

  function textureFor(source: string | (() => THREE.Texture), slot: MapSlot, tile: number | undefined) {
    const key = typeof source === 'function' ? source : `${source}@${tile}`
    let entry = textures.get(key)
    if (entry) return entry
    if (typeof source === 'function') {
      entry = { texture: source(), ready: true } // desenată în cod: are deja culorile ei
    } else {
      const loading: TextureEntry = {
        texture: loader.load(textureUrl(source), () => {
          if (disposed) return
          loading.ready = true
          refresh()
        }),
        ready: false,
      }
      loading.texture.colorSpace = slot === 'map' ? THREE.SRGBColorSpace : THREE.NoColorSpace
      entry = loading
    }
    if (tile) {
      // în metri pe piesă (surface-material.ts): se repetă la fiecare `tile` m
      entry.texture.wrapS = entry.texture.wrapT = THREE.RepeatWrapping
      entry.texture.repeat.setScalar(1 / tile)
    }
    entry.texture.anisotropy = anisotropy
    textures.set(key, entry)
    return entry
  }

  /** Hărțile suprafeței, dacă sunt toate gata (le cere pe cele lipsă), altfel null. */
  function mapsOf(surface: Surface) {
    const maps: Partial<Record<MapSlot, THREE.Texture>> = {}
    let ready = true
    for (const [slot, source] of Object.entries(surface.maps ?? {}) as [MapSlot, string | (() => THREE.Texture)][]) {
      const entry = textureFor(source, slot, surface.tile)
      maps[slot] = entry.texture
      ready &&= entry.ready
    }
    return ready ? maps : null
  }

  /** Materialul cu texturile suprafeței (dacă stratul e pornit și sunt gata) sau ca în desenul CAD. */
  function dress(material: DressedMaterial, state: Dressing) {
    const surface = SURFACES[state.name]
    const maps = textured ? mapsOf(surface) : null
    const look = maps ? 'textured' : 'cad'
    if (state.look === look) return
    state.look = look

    const { cad } = state
    const fields = fieldsOf(material)
    for (const slot of SLOTS) if (slot in material) fields[slot] = maps?.[slot] ?? null
    const values: Partial<Record<(typeof SCALARS)[number], number>> = maps ? surface.look : cad
    for (const key of SCALARS) if (key in material && values[key] !== undefined) fields[key] = values[key]
    if ('normalScale' in material) {
      if (maps && surface.look.normalScale !== undefined) material.normalScale.setScalar(surface.look.normalScale)
      else if (cad.normalScale) material.normalScale.copy(cad.normalScale)
    }
    if (!maps || surface.tint) material.color.copy(cad.color)
    else material.color.set(surface.look.color ?? WHITE)
    material.needsUpdate = true // alt program pe placa video; și fantomele lui (ghosts) se refac
  }

  function refresh() {
    for (const [material, state] of dressed) dress(material, state)
    onChange?.()
  }

  return {
    /** Materialul e din suprafața dată: primește texturile ei cu stratul. */
    attach(material: DressedMaterial, name: SurfaceName) {
      if (!SURFACES[name]) throw new Error(`Suprafață necunoscută: ${name}`)
      const state: Dressing = { name, cad: cadLook(material), look: 'cad' }
      dressed.set(material, state)
      dress(material, state)
    },
    /** Materialul nu mai e al scenei (s-a eliberat): nu mai e atins. */
    detach(material: THREE.Material) {
      dressed.delete(material as DressedMaterial)
    },
    /** Suprafața materialului, sau null (desen CAD). */
    surfaceOf(material: THREE.Material) {
      return dressed.get(material as DressedMaterial)?.name ?? null
    },
    get textured() {
      return textured
    },
    setTextured(on: boolean) {
      textured = on
      refresh()
    },
    dispose() {
      disposed = true
      for (const { texture } of textures.values()) texture.dispose()
      textures.clear()
      dressed.clear()
    },
  }
}

export type Surfaces = ReturnType<typeof createSurfaces>
