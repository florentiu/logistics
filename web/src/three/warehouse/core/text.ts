import * as THREE from 'three'
import { BatchedText, Text } from 'troika-three-text'
import { FLOOR, owned, type Kit } from './kit.ts'
import { hexColor } from './palette.ts'
import { redraw } from '../../redraw.ts'

// Textul din scenă (plăcuțele rândurilor, ale rampelor, ale zonelor, etichetele de pe grinzi,
// opririle simulării), desenat pe placa video din forma literelor (SDF, troika-three-text): clar de
// aproape, de departe și din unghi. Fonturile sunt ale aplicației (IBM Plex, cu diacriticele,
// licența în fonts/OFL.txt) și vin de la ea, nu de pe alte servere. Literele se pregătesc în
// fundal la prima desenare: până atunci, textul nu se vede. Multe texte la fel de folosite (codurile
// rândurilor, etichetele de pe grinzi) se desenează împreună, într-un singur apel (createTextBatch).

const FONTS: Record<'sans' | 'mono', string> = {
  sans: new URL('../fonts/IBMPlexSans-Bold.woff', import.meta.url).href,
  mono: new URL('../fonts/IBMPlexMono-Bold.woff', import.meta.url).href,
}

/** Un text din scenă (sceneText). */
export type SceneText = Text

/**
 * E un text din scenă? Se estompează prin opacitatea literelor (fillOpacity), nu printr-un alt material: materialul
 * lui e făcut de bibliotecă din cel de bază și nu se clonează.
 */
export const isSceneText = (object: THREE.Object3D): object is SceneText => object instanceof Text

/**
 * Un text centrat pe (0, 0), cu fața spre +z, cu literele înalte de `size` m (em). Dacă iese mai
 * lat de `maxWidth` m, se micșorează cât să încapă. `material`, dacă e dat: materialul de bază
 * (de exemplu cu polygonOffset, ca să rămână deasupra a ce e pe podea). Se eliberează cu grupul lui
 * (release) și nu se unește cu piesele statice (bake).
 */
export function sceneText(
  text: string,
  { size, color = '#ffffff', font = 'sans', maxWidth = Infinity, material }: { size: number; color?: string; font?: 'sans' | 'mono'; maxWidth?: number; material?: THREE.Material },
) {
  const label = new Text()
  Object.assign(label, { text, fontSize: size, color, font: FONTS[font], anchorX: 'center', anchorY: 'middle' })
  if (material) label.material = material
  label.userData.live = true
  // literele se pregătesc la prima desenare, iar până atunci textul n-are mărime: decupat după
  // cadru (frustum culling), n-ar fi desenat, deci nici pregătit, niciodată. Așa că până sunt gata
  // se desenează oriunde ar fi, apoi, cu mărimea literelor, doar în cadru, ca orice piesă. Gata,
  // literele se văd abia la următorul desen: textul își anunță scena (desenarea la cerere).
  label.frustumCulled = false
  label.addEventListener('synccomplete', () => {
    label.frustumCulled = true
    redraw(label)
  })
  if (maxWidth < Infinity) {
    label.addEventListener('synccomplete', () => {
      // gata: literele au mărime
      const [minX, , maxX] = label.textRenderInfo!.blockBounds
      label.scale.setScalar(Math.min(1, maxWidth / Math.max(1e-6, maxX - minX)))
    })
  }
  return owned(label)
}

/**
 * O plăcuță în relief (a rândului, a rampei, a scannerului): o cutie în culoarea fundalului, cu
 * textul pe cele două fețe dinspre ±x. Conturul cutiei îl desenează placa video. Mărimea (m): grosimea (x),
 * înălțimea (y) și lățimea (z).
 */
export function signBox(kit: Kit, text: string, [thick, height, width]: [number, number, number], { background, color }: { background: number | string; color: string }) {
  const sign = new THREE.Group()
  sign.userData.live = true
  sign.add(new THREE.Mesh(kit.box(thick, height, width), kit.flat(hexColor(background))))
  for (const side of [1, -1]) {
    const label = sceneText(text, { size: height * 0.48, color, maxWidth: width * 0.86 })
    label.position.x = side * (thick / 2 + 0.002)
    label.rotation.y = (side * Math.PI) / 2
    sign.add(label)
  }
  return sign
}

/**
 * O plăcuță cu text întinsă pe podea (m), lată cât îi trebuie textului, dar nu mai mult de maxWidth.
 * Fundalul e cel mai de sus strat de pe jos (FLOOR.plate), iar textul se desenează după el.
 */
export function floorLabel(
  kit: Kit,
  text: string,
  { x, z, height = 0.9, maxWidth = Infinity, background, color }: { x: number; z: number; height?: number; maxWidth?: number; background: number | string; color: string },
) {
  const width = Math.min(maxWidth, Math.max(height * 2.5, text.length * height * 0.42 + height * 0.6))
  const label = new THREE.Group()
  label.userData.live = true
  label.position.set(x, 0.012, z)
  const plate = new THREE.Mesh(kit.floorPlane(width, height), kit.floorPaint(hexColor(background)))
  plate.renderOrder = FLOOR.plate
  const words = sceneText(text, { size: height * 0.48, color, maxWidth: width - height * 0.3, material: kit.floorText() })
  words.rotation.x = -Math.PI / 2
  words.position.y = 0.002
  label.add(plate, words)
  return label
}

/** Un text dintr-un lot: cheia lui (cine îl arată), ce scrie, unde stă (fața spre +z), mărimea literelor (em, m), culoarea, fontul și lățimea în care trebuie să încapă (m). */
export type TextEntry = { key: string; text: string; matrix: THREE.Matrix4; size: number; color: string; font?: 'sans' | 'mono'; maxWidth?: number }

const _fit = new THREE.Vector3()

/**
 * Texte desenate împreună (BatchedText din troika: un singur apel de desenare), refolosite: show(entries) arată exact
 * textele date, după cheie. Unul care rămâne la aceeași cheie nu se mai pregătește din nou; cele care nu mai trebuie se
 * golesc și se refolosesc pentru altele. Literele se pregătesc în fundal (în worker-ul bibliotecii), iar când sunt
 * gata, lotul își anunță scena (redraw).
 */
export function createTextBatch() {
  const batch = new BatchedText()
  // literele se pregătesc când lotul se desenează, iar până atunci n-are mărime: se desenează oricând (membrii lui
  // sunt oricum peste tot în jurul camerei)
  batch.frustumCulled = false
  batch.userData.live = true
  batch.addEventListener('synccomplete', () => redraw(batch))
  const shown = new Map<string, Text>()
  const spare: Text[] = []
  const members: Text[] = []

  /** Locul textului, micșorat cât să încapă în lățimea lui (după ce literele sunt gata și textul are mărime). */
  function place(text: Text) {
    const { base, maxWidth } = text.userData as { base: THREE.Matrix4; maxWidth: number }
    const bounds = text.textRenderInfo?.blockBounds
    const scale = bounds && maxWidth < Infinity ? Math.min(1, maxWidth / Math.max(1e-6, bounds[2] - bounds[0])) : 1
    text.matrix.copy(base).scale(_fit.setScalar(scale))
  }

  function member() {
    const text = new Text()
    Object.assign(text, { anchorX: 'center', anchorY: 'middle', matrixAutoUpdate: false })
    text.userData = { base: new THREE.Matrix4(), maxWidth: Infinity }
    text.addEventListener('synccomplete', () => place(text))
    batch.addText(text)
    members.push(text)
    return text
  }

  return {
    /** Ce se pune în scenă: lotul (fără umbre, fără contur: e transparent). */
    object: batch as THREE.Mesh,
    show(entries: TextEntry[]) {
      const wanted = new Set(entries.map((entry) => entry.key))
      for (const [key, text] of shown) {
        if (wanted.has(key)) continue
        shown.delete(key)
        text.text = ''
        spare.push(text)
      }
      for (const entry of entries) {
        let text = shown.get(entry.key)
        if (!text) shown.set(entry.key, (text = spare.pop() ?? member()))
        // aceleași valori nu-l pregătesc din nou
        Object.assign(text, { text: entry.text, fontSize: entry.size, color: entry.color, font: FONTS[entry.font ?? 'sans'] })
        text.userData.base.copy(entry.matrix)
        text.userData.maxWidth = entry.maxWidth ?? Infinity
        place(text)
      }
    },
    dispose() {
      for (const text of members) text.dispose()
      batch.dispose()
      batch.removeFromParent()
    },
  }
}

export type TextBatch = ReturnType<typeof createTextBatch>

