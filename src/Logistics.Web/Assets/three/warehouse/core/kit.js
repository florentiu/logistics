import * as THREE from "three";
import { mergeGeometries } from "three/addons/utils/BufferGeometryUtils.js";
import { surfaceMaterial } from "./surfaces.js";

// Trusa unei scene de depozit: geometriile și materialele, refolosite între piese
// (o singură cutie 0,09 × 5 × 0,09 pentru toți stâlpii, un singur material albastru). Conturul CAD
// al pieselor îl desenează placa video (render/edges.js); materialul spune doar cât de tare e
// (userData.edges). Un material poate fi dintr-o suprafață reală (surfaces.js: vopsea, beton,
// cauciuc…): cu stratul „Texturi” pornit, primește texturile ei. Fiecare scenă are trusa ei;
// dispose() eliberează tot ce a făcut trusa.

/** Conturul șters: structura halei, șipcile benzii, ce trebuie să rămână în fundal. */
export const SOFT_EDGES = 0.3;

/**
 * Stratul (layers) pieselor care doar fac umbră: le vede camera umbrei soarelui (view.js), nu și
 * camera scenei, deci nu se desenează, nu au contur și nu primesc clicuri.
 */
export const SHADOW_ONLY = 1;

/**
 * Ce e pe jos, de jos în sus (renderOrder): terenul, umbrele de pe el, placa halei, umplutura zonelor, urmele de roți,
 * marcajele (marginile zonelor, locurile de la sol, liniile rampelor) și plăcuțele cu nume. Sunt în
 * același plan, iar câțiva milimetri de înălțime nu le-ar despărți: de la câteva zeci de metri,
 * placa video nu-i mai deosebește și două marcaje suprapuse „se bat” pixel cu pixel. Așa că se
 * desenează în ordinea asta, primele, fără să se compare între ele după adâncime (floorLayer); tot
 * ce stă deasupra podelei vine după ele și le acoperă unde e în față.
 */
export const FLOOR = { ground: -70, shadow: -60, slab: -50, fill: -40, wear: -30, mark: -20, plate: -10 };

/**
 * Un material care se amestecă cu ce e sub el (după alfa) rămânând printre piesele opace
 * (transparent: false), pe care three.js le desenează în ordinea renderOrder și apoi a materialului,
 * aceeași din orice unghi; cele transparente le-ar sorta după distanță. Amestecul îl cere anume
 * (three.js îl oprește pe cel obișnuit la materialele netransparente), cu alfa imaginii păstrat ca
 * la amestecul obișnuit: altfel desenul ar deveni transparent acolo și s-ar vedea pagina prin el.
 */
export function blendOver(material) {
  material.transparent = false;
  material.blending = THREE.CustomBlending;
  material.blendSrc = THREE.SrcAlphaFactor; // culoarea: sursa × alfa + destinația × (1 − alfa)
  material.blendDst = THREE.OneMinusSrcAlphaFactor;
  material.blendSrcAlpha = THREE.OneFactor; // alfa: rămâne 1 peste ce e opac
  material.blendDstAlpha = THREE.OneMinusSrcAlphaFactor;
  return material;
}

/**
 * Materialul unui strat de pe jos (FLOOR): fără test de adâncime și fără să scrie adâncime, amestecat
 * cu ce e sub el (blendOver: umplutura zonelor cu texturile, urmele de roți).
 */
export function floorLayer(material) {
  material.depthTest = false;
  material.depthWrite = false;
  return blendOver(material);
}

const round = (n) => Math.round(n * 1e4) / 1e4;

/**
 * @param {ReturnType<import("./surfaces.js").createSurfaces> | null} [surfaces] texturile scenei;
 *        fără ele (editorul, testele), piesele rămân desenul CAD
 */
export function createKit(surfaces = null) {
  const geometries = new Map();
  const materials = new Map();
  const unique = new Set(); // materialele care își schimbă culoarea (LED-uri), una pe piesă

  /** Materialul nou, din suprafața lui (dacă are), cu texturile ei la cerere. */
  function made(parameters, surface) {
    if (!surface) return new THREE.MeshStandardMaterial(parameters);
    const material = surfaceMaterial(surface, parameters);
    surfaces?.attach(material, surface);
    return material;
  }

  function cached(map, key, create) {
    let value = map.get(key);
    if (value === undefined) {
      value = create();
      map.set(key, value);
    }
    return value;
  }

  const box = (w, h, d) =>
    cached(geometries, `box:${round(w)}:${round(h)}:${round(d)}`, () => new THREE.BoxGeometry(w, h, d));

  // Cilindru culcat pe z (roți, role) cu axis = "z"
  const cylinder = (top, bottom, h, segments = 12, axis = "y") =>
    cached(geometries, `cyl:${round(top)}:${round(bottom)}:${round(h)}:${segments}:${axis}`, () => {
      const geometry = new THREE.CylinderGeometry(top, bottom, h, segments);
      if (axis === "z") geometry.rotateX(Math.PI / 2);
      return geometry;
    });

  // Plan culcat pe podea (fața în sus)
  const floorPlane = (w, d) =>
    cached(geometries, `floor:${round(w)}:${round(d)}`, () => new THREE.PlaneGeometry(w, d).rotateX(-Math.PI / 2));

  /**
   * Material CAD (MeshStandardMaterial), comun tuturor pieselor cu aceeași culoare și aceleași
   * opțiuni. Cu live: true e al piesei (o culoare care se schimbă, un LED). edges: cât de tare e
   * conturul (0…1). surface: din ce e făcută piesa (o cheie din SURFACES), pentru stratul „Texturi”.
   * onFloor: e un strat de pe jos (floorLayer; renderOrder-ul îl dă piesa, din FLOOR).
   */
  function material(color, {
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
  } = {}) {
    const create = () => {
      const fresh = made({
        color,
        roughness,
        metalness,
        transparent,
        opacity,
        side,
        depthWrite,
        emissive: emissive ? color : 0x000000,
        emissiveIntensity: emissive ? emissiveIntensity : 1,
      }, surface);
      if (edges !== 1) fresh.userData.edges = edges;
      return onFloor ? floorLayer(fresh) : fresh;
    };
    if (live) {
      const own = create();
      unique.add(own);
      return own;
    }
    const key = [color, roughness, metalness, transparent, opacity, emissive, emissiveIntensity, side, depthWrite, edges, surface, onFloor].join(":");
    return cached(materials, key, create);
  }

  // Culoare plină, fără lumină (fundalul plăcuțelor cu text)
  const flat = (color) => cached(materials, `flat:${color}`, () => new THREE.MeshBasicMaterial({ color }));

  /**
   * Vopsea pe podea (marcajele, zonele, fundalul plăcuțelor de pe jos): culoare plină, fără lumină,
   * într-un strat de pe jos (floorLayer; renderOrder-ul îl dă piesa, din FLOOR). opacity < 1: se vede
   * podeaua prin ea.
   */
  const floorPaint = (color, { opacity = 1 } = {}) =>
    cached(materials, `floor:${color}:${opacity}`, () => floorLayer(new THREE.MeshBasicMaterial({ color, opacity })));

  /**
   * Materialul de bază al textului de pe jos (core/text.js): transparent la marginile literelor,
   * desenat după straturile podelei și ascuns de ce stă în fața lui; tras spre cameră față de placă,
   * ca să nu se bată cu ea de departe.
   */
  const floorText = () =>
    cached(materials, "floor-text", () => new THREE.MeshBasicMaterial({
      transparent: true,
      depthWrite: false,
      polygonOffset: true,
      polygonOffsetFactor: -1,
      polygonOffsetUnits: -4,
    }));

  /**
   * Ce luminează (dispersorul lămpilor): alb plin, de `white` ori albul (peste ce strânge tone
   * mapping-ul, palette.js), fără umbre; cu stratul „Texturi”, cu textura suprafeței date.
   */
  const glow = (white, surface) =>
    cached(materials, `glow:${white}:${surface}`, () => {
      const lit = new THREE.MeshBasicMaterial({ color: new THREE.Color().setScalar(white) });
      surfaces?.attach(lit, surface);
      return lit;
    });

  /**
   * O piesă, în culoarea dată (sau cu materialul dat). edges: cât de tare e conturul (0: deloc); e al
   * materialului, deci piesele cu același material au același contur. surface: din ce e făcută
   * piesa în culoarea dată (vezi material).
   * @param {THREE.BufferGeometry} geometry
   * @param {number | THREE.Material} look culoarea sau materialul
   */
  function mesh(geometry, look, { edges, surface, castShadow = true, receiveShadow = true } = {}) {
    const mat = look instanceof THREE.Material ? look : material(look, { edges, surface });
    if (edges !== undefined) mat.userData.edges = edges;
    const piece = new THREE.Mesh(geometry, mat);
    piece.castShadow = castShadow && !mat.transparent;
    piece.receiveShadow = receiveShadow;
    return piece;
  }

  function dispose() {
    for (const geometry of geometries.values()) geometry.dispose();
    for (const mat of [...materials.values(), ...unique]) {
      surfaces?.detach(mat);
      mat.dispose();
    }
    geometries.clear();
    materials.clear();
    unique.clear();
  }

  return { box, cylinder, floorPlane, material, flat, floorPaint, floorText, glow, mesh, dispose };
}

/**
 * Unește piesele statice ale unui grup: o plasă pe material, în locul a sute de piese. Un raft de 30 de coloane rămâne câteva apeluri de desenare, deci scena
 * merge și cu sute de rafturi. Ce are userData.live (uși, LED-uri, plăcuțe ascunse la cerere)
 * rămâne neatins, cu tot ce e sub el.
 */
export function bake(group) {
  group.updateMatrixWorld(true);
  const toGroup = new THREE.Matrix4().copy(group.matrixWorld).invert();
  const buckets = new Map();
  const baked = [];

  (function collect(object) {
    for (const child of object.children) {
      if (child.userData.live) continue;
      const mergeable = child.isMesh && !child.isInstancedMesh;
      if (mergeable && child.geometry && !Array.isArray(child.material)) {
        // ordinea de desenare (renderOrder: straturile podelei, FLOOR) rămâne a piesei
        const key = `${child.material.uuid}:${child.castShadow}:${child.receiveShadow}:${child.renderOrder}:${child.geometry.index ? 1 : 0}`;
        let bucket = buckets.get(key);
        if (!bucket) {
          bucket = { material: child.material, castShadow: child.castShadow, receiveShadow: child.receiveShadow, renderOrder: child.renderOrder, parts: [] };
          buckets.set(key, bucket);
        }
        bucket.parts.push(child.geometry.clone().applyMatrix4(new THREE.Matrix4().multiplyMatrices(toGroup, child.matrixWorld)));
        baked.push(child);
      }
      collect(child);
    }
  })(group);

  for (const object of baked) object.removeFromParent();
  // ce a rămas gol după mutare (grupuri ajutătoare) iese din scenă
  (function prune(object) {
    for (const child of [...object.children]) {
      prune(child);
      if (child.type === "Group" && child.children.length === 0 && !child.userData.live) child.removeFromParent();
    }
  })(group);

  for (const bucket of buckets.values()) {
    const geometry = mergeGeometries(bucket.parts, false);
    for (const part of bucket.parts) part.dispose();
    if (!geometry) continue;
    geometry.userData.baked = true;
    const merged = new THREE.Mesh(geometry, bucket.material);
    merged.castShadow = bucket.castShadow;
    merged.receiveShadow = bucket.receiveShadow;
    merged.renderOrder = bucket.renderOrder;
    group.add(merged);
  }
  return group;
}

/**
 * Scoate un grup din scenă și eliberează ce e doar al lui: geometriile unite, instanțele și ce e
 * marcat cu userData.owned (făcut pe loc, nu din trusă). Ce vine din trusă rămâne, pentru alte piese.
 */
export function release(group) {
  group.removeFromParent();
  group.traverse((object) => {
    if (object.geometry?.userData.baked || object.geometry?.userData.owned) object.geometry.dispose();
    for (const material of [object.material ?? []].flat()) {
      if (material.userData.owned) material.dispose();
    }
    if (object.isInstancedMesh) object.dispose();
  });
}

/** Marchează geometria și materialul unei piese făcute pe loc: release() le eliberează. */
export function owned(object) {
  if (object.geometry) object.geometry.userData.owned = true;
  for (const material of [object.material ?? []].flat()) material.userData.owned = true;
  return object;
}
