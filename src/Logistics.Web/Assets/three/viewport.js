import * as THREE from "three";
import { OrbitControls } from "three/addons/controls/OrbitControls.js";
import { token } from "../app/format.js";
import { createFrameStats } from "./frame-stats.js";

// Baza pentru orice scenă 3D: renderer, cameră, controale cu mouse-ul,
// redimensionare după container și bucla de randare. dispose() le oprește pe toate
// (la plecarea de pe pagină: altfel bucla și contextul WebGL rămân pornite).
//
// onUpdate(dt) rulează la fiecare cadru înainte de randare (animații, camera care se mută),
// onFrame() după randare (etichetele HTML puse peste scenă). dt e în secunde, cel mult 0,05.
//
// Opțional: pixelRatio, câți pixeli de desen pe pixel CSS, cel mult (pe ecranele dense);
// exposure pornește tone mapping-ul (ACES, cu expunerea dată); effects(scene, camera),
// efectele pe tot ecranul (de exemplu warehouse/render/effects.js). Cu efecte, scena se desenează
// în HDR, efectele lucrează pe ea, iar tone mapping-ul și culorile pentru ecran le pune
// renderer-ul la sfârșit, pe toată imaginea. measure: contorul de cadre (frame-stats.js), citit
// din stats; apelurile și triunghiurile se numără pe tot cadrul, cu toate trecerile lui.
export function createViewport(container, {
  background = token("surface", "#ffffff"),
  fov = 40,
  near = 0.1,
  far = 500,
  pixelRatio = 2,
  exposure = null,
  effects = null,
  powerPreference = "default",
  measure = false,
  onResize,
  onUpdate,
  onFrame,
} = {}) {
  const scene = new THREE.Scene();
  scene.background = new THREE.Color(background);

  const camera = new THREE.PerspectiveCamera(fov, 1, near, far);

  const renderer = new THREE.WebGLRenderer({
    antialias: true,
    powerPreference,
    outputBufferType: effects ? THREE.HalfFloatType : THREE.UnsignedByteType,
  });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, pixelRatio));
  renderer.shadowMap.enabled = true;
  if (exposure) {
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = exposure;
  }
  const passes = effects?.(scene, camera) ?? [];
  if (passes.length) renderer.setEffects(passes);
  renderer.domElement.setAttribute("aria-hidden", "true");
  container.appendChild(renderer.domElement);

  const controls = new OrbitControls(camera, renderer.domElement);
  controls.enableDamping = true;

  function resize() {
    const w = container.clientWidth;
    const h = container.clientHeight;
    if (!w || !h) return;
    camera.aspect = w / h;
    camera.updateProjectionMatrix();
    renderer.setSize(w, h);
    onResize?.(w, h);
  }
  const observer = new ResizeObserver(resize);
  observer.observe(container);

  let last = null;
  let rendering = false;
  const stats = measure ? createFrameStats() : null;
  // cu contorul, numărătoarea desenului o golește bucla, o dată pe cadru (altfel o golește fiecare
  // desen al cadrului: umbrele, scena, contururile)
  if (stats) renderer.info.autoReset = false;

  function frame(time) {
    const began = stats ? performance.now() : 0;
    if (stats) renderer.info.reset();
    const dt = last === null ? 0 : Math.min((time - last) / 1000, 0.05);
    last = time;
    onUpdate?.(dt);
    if (controls.enabled) controls.update(); // oprite: camera o mută altcineva (plimbarea)
    renderer.render(scene, camera);
    onFrame?.();
    stats?.record(time, performance.now() - began, renderer.info.render);
  }

  function setRendering(active) {
    if (rendering === active) return;
    rendering = active;
    last = null;
    stats?.reset();
    if (active) resize();
    renderer.setAnimationLoop(active ? frame : null);
  }

  setRendering(true);

  function dispose() {
    setRendering(false);
    observer.disconnect();
    controls.dispose();
    scene.traverse((object) => {
      object.geometry?.dispose();
      for (const material of [object.material ?? []].flat()) {
        material.map?.dispose();
        material.dispose();
      }
    });
    for (const pass of passes) pass.dispose();
    renderer.dispose();
    renderer.forceContextLoss();
    renderer.domElement.remove();
  }

  return {
    scene,
    camera,
    renderer,
    controls,
    setRendering,
    dispose,
    /** Ultima secundă de cadre (frame-stats.js), cu measure; altfel sau până la prima, null. */
    get stats() {
      return stats?.summary ?? null;
    },
  };
}
