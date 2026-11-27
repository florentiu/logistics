import * as THREE from "three";
import { createViewport } from "./viewport.js";
import { frame, zoom as zoomCamera } from "./framing.js";
import { createLandmarks } from "./landmarks.js";
import { createContainer } from "./cargo/container.js";
import { createTrailer } from "./cargo/trailer.js";
import { createGoods } from "./cargo/goods.js";
import { createKit, owned, release } from "./warehouse/core/kit.js";
import { BACKGROUND_LINEAR, COLORS, EXPOSURE } from "./warehouse/core/palette.js";
import { createSurfaces } from "./warehouse/core/surfaces.js";
import { createEffects } from "./warehouse/render/effects.js";
import { createEnvironment } from "./warehouse/render/environment.js";
import { QUALITY, deviceQuality } from "./warehouse/render/quality.js";

// Vederea 3D a unei simulări de încărcare (pages/load-plans.js): containerul sau semiremorca
// (three/cargo), marfa așezată (cargo/goods.js) și centrul ei de greutate, pe un platou de beton.
// Se desenează ca depozitul cu stratul „Texturi” (warehouse/core/surfaces.js): vopsea, lemn,
// carton, aluminiu, cu reflexiile mediului și umbra de contact (render/effects.js). Peretele lateral
// dinspre cameră și acoperișul se ascund, ca să se vadă marfa (setClosed(true) le arată).
//
// Vederea doar desenează și spune ce face mouse-ul: alegerea unei bucăți (onSelect), tragerea ei
// (onDrag, cu colțul unde ar ajunge, în mm, în axele din app/packing.js) și lăsarea ei (onDrop).
// Regulile și lipirea le aplică pagina, care desenează apoi poziția cu updateBox.

const MM = 0.001;
const DRAG_FROM = 4; // de la câți pixeli de mișcare un clic devine tragere

const directions = {
  overview: new THREE.Vector3(0.7, 0.5, 0.95).normalize(),
  top: new THREE.Vector3(0, 1, 0.012).normalize(),
  side: new THREE.Vector3(0, 0.2, 1).normalize(),
  doors: new THREE.Vector3(-0.95, 0.35, 0.4).normalize(),
};

/**
 * @param {HTMLElement} container elementul scenei (cu <span data-landmark="front|doors">)
 * @param {{ onSelect(index: number | null): void, onDrag(index: number, corner: { x: number, z: number }): void, onDrop(index: number): void }} events
 */
export function createPlanView(container, { onSelect, onDrag, onDrop }) {
  const look = QUALITY[deviceQuality()] ?? QUALITY.high;
  const landmarks = createLandmarks(container, ["front", "doors"]);
  let width = 0;
  let height = 0;
  let body = null; // containerul sau semiremorca
  let closed = false;
  let perspective = "overview";
  let size = { L: 0, W: 0 }; // interiorul, în m
  const viewport = createViewport(container, {
    background: new THREE.Color().setRGB(...BACKGROUND_LINEAR),
    fov: 36,
    exposure: EXPOSURE,
    pixelRatio: look.pixelRatio,
    effects: (scene, camera) => {
      const effects = createEffects(scene, camera, look);
      effects.edges.enabled = false; // cu texturile, fără contururile desenului CAD (ca în depozit)
      return effects.passes;
    },
    powerPreference: "high-performance",
    onResize(w, h) {
      width = w;
      height = h;
      if (body) setPerspective(perspective);
    },
    onUpdate: () => cutaway(),
    onFrame: () => landmarks.update(camera, width, height),
  });
  const { scene, camera, renderer, controls } = viewport;
  controls.dampingFactor = 0.08;

  const surfaces = createSurfaces({ anisotropy: Math.min(8, renderer.capabilities.getMaxAnisotropy()) });
  surfaces.setTextured(true);
  const environment = createEnvironment(renderer);
  scene.environment = environment.texture;
  scene.environmentIntensity = 0.45;

  // lumina de afară, ca la depozit: soarele cu umbre și o lumină rece din partea opusă
  const sun = new THREE.DirectionalLight(0xffffff, 1.6);
  sun.castShadow = true;
  sun.shadow.mapSize.setScalar(look.shadowMap);
  sun.shadow.bias = -0.0006;
  sun.position.set(-9, 18, 12);
  Object.assign(sun.shadow.camera, { left: -13, right: 13, top: 9, bottom: -9, near: 1, far: 60 });
  const fill = new THREE.DirectionalLight(0xe0f2fe, 0.4);
  fill.position.set(10, 8, -12);
  scene.add(sun, fill);

  let kit = createKit(surfaces);
  const yard = createKit(surfaces); // platoul de beton: cât trăiește vederea
  scene.add(yard.mesh(yard.floorPlane(80, 80), yard.material(COLORS.ground, { surface: "concrete" }), { castShadow: false }));

  const hold = new THREE.Group(); // containerul sau semiremorca
  const cargo = new THREE.Group(); // marfa, cu podeaua la y = 0
  const marks = new THREE.Group(); // banda bună pentru centrul de greutate și semnul lui
  scene.add(hold, cargo, marks);
  const goods = createGoods(surfaces);
  cargo.add(goods.group);

  let boxes = [];
  let colorOf = () => COLORS.unassigned;
  const selection = new THREE.LineSegments(new THREE.EdgesGeometry(new THREE.BoxGeometry(1, 1, 1)), new THREE.LineBasicMaterial({ color: COLORS.selection, depthTest: false }));
  selection.renderOrder = 10;
  selection.visible = false;
  const refused = new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), new THREE.MeshBasicMaterial({ color: COLORS.red, transparent: true, opacity: 0.35, depthWrite: false }));
  refused.visible = false;
  cargo.add(selection, refused);
  let selected = null;

  /** Desenează spațiul ({ kind, body, length, width, height } în mm) și potrivește camera. */
  function setSpace(space) {
    for (const child of [...hold.children]) release(child);
    kit.dispose();
    kit = createKit(surfaces);
    size = { L: space.length * MM, W: space.width * MM };
    const interior = { body: space.body, length: size.L, width: size.W, height: space.height * MM };
    body = space.kind === "truck" ? createTrailer(kit, interior) : createContainer(kit, interior);
    hold.add(body.group);
    cargo.position.y = body.floor;
    marks.position.y = body.floor;
    landmarks.place("front", body.front, body.height + 0.25, 0);
    landmarks.place("doors", body.rear, body.height + 0.25, 0);
    cutaway(true);
    setPerspective(perspective);
  }

  // peretele dinspre cameră (și acoperișul) ascuns, cât nu e cerut închis
  let shownSide;
  function cutaway(force = false) {
    if (!body) return;
    const side = closed ? null : camera.position.z >= 0 ? 1 : -1;
    if (side === shownSide && !force) return;
    shownSide = side;
    body.setCutaway(side);
  }

  /** Închis (true): pereții și acoperișul se văd toți, ca la un container adevărat. */
  function setClosed(value) {
    closed = value;
    cutaway(true);
  }

  /** Desenează marfa așezată ({ x, y, z, l, w, h, item } în mm), fiecare bucată cu culoarea mărfii ei. */
  function setBoxes(placed, color) {
    boxes = [...placed]; // copia vederii: pagina hotărăște ce rămâne după o tragere
    colorOf = color;
    goods.set(boxes, colorOf, size);
    refused.visible = false;
    select(null);
  }

  // o cutie din scenă pe bucata dată (în mm, axele mărfii), mai mare cu `grow` mm de jur împrejur
  function fit(object, box, grow) {
    object.scale.set((box.l + 2 * grow) * MM, (box.h + 2 * grow) * MM, (box.w + 2 * grow) * MM);
    object.position.set(size.L / 2 - (box.x + box.l / 2) * MM, (box.y + box.h / 2) * MM, -size.W / 2 + (box.z + box.w / 2) * MM);
  }

  /** Bucata i desenată la altă poziție (în timpul tragerii), cu roșu peste ea dacă acolo nu are voie să stea. */
  function updateBox(i, box, allowed) {
    boxes[i] = box;
    goods.set(boxes, colorOf, size);
    refused.visible = !allowed;
    if (!allowed) fit(refused, box, 8);
    if (selected === i) fit(selection, box, 12);
  }

  /** Conturul de alegere în jurul bucății i (null: niciuna). */
  function select(i) {
    selected = i;
    selection.visible = i !== null && Boolean(boxes[i]);
    if (selection.visible) fit(selection, boxes[i], 12);
  }

  /**
   * Centrul de greutate (packing: { x, y, z } în mm, sau null) și, la container, banda bună din
   * mijloc (5% din lungime) și cea acceptată doar cu spreadere (10%). `level` dă culoarea semnului.
   */
  function setBalance(centre, { level, bands }) {
    for (const child of [...marks.children]) release(child);
    if (bands) {
      for (const [ratio, color, opacity] of [[0.1, COLORS.amber, 0.18], [0.05, COLORS.green, 0.3]]) {
        const band = new THREE.Mesh(
          new THREE.PlaneGeometry(size.L * ratio, size.W).rotateX(-Math.PI / 2),
          new THREE.MeshBasicMaterial({ color, transparent: true, opacity, depthWrite: false }),
        );
        band.position.y = 0.003 + ratio * 0.01;
        marks.add(owned(band));
      }
    }
    if (!centre) return;
    const color = { ok: COLORS.green, spreader: COLORS.amber, off: COLORS.red }[level] ?? COLORS.cyan;
    const [x, y, z] = [size.L / 2 - centre.x * MM, centre.y * MM, -size.W / 2 + centre.z * MM];
    const mark = new THREE.Mesh(new THREE.SphereGeometry(0.09, 20, 14), new THREE.MeshBasicMaterial({ color, depthTest: false }));
    mark.position.set(x, y, z);
    mark.renderOrder = 11;
    const line = new THREE.Line(
      new THREE.BufferGeometry().setFromPoints([new THREE.Vector3(x, 0.01, z), new THREE.Vector3(x, y, z)]),
      new THREE.LineBasicMaterial({ color, depthTest: false }),
    );
    line.renderOrder = 11;
    marks.add(owned(mark), owned(line));
  }

  function setPerspective(angle) {
    perspective = angle;
    if (body) frame(camera, controls, body, directions[angle]);
  }

  // --- mouse-ul: alegerea și tragerea unei bucăți ---

  const raycaster = new THREE.Raycaster();
  const pointer = new THREE.Vector2();
  const plane = new THREE.Plane(new THREE.Vector3(0, 1, 0), 0);
  const hit = new THREE.Vector3();
  let gesture = null; // { index, from: { x, y }, grab: { dx, dz }, dragging }

  function ray(event) {
    const rect = renderer.domElement.getBoundingClientRect();
    pointer.set(((event.clientX - rect.left) / rect.width) * 2 - 1, -((event.clientY - rect.top) / rect.height) * 2 + 1);
    raycaster.setFromCamera(pointer, camera);
  }

  // punctul de pe planul tragerii, în axele mărfii (mm): x de la capăt spre uși, z pe lățime
  function onPlane() {
    if (!raycaster.ray.intersectPlane(plane, hit)) return null;
    return { x: (size.L / 2 - hit.x) * 1000, z: (hit.z + size.W / 2) * 1000 };
  }

  function down(event) {
    if (event.button !== 0 || !goods.hits) return;
    ray(event);
    const [first] = raycaster.intersectObject(goods.hits, false);
    if (!first) {
      gesture = { index: null, from: { x: event.clientX, y: event.clientY } };
      return;
    }
    // ținută de mână: camera nu se mai rotește până la ridicarea butonului
    controls.enabled = false;
    plane.constant = -first.point.y;
    const point = onPlane();
    const box = boxes[first.instanceId];
    gesture = { index: first.instanceId, from: { x: event.clientX, y: event.clientY }, grab: { dx: point.x - box.x, dz: point.z - box.z }, dragging: false };
    renderer.domElement.setPointerCapture(event.pointerId);
  }

  function move(event) {
    if (gesture?.index == null) return;
    if (!gesture.dragging && Math.hypot(event.clientX - gesture.from.x, event.clientY - gesture.from.y) < DRAG_FROM) return;
    if (!gesture.dragging) {
      gesture.dragging = true;
      onSelect(gesture.index);
    }
    ray(event);
    const point = onPlane();
    if (point) onDrag(gesture.index, { x: Math.round(point.x - gesture.grab.dx), z: Math.round(point.z - gesture.grab.dz) });
  }

  function up(event) {
    if (!gesture) return;
    const { index, from, dragging } = gesture;
    gesture = null;
    controls.enabled = true;
    if (dragging) onDrop(index);
    else if (Math.hypot(event.clientX - from.x, event.clientY - from.y) < DRAG_FROM) onSelect(index);
  }

  // înaintea controalelor camerei (faza de captură), ca să le poată opri când se ține o bucată
  container.addEventListener("pointerdown", down, { capture: true });
  renderer.domElement.addEventListener("pointermove", move);
  renderer.domElement.addEventListener("pointerup", up);
  renderer.domElement.addEventListener("pointercancel", up);

  function dispose() {
    container.removeEventListener("pointerdown", down, { capture: true });
    landmarks.hide();
    goods.dispose();
    for (const child of [...hold.children, ...marks.children]) release(child);
    kit.dispose();
    yard.dispose();
    scene.environment = null;
    environment.dispose();
    surfaces.dispose();
    viewport.dispose();
  }

  return {
    setSpace,
    setBoxes,
    updateBox,
    select,
    setBalance,
    setClosed,
    setPerspective,
    zoom: (factor) => zoomCamera(camera, controls, factor),
    dispose,
  };
}
