import * as THREE from 'three'

// S-a mișcat camera de la ultimul cadru desenat? (viewport.ts, cu onDemand) Locul și direcția ei, unghiul de
// vedere și mărimea desenului, oricine le-ar fi schimbat: mouse-ul, tastele, plimbarea, mutarea lină, urmărirea
// unui obiect. Mișcările line (inerția mouse-ului, apropierea treptată) se sting încet: ce mai rămâne din ele sub
// UNSEEN nu se vede, deci nu ține desenul pornit.

/** Cât se poate schimba o valoare a camerei fără să se vadă: un micron, o milionime de radian (sub o miime de pixel). */
const UNSEEN = 1e-6

const differs = (a: THREE.Matrix4, b: THREE.Matrix4) => a.elements.some((value, i) => Math.abs(value - b.elements[i]!) > UNSEEN)

/** `canvas`: desenul (pixeli); o altă mărime îl golește. */
export function createCameraWatch(camera: THREE.Camera, canvas: { width: number; height: number }) {
  const placed = new THREE.Matrix4() // camera la ultimul desen: locul și direcția
  const lens = new THREE.Matrix4() // unghiul de vedere și proporțiile
  let size: string | null = null

  return {
    /** S-a schimbat ceva de la ultimul cadru desenat (sau nu s-a desenat încă niciunul)? */
    changed() {
      camera.updateMatrixWorld()
      return size !== `${canvas.width}x${canvas.height}` || differs(camera.matrixWorld, placed) || differs(camera.projectionMatrix, lens)
    },
    /** Cadrul s-a desenat cu camera de acum. */
    drawn() {
      placed.copy(camera.matrixWorld)
      lens.copy(camera.projectionMatrix)
      size = `${canvas.width}x${canvas.height}`
    },
  }
}
