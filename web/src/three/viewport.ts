import * as THREE from 'three'
import { OrbitControls } from 'three/addons/controls/OrbitControls.js'
import { token } from '../ui/tokens.ts'
import { createCameraWatch } from './camera-watch.ts'
import { createFrameStats } from './frame-stats.ts'
import { REDRAW } from './redraw.ts'

// Baza pentru orice scenă 3D: renderer, cameră, controale cu mouse-ul, redimensionare după container și bucla de
// randare. dispose() le oprește pe toate (la plecarea de pe pagină: altfel bucla și contextul WebGL rămân pornite).
//
// onUpdate(dt) rulează la fiecare cadru înainte de randare (animații, camera care se mută), onDraw() chiar înaintea
// desenului, cu camera la locul ei pentru cadrul acesta (după controale; ce se vede din ea: decuparea), onFrame() după
// randare (etichetele HTML puse peste scenă). dt e în secunde, cel mult 0,05.
//
// Opțional: pixelRatio, câți pixeli de desen pe pixel CSS, cel mult (pe ecranele dense); exposure pornește tone
// mapping-ul (ACES, cu expunerea dată); effects(scene, camera), efectele pe tot ecranul (de exemplu
// warehouse/render/effects.ts). Cu efecte, scena se desenează în HDR, efectele lucrează pe ea, iar tone mapping-ul
// și culorile pentru ecran le pune renderer-ul la sfârșit, pe toată imaginea. measure: contorul de cadre
// (frame-stats.ts), citit din stats; apelurile și triunghiurile se numără pe tot cadrul, cu toate trecerile lui.
//
// onDemand: se desenează doar ce s-a schimbat. Bucla rămâne pornită (mouse-ul, tastele, inerția camerei), dar un
// cadru se desenează doar dacă s-a mișcat camera sau s-a schimbat mărimea desenului (camera-watch.ts), dacă s-a
// cerut (invalidate(), după o schimbare făcută de scenă) sau dacă o piesă s-a schimbat singură și și-a anunțat
// scena (redraw.ts). Altfel placa video stă, iar pe ecran rămâne ultimul cadru. Harta umbrelor se refă doar după o
// schimbare a scenei: lumina și ce face umbră țin de scenă, iar camera mutată n-o schimbă (frameWork).

/**
 * Ce se face într-un cadru: dacă se desenează (fără onDemand, mereu; cu el, după o schimbare a scenei sau a camerei)
 * și dacă se reface harta umbrelor (cu onDemand, doar după o schimbare a scenei: changed).
 */
export function frameWork({ onDemand, changed, moved }: { onDemand: boolean; changed: boolean; moved: boolean }) {
  return { draw: !onDemand || changed || moved, shadows: !onDemand || changed }
}

/** Un efect pe tot ecranul, pe care renderer-ul îl rulează după scenă și îl eliberează vederea. */
export type ScreenEffect = THREE.Effect & { dispose(): void }

export type ViewportOptions = {
  background?: THREE.ColorRepresentation
  fov?: number
  near?: number
  far?: number
  pixelRatio?: number
  exposure?: number | null
  effects?: ((scene: THREE.Scene, camera: THREE.PerspectiveCamera) => ScreenEffect[]) | null
  powerPreference?: WebGLPowerPreference
  measure?: boolean
  onDemand?: boolean
  onResize?: (width: number, height: number) => void
  onUpdate?: (dt: number) => void
  onDraw?: () => void
  onFrame?: () => void
}

export function createViewport(
  container: HTMLElement,
  {
    background = token('surface', '#ffffff'),
    fov = 40,
    near = 0.1,
    far = 500,
    pixelRatio = 2,
    exposure = null,
    effects = null,
    powerPreference = 'default',
    measure = false,
    onDemand = false,
    onResize,
    onUpdate,
    onDraw,
    onFrame,
  }: ViewportOptions = {},
) {
  const scene = new THREE.Scene()
  scene.background = new THREE.Color(background)

  const camera = new THREE.PerspectiveCamera(fov, 1, near, far)

  const renderer = new THREE.WebGLRenderer({
    antialias: true,
    powerPreference,
    outputBufferType: effects ? THREE.HalfFloatType : THREE.UnsignedByteType,
  })
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, pixelRatio))
  renderer.shadowMap.enabled = true
  renderer.shadowMap.autoUpdate = !onDemand // cu onDemand, harta umbrelor o cere bucla (frameWork)
  if (exposure) {
    renderer.toneMapping = THREE.ACESFilmicToneMapping
    renderer.toneMappingExposure = exposure
  }
  const passes = effects?.(scene, camera) ?? []
  if (passes.length) renderer.setEffects(passes)
  renderer.domElement.setAttribute('aria-hidden', 'true')
  container.appendChild(renderer.domElement)

  const controls = new OrbitControls(camera, renderer.domElement)
  controls.enableDamping = true

  function resize() {
    const w = container.clientWidth
    const h = container.clientHeight
    if (!w || !h) return
    camera.aspect = w / h
    camera.updateProjectionMatrix()
    renderer.setSize(w, h)
    onResize?.(w, h)
  }
  const observer = new ResizeObserver(resize)
  observer.observe(container)

  let last: number | null = null
  let rendering = false
  const watch = onDemand ? createCameraWatch(camera, renderer.domElement) : null
  let asked = true // primul cadru se desenează
  let drawing = false // s-a desenat ultimul cadru al buclei?
  const invalidate = () => {
    asked = true
  }
  scene.addEventListener(REDRAW, invalidate)
  // contextul WebGL pierdut și refăcut (de browser): desenul e gol
  renderer.domElement.addEventListener('webglcontextrestored', invalidate)
  const stats = measure ? createFrameStats() : null
  // cu contorul, numărătoarea desenului o golește bucla, o dată pe cadru (altfel o golește fiecare desen al
  // cadrului: umbrele, scena, contururile)
  if (stats) renderer.info.autoReset = false

  function frame(time: number) {
    const began = stats ? performance.now() : 0
    if (stats) renderer.info.reset()
    const dt = last === null ? 0 : Math.min((time - last) / 1000, 0.05)
    last = time
    onUpdate?.(dt)
    if (controls.enabled) controls.update() // oprite: camera o mută altcineva (plimbarea)
    const work = frameWork({ onDemand, changed: asked, moved: watch?.changed() ?? true })
    drawing = work.draw
    if (!drawing) {
      stats?.reset() // în repaus: cadrele pe secundă se măsoară doar cât se desenează încontinuu
      return
    }
    asked = false
    renderer.shadowMap.needsUpdate = work.shadows
    onDraw?.()
    renderer.render(scene, camera)
    watch?.drawn()
    onFrame?.()
    stats?.record(time, performance.now() - began, renderer.info.render)
  }

  function setRendering(active: boolean) {
    if (rendering === active) return
    rendering = active
    last = null
    asked = true
    stats?.reset()
    if (active) resize()
    renderer.setAnimationLoop(active ? frame : null)
  }

  setRendering(true)

  function dispose() {
    setRendering(false)
    scene.removeEventListener(REDRAW, invalidate)
    renderer.domElement.removeEventListener('webglcontextrestored', invalidate)
    observer.disconnect()
    controls.dispose()
    scene.traverse((object) => {
      const mesh = object as Partial<THREE.Mesh>
      mesh.geometry?.dispose()
      for (const material of [mesh.material ?? []].flat()) {
        ;(material as Partial<THREE.MeshStandardMaterial>).map?.dispose()
        material.dispose()
      }
    })
    for (const pass of passes) pass.dispose()
    renderer.dispose()
    renderer.forceContextLoss()
    renderer.domElement.remove()
  }

  return {
    scene,
    camera,
    renderer,
    controls,
    setRendering,
    dispose,
    /** Cu onDemand: scena s-a schimbat, cadrul următor se desenează. */
    invalidate,
    /** S-a desenat ultimul cadru al buclei? (cu onDemand, false în repaus) */
    get drawing() {
      return drawing
    },
    /** Ultima secundă de cadre (frame-stats.ts), cu measure; altfel sau până la prima, null. */
    get stats() {
      return stats?.summary ?? null
    },
  }
}
