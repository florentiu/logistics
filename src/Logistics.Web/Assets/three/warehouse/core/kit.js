import * as THREE from "three";
import { mergeGeometries } from "three/addons/utils/BufferGeometryUtils.js";

// Trusa unei scene de depozit: geometriile, materialele și plăcuțele cu text, refolosite între piese
// (o singură cutie 0,09 × 5 × 0,09 pentru toți stâlpii, un singur material albastru). Conturul CAD
// al pieselor îl desenează placa video (render/edges.js); materialul spune doar cât de tare e
// (userData.edges). Fiecare scenă are trusa ei; dispose() eliberează tot ce a făcut trusa.

/** Conturul șters: structura halei, șipcile benzii, ce trebuie să rămână în fundal. */
export const SOFT_EDGES = 0.3;

const round = (n) => Math.round(n * 1e4) / 1e4;

export function createKit() {
  const geometries = new Map();
  const materials = new Map();
  const textures = new Map();
  const unique = new Set(); // materialele care își schimbă culoarea (LED-uri), una pe piesă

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
   * conturul (0…1).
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
  } = {}) {
    const create = () => {
      const made = new THREE.MeshStandardMaterial({
        color,
        roughness,
        metalness,
        transparent,
        opacity,
        side,
        depthWrite,
        emissive: emissive ? color : 0x000000,
        emissiveIntensity: emissive ? emissiveIntensity : 1,
      });
      if (edges !== 1) made.userData.edges = edges;
      return made;
    };
    if (live) {
      const own = create();
      unique.add(own);
      return own;
    }
    const key = [color, roughness, metalness, transparent, opacity, emissive, emissiveIntensity, side, depthWrite, edges].join(":");
    return cached(materials, key, create);
  }

  // Culoare plină, fără lumină (marcajele de pe podea)
  const flat = (color, { transparent = false, opacity = 1 } = {}) =>
    cached(materials, `flat:${color}:${transparent}:${opacity}`, () =>
      new THREE.MeshBasicMaterial({ color, transparent, opacity, depthWrite: !transparent }));

  /**
   * O piesă, în culoarea dată (sau cu materialul dat). edges: cât de tare e conturul (0: deloc); e al
   * materialului, deci piesele cu același material au același contur.
   * @param {THREE.BufferGeometry} geometry
   * @param {number | THREE.Material} look culoarea sau materialul
   */
  function mesh(geometry, look, { edges, castShadow = true, receiveShadow = true } = {}) {
    const mat = look instanceof THREE.Material ? look : material(look, { edges });
    if (edges !== undefined) mat.userData.edges = edges;
    const piece = new THREE.Mesh(geometry, mat);
    piece.castShadow = castShadow && !mat.transparent;
    piece.receiveShadow = receiveShadow;
    return piece;
  }

  /** Plăcuță cu text pe o textură (numele rândului, al rampei, al zonei). */
  function signTexture(text, { background = "#0f172a", color = "#ffffff", width = 256, height = 96 } = {}) {
    return cached(textures, `${text}:${background}:${color}:${width}:${height}`, () => {
      const canvas = document.createElement("canvas");
      canvas.width = width;
      canvas.height = height;
      const ctx = canvas.getContext("2d");
      ctx.fillStyle = background;
      ctx.fillRect(0, 0, width, height);
      ctx.strokeStyle = "#94a3b8";
      ctx.lineWidth = 6;
      ctx.strokeRect(3, 3, width - 6, height - 6);
      ctx.fillStyle = color;
      let size = Math.floor(height * 0.48);
      ctx.font = `700 ${size}px "IBM Plex Sans", Inter, system-ui, sans-serif`;
      const fit = (width - 24) / Math.max(1, ctx.measureText(text).width);
      if (fit < 1) {
        size = Math.floor(size * fit);
        ctx.font = `700 ${size}px "IBM Plex Sans", Inter, system-ui, sans-serif`;
      }
      ctx.textAlign = "center";
      ctx.textBaseline = "middle";
      ctx.fillText(text, width / 2, height / 2 + 2);
      const texture = new THREE.CanvasTexture(canvas);
      texture.anisotropy = 4;
      return texture;
    });
  }

  const signMaterial = (text, options) => {
    const texture = signTexture(text, options);
    return cached(materials, `sign:${texture.uuid}`, () => new THREE.MeshBasicMaterial({ map: texture }));
  };

  function dispose() {
    for (const geometry of geometries.values()) geometry.dispose();
    for (const texture of textures.values()) texture.dispose();
    for (const mat of [...materials.values(), ...unique]) mat.dispose();
    geometries.clear();
    textures.clear();
    materials.clear();
    unique.clear();
  }

  return { box, cylinder, floorPlane, material, flat, mesh, signTexture, signMaterial, dispose };
}

/** O plăcuță cu text întinsă pe podea (m), lată cât îi trebuie textului, dar nu mai mult de maxWidth. */
export function floorLabel(kit, text, { x, z, height = 0.9, maxWidth = Infinity, background, color }) {
  const width = Math.min(maxWidth, Math.max(height * 2.5, text.length * height * 0.42 + height * 0.6));
  const px = Math.round((width / height) * 96);
  const plane = new THREE.Mesh(
    kit.floorPlane(width, height),
    kit.signMaterial(text, { background, color, width: Math.min(1024, px), height: 96 }),
  );
  plane.position.set(x, 0.012, z);
  return plane;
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
        const key = `${child.material.uuid}:${child.castShadow}:${child.receiveShadow}:${child.geometry.index ? 1 : 0}`;
        let bucket = buckets.get(key);
        if (!bucket) {
          bucket = { material: child.material, castShadow: child.castShadow, receiveShadow: child.receiveShadow, parts: [] };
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
