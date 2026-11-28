import type * as THREE from 'three'
import { GTAOPass } from 'three/addons/postprocessing/GTAOPass.js'
import type { ScreenEffect } from '../../viewport.ts'
import { COLORS } from '../core/palette.ts'
import { Edges } from './edges.ts'

// Efectele pe tot ecranul, după ce s-a desenat scena depozitului. Le primește viewport.ts (effects) și le dă
// renderer-ului (setEffects), care le rulează în ordine și pune la sfârșit tone mapping-ul și culorile pentru ecran.

/**
 * Ocluzia ambientală (GTAO din three.js): umbra de contact din colțuri, dintre cutii, de sub paleți și de la
 * piciorul rafturilor. Lucrează pe adâncimea scenei deja desenate (needsDepthTexture: o primește de la renderer),
 * deci scena nu se mai desenează o dată pentru ea. Ce e transparent (rafturile estompate, harta de căldură) nu scrie
 * adâncime, deci nu face nici umbră.
 */
class AmbientOcclusion extends GTAOPass {
  needsDepthTexture = true

  setDepthTexture(texture: THREE.DepthTexture) {
    this.setGBuffer(texture)
  }
}

/**
 * Efectele, în ordinea în care se aplică (passes); fără ocluzia ambientală la calitatea redusă (quality.ts). edges:
 * contururile CAD, pe care scena le oprește cu texturile (edges.enabled).
 */
export function createEffects(scene: THREE.Scene, camera: THREE.PerspectiveCamera, { ambientOcclusion = true }: { ambientOcclusion?: boolean } = {}) {
  // contururile la sfârșit, peste umbre
  const edges = new Edges(scene, camera, { color: COLORS.line, strength: 0.9 })
  const passes: ScreenEffect[] = ambientOcclusion ? [createAmbientOcclusion(scene, camera), edges] : [edges]
  return { passes, edges }
}

function createAmbientOcclusion(scene: THREE.Scene, camera: THREE.PerspectiveCamera) {
  const ao = new AmbientOcclusion(scene, camera, 1, 1)
  ao.updateGtaoMaterial({
    radius: 0.5, // m: cât de departe caută umbra (colțurile dintre cutii, piciorul raftului)
    samples: 16,
  })
  // pe jumătate: umbra de contact se vede, dar golurile adânci (sub paleți) nu ies negre și nici granulația de pe
  // suprafețele văzute foarte din unghi (podeaua de sub grinzi, în plimbare)
  ao.blendIntensity = 0.5
  return ao
}
