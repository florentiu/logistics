import * as THREE from "three";
import { createViewport } from "../viewport.js";
import { SHADOW_ONLY, createKit, owned, release } from "./core/kit.js";
import { BACKGROUND_LINEAR, COLORS, EXPOSURE, hexColor } from "./core/palette.js";
import { createSurfaces } from "./core/surfaces.js";
import { MM, layoutBounds, layoutSlots, normalizeLayout, piecesBounds, rackFrame, rackLength, rackToWorld, dockFrame } from "../../warehouse/layout.js";
import { createGround, createZones } from "./hall/floor.js";
import { createHallFloor, createHallStructure } from "./hall/hall.js";
import { createHallShell } from "./hall/shell.js";
import { createRack } from "./racks/rack.js";
import { TRUCK_OFFSET, createDock } from "./hall/dock.js";
import { createTruck } from "./equipment/truck.js";
import { equipmentFactory } from "./equipment/registry.js";
import { createStockLayer } from "./stock/stock.js";
import { cameraPresets, createCameraRig } from "./navigation/camera.js";
import { createWalk } from "./navigation/walk.js";
import { createWalkLabels } from "./navigation/walk-labels.js";
import { createPointers, pointerSpots } from "./stock/pointers.js";
import { createFly } from "./navigation/fly.js";
import { createGoodsHighlight, goodsOnRay } from "./stock/highlight.js";
import { createGhosts } from "./stock/ghosts.js";
import { createEffects } from "./render/effects.js";
import { createEnvironment } from "./render/environment.js";
import { QUALITY, deviceQuality } from "./render/quality.js";

// Scena unui depozit, din configurația lui (layout.js): hala, zonele, rafturile, rampele și
// echipamentele, cu stocul pe locații deasupra. Pagina îi dă documentul (setLayout), stocul
// (setStock) și ascultă ce se alege cu un clic (onSelect: o locație, un rând, din plăcuța lui de
// sus, un echipament sau nimic). Locația aleasă e scoasă în evidență (select); rândul ales e adus
// în față, cu celelalte rafturi aproape transparente (selectRack).
// Se desenează doar ce s-a schimbat (viewport.js, onDemand): fiecare funcție de aici care schimbă
// scena cere un cadru nou (viewport.invalidate), iar camera mișcată și piesele care se schimbă
// singure (redraw.js) sunt prinse de buclă.
// Implicit e un desen CAD; stratul „textures” (setLayers) îl face realist: fiecare piesă cu
// suprafața ei (core/surfaces.js), reflexiile mediului în locul cerului și fără contururi. Fără
// ceață: depozitul se vede întreg de oricât de departe.
//
// const view = createWarehouseView(element, { onSelect: (hit) => … });
// view.setLayout(layout);
// view.setStock({ occupied: [{ code: "A-01-1", color: 0x2563eb }], blocked: ["B-04-2"] });
// view.select("A-01-1", { focus: true });
// view.selectRack("rack-A");
// page.cleanup(() => view.dispose());

const _matrix = new THREE.Matrix4();
const _size = new THREE.Vector3();
const _color = new THREE.Color();
const _up = new THREE.Vector3(0, 1, 0);

/** Un contur de cutie (selecția, hover), desenat peste tot (fără test de adâncime). */
function outlineBox(color, opacity = 1) {
  const box = new THREE.LineSegments(
    new THREE.EdgesGeometry(new THREE.BoxGeometry(1, 1, 1)),
    new THREE.LineBasicMaterial({ color, depthTest: false, transparent: opacity < 1, opacity }),
  );
  box.renderOrder = 10;
  box.visible = false;
  box.matrixAutoUpdate = false;
  return box;
}

/** Așază conturul pe o locație: ce e în ea (cutia, coletele, paleții), cu puțin loc în jur. */
function wrapSlot(outline, slot) {
  const { x, z, w, h, d } = piecesBounds(slot);
  outline.matrix
    .makeRotationAxis(_up, slot.angle)
    .setPosition(slot.x, slot.y, slot.z)
    .multiply(_matrix.makeTranslation(x, h / 2, z))
    .multiply(_matrix.makeScale(w + 0.22, h + 0.22, d + 0.24));
  outline.visible = true;
}

/**
 * @param {HTMLElement} container
 * @param {{ onSelect?: (hit: object | null) => void, onHover?: (hit: object | null) => void, keyboard?: boolean, quality?: "high" | "low", grid?: boolean, measure?: boolean }} [options]
 *        keyboard: camera se mută și din tastatură, peste depozit (fly.js; nu în editor, unde
 *        săgețile mută rafturile); quality: cât de bine se desenează (render/quality.js),
 *        implicit după dispozitiv (pe tablete, „low”); grid: caroiajul de 1 m pe teren, doar în
 *        editor (acolo se așază lucrurile pe hală); measure: contorul de cadre (stats, viewport.js)
 */
export function createWarehouseView(container, { onSelect, onHover, keyboard = false, quality = deviceQuality(), grid = false, measure = false } = {}) {
  const level = QUALITY[quality] ? quality : "high";
  const look = QUALITY[level];
  let layout = null;
  let presets = null;
  let slots = [];
  let byCode = new Map();
  let root = new THREE.Group();
  let parts = null;
  let stockState = { occupied: [], blocked: [] };
  let filter = null;
  let selected = null; // codul locației alese
  let chosenRack = null; // id-ul rândului ales (în față, celelalte aproape transparente)
  let fitted = false;
  const layers = { structure: true, labels: true, textures: false, heat: false };
  const tickers = new Set();
  let rig = null;
  let outlines = null; // contururile CAD (render/edges.js), oprite cu texturile

  const viewport = createViewport(container, {
    background: new THREE.Color().setRGB(...BACKGROUND_LINEAR),
    fov: 36,
    far: 240,
    exposure: EXPOSURE,
    pixelRatio: look.pixelRatio,
    effects: (scene, camera) => {
      const effects = createEffects(scene, camera, look);
      outlines = effects.edges;
      return effects.passes;
    },
    powerPreference: "high-performance",
    onDemand: true,
    measure,
    onResize() {
      if (layout) presets = cameraPresets(layout, viewport.camera);
    },
    onUpdate(dt) {
      if (walk?.active) {
        walk.update(dt);
        const at = walk.state; // null dacă plimbarea tocmai s-a încheiat (rotița, spre ansamblu)
        if (at) walkLabels.update(slots, at.x, at.z, layers.labels);
      } else {
        if (fly?.update(dt)) rig.stop(); // tastele opresc o mutare în curs sau urmărirea
        rig?.update(dt);
      }
      // marfa fiecărui rând, cu detaliul cât se vede pe ecran din locul camerei
      stock.update(camera, renderer.domElement.height);
      pointers.update(dt, camera);
      chosenGoods.update(dt);
      if (walk && walk.active !== eyeLevel) atEyeLevel(walk.active);
      const inside = Boolean(walk?.active) && layers.structure;
      if (inside !== indoors) goIndoors(inside);
      for (const tick of tickers) tick(dt);
    },
  });
  const { scene, camera, controls, renderer } = viewport;
  // texturile trăiesc cât scena; trusa (refăcută la fiecare document) le atașează materialele ei
  const surfaces = createSurfaces({ anisotropy: Math.min(8, renderer.capabilities.getMaxAnisotropy()), onChange: () => {
    refreshGhosts();
    viewport.invalidate(); // o textură s-a încărcat
  } });
  const environment = createEnvironment(renderer);
  let kit = createKit(surfaces);
  rig = createCameraRig(viewport);
  // plimbarea la ochii unui om (walk.js); Esc o oprește, iar pagina află prin onWalkExit
  let onWalkExit = null;
  const walk = createWalk({ camera, controls, element: renderer.domElement, onExit: () => onWalkExit?.() });
  // zborul peste depozit, din tastatură (WASD, săgețile, Q/E, R/F), cât nu e plimbare
  const fly = keyboard ? createFly({ camera, controls, enabled: () => !walk.active && controls.enabled }) : null;
  // în plimbare, etichetele la nivelul omului: codurile locațiilor din jur, pe grinzi, și plăcuțele
  // rândurilor coborâte la ochi (sus, pe capătul raftului, nu se văd din culoar)
  const walkLabels = createWalkLabels();
  scene.add(walkLabels.group);
  const SIGN_AT_EYE = 1.95; // m: plăcuța rândului, puțin peste ochi
  let eyeLevel = false;

  /** Stratul „Texturi”: suprafețele reale, reflexiile mediului, fără contururi. */
  function updateTextures() {
    viewport.invalidate();
    const on = layers.textures;
    surfaces.setTextured(on);
    scene.environment = on ? environment.texture : null;
    if (outlines) outlines.enabled = !on;
    aimLights();
    parts?.zones.setTextured(on);
  }

  function atEyeLevel(on) {
    viewport.invalidate();
    eyeLevel = on;
    if (!on) walkLabels.clear();
    // în plimbare rafturile sunt toate pline (ca în realitate); după ea, iar rândul ales în față
    focusOn(on ? null : chosenRack);
    for (const group of parts?.racks.values() ?? []) {
      for (const sign of group.userData.labels?.children ?? []) {
        sign.userData.top ??= sign.position.y;
        sign.position.y = on ? Math.min(sign.userData.top, SIGN_AT_EYE) : sign.userData.top;
      }
    }
  }
  controls.dampingFactor = 0.06;
  controls.maxPolarAngle = Math.PI / 2 - 0.02;
  // mutatul cu mouse-ul (clic dreapta, sau Ctrl/Shift + trage) pe podea, nu în planul ecranului:
  // punctul privit rămâne la aceeași înălțime, oricât de aproape ar fi camera
  controls.screenSpacePanning = false;

  // lumina de studio: cerul, soarele cu umbre și o lumină rece din partea opusă. În plimbare, hala e
  // închisă (pereți, acoperiș, lămpi: hall/shell.js) și lumina e a lămpilor: albă, de sus, cu
  // umbrele drept sub rafturi, iar podeaua de beton o întoarce, gri.
  const sky = new THREE.HemisphereLight(0xffffff, 0xdbeafe, 1.08);
  const sun = new THREE.DirectionalLight(0xffffff, 0.9);
  sun.castShadow = true;
  sun.shadow.bias = -0.0006;
  sun.shadow.camera.layers.enable(SHADOW_ONLY); // și piesele care doar fac umbră (paleții, stock.js)
  const fill = new THREE.DirectionalLight(0xe0f2fe, 0.35);
  scene.add(sky, sun, sun.target, fill, fill.target, root);
  // environment: cât luminează mediul (render/environment.js) cu texturile, în locul cerului
  const LIGHTS = {
    outdoors: { sky: 0xffffff, ground: 0xdbeafe, skyIntensity: 1.08, sun: new THREE.Vector3(-15, 36, 25).normalize(), sunIntensity: 0.9, fill: 0.35, environment: 0.4 },
    indoors: { sky: 0xfff8ef, ground: 0xc9ced6, skyIntensity: 2.1, sun: new THREE.Vector3(-0.22, 1, 0.16).normalize(), sunIntensity: 1.1, fill: 0.25, environment: 0.6 },
  };
  let indoors = false;
  const lit = { cx: 0, cz: 0, radius: 10 };

  /** Lumina după loc: afară (ansamblul) sau înăuntru (plimbarea); cu texturile, mediul în locul cerului. */
  function aimLights() {
    const look = indoors ? LIGHTS.indoors : LIGHTS.outdoors;
    sky.color.set(look.sky);
    sky.groundColor.set(look.ground);
    sky.intensity = layers.textures ? 0 : look.skyIntensity;
    scene.environmentIntensity = look.environment;
    sun.intensity = look.sunIntensity;
    fill.intensity = look.fill;
    sun.position.set(lit.cx, 0, lit.cz).addScaledVector(look.sun, lit.radius * 1.7);
  }

  function goIndoors(on) {
    viewport.invalidate();
    indoors = on;
    if (parts?.shell) parts.shell.visible = on;
    aimLights();
  }

  const stock = createStockLayer(surfaces);
  const selection = outlineBox(COLORS.selection);
  const hover = outlineBox(COLORS.hover, 0.85);
  scene.add(stock.group, selection, hover);

  // marfa de sub mouse și cea a locației alese, scoase în evidență (highlight.js); pe o locație
  // goală, conturul ei (hover, selection)
  const hoverGoods = createGoodsHighlight({ color: COLORS.hover, opacity: 0.26 });
  const chosenGoods = createGoodsHighlight({ color: COLORS.selection, opacity: 0.26, pulse: 0.3, edges: false });
  scene.add(hoverGoods.group, chosenGoods.group);
  let fills = new Map(); // cod → ocuparea (1 = plină; null: nu se știe), doar locațiile cu marfă
  let hovered = null;

  // cu o locație aleasă, celelalte rafturi (și marfa lor) aproape transparente: nu mai încurcă
  // vederea (ghosts.js); nu și în plimbare
  const ghosts = createGhosts();
  let focused = null; // id-ul raftului din față, sau null

  function focusOn(rackId) {
    const next = walk?.active ? null : rackId ?? null;
    if (next === focused || !parts) return;
    focused = next;
    fadeOthers();
    renderStock();
  }

  /** Rafturile din spatele celui din față, estompate (cu materialele lor de acum). */
  function fadeOthers() {
    ghosts.restore();
    if (focused) ghosts.fade([...parts.racks].filter(([id]) => id !== focused).map(([, group]) => group));
  }

  /** Materialele s-au schimbat (texturile): fantomele lor se refac. */
  function refreshGhosts() {
    if (focused && parts) fadeOthers();
  }

  // săgețile roșii deasupra rafturilor cu ce s-a căutat (pointers.js)
  const pointers = createPointers();
  scene.add(pointers.mesh);
  let pointed = [];

  function placePointers() {
    viewport.invalidate();
    if (layout) pointers.set(pointerSpots(layout, byCode, pointed));
  }

  // locațiile, ca volume invizibile: ținta clicurilor (instanceId = indexul din slots)
  let targets = null;
  const targetMaterial = new THREE.MeshBasicMaterial({ visible: false });

  function fitLights(bounds) {
    const cx = (bounds.minX + bounds.maxX) / 2;
    const cz = (bounds.minZ + bounds.maxZ) / 2;
    const radius = Math.max(10, Math.hypot(bounds.maxX - bounds.minX, bounds.maxZ - bounds.minZ) / 2);
    Object.assign(lit, { cx, cz, radius });
    sun.target.position.set(cx, 0, cz);
    aimLights();
    const shadow = sun.shadow.camera;
    const reach = radius * 1.25;
    Object.assign(shadow, { left: -reach, right: reach, top: reach, bottom: -reach, near: 1, far: radius * 4 });
    shadow.updateProjectionMatrix();
    const size = (radius > 60 ? 2 : 1) * look.shadowMap;
    if (sun.shadow.mapSize.x !== size) {
      sun.shadow.mapSize.set(size, size);
      sun.shadow.map?.dispose();
      sun.shadow.map = null;
    }
    fill.target.position.set(cx, 0, cz);
    fill.position.set(cx, 0, cz).addScaledVector(new THREE.Vector3(22, 16, -22).normalize(), radius * 1.7);

    camera.far = radius * 9;
    camera.updateProjectionMatrix();
    controls.minDistance = 3;
    controls.maxDistance = radius * 2.75;
  }

  function buildTargets() {
    if (targets) {
      targets.removeFromParent();
      targets.geometry.dispose();
      targets.dispose();
    }
    targets = new THREE.InstancedMesh(new THREE.BoxGeometry(1, 1, 1), targetMaterial, Math.max(1, slots.length));
    targets.count = slots.length;
    slots.forEach((slot, i) => {
      targets.setMatrixAt(i, _matrix
        .makeRotationAxis(_up, slot.angle)
        .setPosition(slot.x, slot.y + slot.clearance / 2, slot.z)
        .multiply(new THREE.Matrix4().makeScale(Math.max(0.1, slot.width - 0.1), Math.max(0.1, slot.clearance - 0.05), slot.depth)));
    });
    targets.instanceMatrix.needsUpdate = true;
    targets.computeBoundingSphere();
    targets.computeBoundingBox();
    scene.add(targets);
  }

  function buildHeat() {
    if (parts.heat) release(parts.heat);
    parts.heat = new THREE.Group();
    parts.heat.visible = layers.heat;
    root.add(parts.heat);
  }

  /** Construiește scena din document. Camera rămâne unde e, în afară de prima dată (sau cu fit). */
  function setLayout(document, { fit = !fitted } = {}) {
    viewport.invalidate();
    if (walk.active) walk.stop(); // alt depozit: plimbarea începe din nou
    if (eyeLevel) atEyeLevel(false);
    layout = normalizeLayout(document);
    ghosts.dispose(); // fantomele sunt ale materialelor vechi
    focused = null;
    if (parts) {
      release(root);
      kit.dispose();
      kit = createKit(surfaces);
      root = new THREE.Group();
      scene.add(root);
    }
    const bounds = layoutBounds(layout);
    const zones = createZones(kit, layout.zones);
    parts = { racks: new Map(), docks: new Map(), equipment: new Map(), labels: [], zones };

    root.add(createGround(bounds, { grid }));
    root.add(createHallFloor(kit, layout.building));
    parts.structure = createHallStructure(kit, layout.building);
    parts.structure.visible = layers.structure;
    root.add(parts.structure);
    parts.shell = createHallShell(kit, layout);
    parts.shell.visible = indoors;
    root.add(parts.shell);

    root.add(zones.group);
    parts.labels.push(zones.labels);
    updateTextures();

    for (const rack of layout.racks) {
      const group = createRack(kit, rack);
      parts.racks.set(rack.id, group);
      parts.labels.push(group.userData.labels);
      root.add(group);
    }

    for (const dock of layout.docks) {
      const group = createDock(kit, dock, layout.building);
      parts.labels.push(group.userData.labels);
      root.add(group);
      parts.docks.set(dock.id, { dock, group, truck: null });
    }

    for (const item of layout.equipment) {
      const factory = equipmentFactory(item.kind);
      if (!factory) continue; // un fel pe care scena nu-l știe (din altă versiune): sărit
      const piece = factory(kit, item);
      piece.group.position.set(item.x * MM, 0, item.z * MM);
      piece.group.rotation.y = ((item.rotation ?? 0) * Math.PI) / 180;
      if (piece.entity) piece.entity.id = item.id;
      parts.equipment.set(item.id, piece);
      root.add(piece.group);
    }

    for (const group of parts.labels) group.visible = layers.labels;
    buildHeat();

    ({ slots, byCode } = layoutSlots(layout));
    buildTargets();
    renderStock();
    if (selected && !byCode.has(selected)) select(null);
    selectRack(chosenRack); // altă configurație: rândul, dacă mai e, din nou în față
    placePointers();

    fitLights(bounds);
    // zborul: punctul privit rămâne deasupra halei (cu o margine), nu pleacă spre camioane
    fly?.setBounds({ minX: -2, minZ: -2, maxX: layout.building.length * MM + 2, maxZ: layout.building.width * MM + 2 });
    presets = cameraPresets(layout, camera);
    if (fit) {
      rig.moveTo(presets.overview, { instant: true });
      fitted = true;
    }
  }

  function renderStock() {
    viewport.invalidate();
    const occupied = [];
    for (const { code, color, fill = null } of stockState.occupied) {
      const slot = byCode.get(code);
      if (slot) occupied.push({ slot, color: hexColor(color), fill });
    }
    const blocked = stockState.blocked.map((code) => byCode.get(code)).filter(Boolean);
    // raftul din față: doar marfa lui rămâne plină; altfel, căutarea
    const front = focused ? new Set(slots.filter((slot) => slot.rack === focused).map((slot) => slot.code)) : null;
    stock.set(occupied, blocked, front ?? filter);
    fills = new Map(occupied.map(({ slot, fill }) => [slot.code, fill]));
    // marfa s-a schimbat: și evidențierile
    if (selected) select(selected);
    hoverOn(hovered ? byCode.get(hovered) : null);
  }

  /** Sub mouse: marfa locației, dacă are; altfel conturul ei. Locația aleasă e deja în evidență. */
  function hoverOn(slot) {
    // mouse-ul peste aceeași locație nu schimbă nimic; cine schimbă marfa sau alegerea cere singur
    if ((slot?.code ?? null) !== hovered) viewport.invalidate();
    hovered = slot?.code ?? null;
    const other = slot && slot.code !== selected;
    if (other && fills.has(slot.code)) {
      hoverGoods.show(slot, fills.get(slot.code));
      hover.visible = false;
    } else {
      hoverGoods.hide();
      if (other) wrapSlot(hover, slot);
      else hover.visible = false;
    }
  }

  /**
   * Stocul pe locații: cele ocupate (cu culoarea clasei de marfă, „#2563eb” sau număr, și, dacă se
   * știe, ocuparea: fill, 1 = plină) și cele blocate.
   * Codurile care nu sunt în configurație se întorc (locații fără loc pe plan).
   */
  function setStock({ occupied = [], blocked = [] }) {
    stockState = { occupied, blocked };
    renderStock();
    if (layers.heat) showOccupancy();
    return [...new Set([...occupied.map((o) => o.code), ...blocked])].filter((code) => !byCode.has(code));
  }

  /** Doar locațiile date rămân pline (căutarea); null = toate. */
  function setFilter(codes) {
    filter = codes ? new Set(codes) : null;
    renderStock();
  }

  /**
   * Harta de căldură pe rânduri: o valoare 0…1 pe raft (id), de la albastru (rece) la roșu. Un singur
   * obiect (instanțe), cu culoarea fiecărui raft: un apel de desenare, oricâte rafturi ar fi.
   */
  function setHeat(values) {
    viewport.invalidate();
    buildHeat();
    const racks = values ? layout.racks.filter((rack) => values.has(rack.id)) : [];
    if (racks.length === 0) return;
    const boxes = owned(new THREE.InstancedMesh(
      new THREE.BoxGeometry(1, 1, 1),
      new THREE.MeshBasicMaterial({ transparent: true, opacity: 0.34, depthWrite: false }),
      racks.length,
    ));
    racks.forEach((rack, i) => {
      const frame = rackFrame(rack);
      const height = rack.height * MM;
      _size.set(rackLength(rack) * MM + 0.15, height + 0.08, rack.depth * MM + 0.14);
      boxes.setMatrixAt(i, _matrix.makeRotationY(frame.angle).scale(_size).setPosition(frame.x, height / 2, frame.z));
      const heat = THREE.MathUtils.clamp(values.get(rack.id), 0, 1);
      boxes.setColorAt(i, _color.setHSL((1 - heat) * 0.55, 0.85, 0.5));
    });
    boxes.computeBoundingSphere();
    parts.heat.add(boxes);
  }

  /**
   * O hartă de căldură a paginii (de exemplu activitatea pe rânduri), în locul celei de ocupare:
   * valorile 0…1 pe raft (id); null o ascunde.
   */
  function showHeat(values) {
    layers.heat = false;
    setHeat(values);
    if (parts) parts.heat.visible = Boolean(values);
  }

  /** Căldura după ocupare: cât din locațiile fiecărui rând e plin. */
  function showOccupancy() {
    const total = new Map();
    const full = new Map();
    const occupied = new Set(stockState.occupied.map((o) => o.code));
    for (const slot of slots) {
      total.set(slot.rack, (total.get(slot.rack) ?? 0) + 1);
      if (occupied.has(slot.code)) full.set(slot.rack, (full.get(slot.rack) ?? 0) + 1);
    }
    setHeat(new Map([...total].map(([rack, n]) => [rack, (full.get(rack) ?? 0) / n])));
  }

  function setLayers(changes) {
    viewport.invalidate();
    Object.assign(layers, changes);
    if (!parts) return;
    parts.structure.visible = layers.structure;
    for (const group of parts.labels) group.visible = layers.labels;
    if ("textures" in changes) updateTextures();
    if ("heat" in changes) {
      if (layers.heat) showOccupancy();
      parts.heat.visible = layers.heat;
    }
  }

  function select(code, { focus = false } = {}) {
    viewport.invalidate();
    const slot = code ? byCode.get(code) : null;
    selected = slot ? code : null;
    if (!slot) {
      selection.visible = false;
      chosenGoods.hide();
      hoverOn(hovered ? byCode.get(hovered) : null);
      return;
    }
    // cu marfă: doar marfa ei, care pulsează; goală: conturul locației (unde ar sta marfa)
    if (fills.has(slot.code)) {
      selection.visible = false;
      chosenGoods.show(slot, fills.get(slot.code));
    } else {
      wrapSlot(selection, slot);
      chosenGoods.hide();
    }
    hoverOn(hovered ? byCode.get(hovered) : null); // cea de sub mouse poate fi chiar ea, sau cea aleasă înainte
    if (focus) rig.focus(new THREE.Vector3(slot.x, slot.y + 0.4, slot.z));
  }

  /** Rândul ales (id), în față: celelalte rafturi, cu marfa lor, aproape transparente; null = niciunul. */
  function selectRack(id) {
    chosenRack = id && parts?.racks.has(id) ? id : null;
    focusOn(chosenRack);
  }

  /** Unghiul camerei: overview, top, racks, dock (lin, sau pe loc cu instant). */
  /**
   * Un camion tras la rampă (de la Sosiri sau Încărcare: cel care e acolo acum), sau niciunul
   * (null). Opțiunile sunt ale camionului (gantry: podul rulant). Întoarce camionul, pentru uși și roți.
   */
  function showTruck(dockId, options = {}) {
    viewport.invalidate();
    const place = parts?.docks.get(dockId);
    if (!place) return null;
    if (place.truck) {
      release(place.truck.group);
      place.truck = null;
    }
    if (options === null) return null;
    const truck = createTruck(kit, options);
    const frame = dockFrame(place.dock, layout.building);
    const at = rackToWorld(frame, TRUCK_OFFSET, 0);
    truck.group.position.set(at.x, 0, at.z);
    truck.group.rotation.y = frame.angle;
    truck.entity.dock = dockId;
    root.add(truck.group);
    place.truck = truck;
    return truck;
  }

  function setPerspective(name, { instant = false } = {}) {
    if (walk.active) {
      walk.stop();
      onWalkExit?.();
    }
    const preset = presets?.[name];
    if (preset) rig.moveTo(preset, { instant });
  }

  // ---------- clic și hover ----------
  const raycaster = new THREE.Raycaster();
  const ndc = new THREE.Vector2();
  const down = new THREE.Vector2();

  function hitAt(event) {
    if (!layout) return null;
    const rect = renderer.domElement.getBoundingClientRect();
    ndc.set(((event.clientX - rect.left) / rect.width) * 2 - 1, -((event.clientY - rect.top) / rect.height) * 2 + 1);
    raycaster.setFromCamera(ndc, camera);
    // plăcuțele rândurilor (alegerea rândului) doar cât se văd: raza nu se uită la ce e ascuns
    const signs = layers.labels ? [...parts.racks.values()].map((group) => group.userData.labels) : [];
    const objects = [targets, ...signs, ...[...parts.equipment.values()].map((e) => e.group), ...[...parts.docks.values()].flatMap((d) => (d.truck ? [d.truck.group] : []))];
    const hits = raycaster.intersectObjects(objects, true).filter((hit) => !hit.object.isLine && !hit.object.isLineSegments);
    const owner = (object) => {
      while (object && !object.userData.entity) object = object.parent;
      return object;
    };
    // locațiile sunt volume nevăzute: una din fața plăcuței unui rând o acoperă doar cu marfa ei,
    // altfel prin ea se vede plăcuța, iar clicul e al ei
    const sign = hits.find((hit) => owner(hit.object)?.userData.entity.type === "rack");
    for (const hit of hits) {
      if (hit.object === targets && hit.instanceId !== undefined) {
        const slot = slots[hit.instanceId];
        const goods = fills.has(slot.code) ? goodsOnRay(slot, fills.get(slot.code), raycaster.ray) : null;
        if (sign && (goods === null || goods > sign.distance)) continue;
        return { type: "location", code: slot.code, slot };
      }
      const object = owner(hit.object);
      if (object) return { ...object.userData.entity, object };
    }
    return null;
  }

  const element = renderer.domElement;
  const onDown = (event) => down.set(event.clientX, event.clientY);
  const onUp = (event) => {
    if (Math.hypot(event.clientX - down.x, event.clientY - down.y) > 5) return; // a rotit camera
    const hit = hitAt(event);
    // pe o locație: doar ea; pe plăcuța unui rând: tot rândul, în față
    select(hit?.type === "location" ? hit.code : null);
    selectRack(hit?.type === "rack" ? hit.id : null);
    onSelect?.(hit);
  };
  let pending = null;
  const onMove = (event) => {
    if (event.pointerType !== "mouse" || event.buttons) return;
    if (pending) return;
    pending = requestAnimationFrame(() => {
      pending = null;
      const hit = hitAt(event);
      hoverOn(hit?.type === "location" ? hit.slot : null);
      element.style.cursor = hit ? "pointer" : "";
      onHover?.(hit);
    });
  };
  const onLeave = () => {
    hoverOn(null);
    element.style.cursor = "";
  };
  element.addEventListener("pointerdown", onDown);
  element.addEventListener("pointerup", onUp);
  element.addEventListener("pointermove", onMove);
  element.addEventListener("pointerleave", onLeave);

  return {
    setRendering: viewport.setRendering,
    /** Cât de bine se desenează: „high” sau „low” (render/quality.js). */
    quality: level,
    /** Contorul de cadre, cu measure (viewport.js): ultima secundă, sau null. */
    get stats() {
      return viewport.stats;
    },
    /** S-a desenat ultimul cadru? (false în repaus: nimic nu s-a schimbat) */
    get drawing() {
      return viewport.drawing;
    },
    setLayout,
    setStock,
    setFilter,
    /** Săgeți roșii, plutind deasupra rafturilor locațiilor date (rezultatele căutării); null sau [] = niciuna. */
    point(codes) {
      pointed = codes ?? [];
      placePointers();
    },
    setHeat,
    showHeat,
    setLayers,
    select,
    selectRack,
    setPerspective,
    showTruck,
    /**
     * Plimbarea prin depozit, la ochii unui om (true pornește, false oprește). Pornește în fața
     * locației alese, privind spre ea, sau unde privește camera acum. onExit: la Esc.
     */
    walk(on, { onExit = null, state = null } = {}) {
      if (!layout) return;
      if (!on) {
        walk.stop();
        return;
      }
      onWalkExit = onExit;
      rig.stop();
      const slot = selected ? byCode.get(selected) : null;
      if (state) {
        walk.start(layout, { state });
      } else if (slot) {
        // în culoar, în fața locației: fața raftului e spre -z în sistemul lui
        const away = slot.depth / 2 + 1.6;
        walk.start(layout, { at: { x: slot.x - Math.sin(slot.angle) * away, z: slot.z - Math.cos(slot.angle) * away }, facing: { x: slot.x, z: slot.z } });
      } else {
        walk.start(layout);
      }
    },
    get walking() {
      return walk.active;
    },
    /** Unde e omul în plimbare (de dat înapoi lui walk(true, { state })); null fără plimbare. */
    walkState: () => walk.state,
    /** Un buton de mers de pe ecran (forward, back, left, right, turnLeft, turnRight, run), ținut sau lăsat. */
    walkPress: (action, on) => walk.press(action, on),
    /** Se apropie de o locație. */
    focus(code) {
      const slot = byCode.get(code);
      if (slot) rig.focus(new THREE.Vector3(slot.x, slot.y + 0.4, slot.z));
    },
    /** Unde e camera și unde privește (m), ca să fie pusă la loc după o reîncărcare a paginii. */
    cameraState() {
      return { position: camera.position.toArray(), target: controls.target.toArray() };
    },
    /** Pune camera unde era (cameraState()), pe loc. */
    restoreCamera(state) {
      if (!state) return;
      rig.moveTo({ position: new THREE.Vector3(...state.position), target: new THREE.Vector3(...state.target) }, { instant: true });
    },
    /** Sunt rampe (unghiul „dock” există)? */
    hasPerspective: (name) => Boolean(presets?.[name]),
    /** Urmărește un obiect (un AGV); null = oprește. offset: de unde e privit (m, față de el). */
    follow(object, options) {
      rig.follow(object, options);
    },
    get layout() {
      return layout;
    },
    get slots() {
      return slots;
    },
    /** Materialul cutiilor din stoc și al cutiei din simularea culegerii. */
    cartonMaterial: stock.cartonMaterial,
    /** Texturile scenei (core/surfaces.js): și piesele altora (simularea culegerii) le primesc. */
    surfaces,
    /** Un echipament din document, după id (cu animațiile lui). */
    equipment: (id) => parts?.equipment.get(id) ?? null,
    /** O rampă, după id: { dock, group, truck }. */
    dock: (id) => parts?.docks.get(id) ?? null,
    /** O funcție chemată la fiecare cadru, cu dt (s); întoarce funcția care o oprește. */
    onTick(tick) {
      tickers.add(tick);
      return () => tickers.delete(tick);
    },
    scene,
    camera,
    dispose() {
      if (pending) cancelAnimationFrame(pending);
      element.removeEventListener("pointerdown", onDown);
      element.removeEventListener("pointerup", onUp);
      element.removeEventListener("pointermove", onMove);
      element.removeEventListener("pointerleave", onLeave);
      walk.dispose();
      walkLabels.dispose();
      pointers.dispose();
      hoverGoods.dispose();
      chosenGoods.dispose();
      ghosts.dispose();
      fly?.dispose();
      tickers.clear();
      rig.dispose();
      stock.dispose();
      targets?.geometry.dispose();
      targets?.dispose();
      targetMaterial.dispose();
      kit.dispose();
      scene.environment = null;
      environment.dispose();
      surfaces.dispose();
      viewport.dispose();
    },
  };
}
