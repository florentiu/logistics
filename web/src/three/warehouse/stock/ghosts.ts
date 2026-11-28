import * as THREE from 'three'
import { isSceneText } from '../core/text.ts'

// Piese „în fundal”: aceleași obiecte, cu materiale-fantomă (aproape transparente, fără umbre), ca
// să nu încurce vederea a ceea ce e ales. Rafturile își împart materialele (core/kit.ts), deci fantoma se
// face o dată pe material și se reface când materialul s-a schimbat (texturile pornite sau oprite);
// restore() pune materialele la loc, dispose() eliberează fantomele.

/** opacity: cât se mai văd fețele (0…1); transparente, nu au nici contur. */
export function createGhosts({ opacity = 0.09 }: { opacity?: number } = {}) {
  const ghosts = new Map<THREE.Material, THREE.Material>() // material → fantoma lui
  const faded = new Map<THREE.Object3D, () => void>() // obiectele estompate acum → cum se pun la loc

  function ghostOf(material: THREE.Material) {
    let ghost = ghosts.get(material)
    if (ghost?.userData.version === material.version) return ghost
    if (ghost) ghost.copy(material)
    else ghosts.set(material, (ghost = material.clone()))
    // ce se amestecă deja cu ce e sub el (vopseaua de pe podea, core/kit.ts) rămâne în ordinea lui
    ghost.transparent = material.blending === THREE.NormalBlending
    ghost.opacity = material.opacity * opacity
    ghost.depthWrite = false
    ghost.userData.version = material.version
    return ghost
  }

  function restore() {
    for (const back of faded.values()) back()
    faded.clear()
  }

  return {
    /** Estompează tot ce e în grupurile date (ce era deja estompat rămâne). */
    fade(groups: Iterable<THREE.Object3D>) {
      for (const group of groups) {
        group.traverse((object) => {
          if (faded.has(object)) return
          if (isSceneText(object)) {
            // textul (core/text.ts) are opacitatea lui
            const fill = object.fillOpacity
            object.fillOpacity = opacity
            faded.set(object, () => {
              object.fillOpacity = fill
            })
            return
          }
          const mesh = object as THREE.Mesh
          if (!mesh.isMesh) return
          const { material, castShadow } = mesh
          mesh.material = Array.isArray(material) ? material.map(ghostOf) : ghostOf(material)
          mesh.castShadow = false // fără umbre: nu mai e în cale
          faded.set(mesh, () => {
            mesh.material = material
            mesh.castShadow = castShadow
          })
        })
      }
    },
    /** Totul înapoi, cum era. */
    restore,
    get count() {
      return faded.size
    },
    dispose() {
      restore()
      for (const ghost of ghosts.values()) ghost.dispose()
      ghosts.clear()
    },
  }
}
