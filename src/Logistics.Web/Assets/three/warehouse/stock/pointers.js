import * as THREE from "three";
import { mergeGeometries } from "three/addons/utils/BufferGeometryUtils.js";
import { COLORS } from "../core/palette.js";
import { MM } from "../../../warehouse/layout.js";

// Săgețile roșii care arată unde e ce s-a căutat: câte una deasupra fiecărei coloane de raft cu o
// locație găsită, cu vârful în jos, plutind: urcă și coboară încet. De departe se fac mai mari (ca
// să se vadă și din ansamblu), dar nu trec de acoperiș. Toate sunt o singură plasă (instanțe).

const MAX = 240; // câte săgeți, cel mult
const PERIOD = 2.6; // s: o urcare și o coborâre
const LIFT = 0.32; // m: cât urcă (la scara 1)
const GAP = 0.25; // m: între vârf și raft, jos (la scara 1)
const LENGTH = 0.8; // m: săgeata întreagă (la scara 1)

/** Săgeata: un con cu vârful în jos (la y = 0) și coada deasupra lui. */
export function arrowGeometry() {
  const head = new THREE.ConeGeometry(0.26, 0.38, 28).rotateX(Math.PI).translate(0, 0.19, 0);
  const shaft = new THREE.CylinderGeometry(0.085, 0.085, 0.44, 20).translate(0, 0.38 + 0.22, 0);
  const arrow = mergeGeometries([head.toNonIndexed(), shaft.toNonIndexed()]);
  head.dispose();
  shaft.dispose();
  arrow.computeVertexNormals();
  return arrow;
}

/**
 * Cât de mare e săgeata de la distanța dată (m) a camerei, ca să nu treacă de `room` metri deasupra
 * locului ei (până la acoperiș).
 */
export function pointerScale(distance, room = Infinity) {
  const wanted = THREE.MathUtils.clamp(distance / 22, 1, 3);
  return Math.max(0.5, Math.min(wanted, room / (GAP + LIFT + LENGTH)));
}

/** Înălțimea vârfului peste locul săgeții (m), la momentul t (s); faza o decalează puțin pe fiecare. */
export function pointerLift(t, scale = 1, phase = 0) {
  return (GAP + LIFT * (0.5 + 0.5 * Math.sin((t / PERIOD + phase) * Math.PI * 2))) * scale;
}

/**
 * Unde stau săgețile locațiilor date (codurile): una deasupra fiecărei coloane de raft (niveluri ale
 * aceleiași coloane, o singură săgeată), puțin peste stâlpi, cu locul rămas până la acoperiș (m).
 * Codurile care nu sunt pe plan se sar.
 */
export function pointerSpots(layout, byCode, codes) {
  const racks = new Map(layout.racks.map((rack) => [rack.id, rack]));
  const roof = layout.building.height * MM;
  const columns = new Map();
  for (const code of codes ?? []) {
    const slot = byCode.get(code);
    const key = slot && `${slot.rack}:${slot.column}`;
    if (!slot || columns.has(key)) continue;
    const top = Math.max(slot.y + slot.clearance, (racks.get(slot.rack)?.height ?? 0) * MM) + 0.12;
    columns.set(key, { x: slot.x, y: top, z: slot.z, room: roof - 0.3 - top });
  }
  return [...columns.values()];
}

export function createPointers() {
  const geometry = arrowGeometry();
  const material = new THREE.MeshStandardMaterial({ color: COLORS.red, emissive: COLORS.red, emissiveIntensity: 0.4, roughness: 0.4, metalness: 0.05 });
  const mesh = new THREE.InstancedMesh(geometry, material, MAX);
  mesh.name = "pointers";
  mesh.count = 0;
  mesh.visible = false;
  mesh.castShadow = true; // umbra care urcă și coboară pe raft arată și ea locul
  mesh.frustumCulled = false; // se mișcă: limitele s-ar schimba la fiecare cadru
  let spots = [];
  let time = 0;
  const matrix = new THREE.Matrix4();
  const at = new THREE.Vector3();
  const size = new THREE.Vector3();
  const still = new THREE.Quaternion();

  return {
    mesh,
    /** Unde stau săgețile: [{ x, y, z, room }] (m; y = deasupra raftului, room = cât loc e până la acoperiș). */
    set(points) {
      spots = points.slice(0, MAX);
      mesh.count = spots.length;
      mesh.visible = spots.length > 0;
    },
    get count() {
      return spots.length;
    },
    /** La fiecare cadru: urcă și coboară, cât de mari după depărtarea camerei. */
    update(dt, camera) {
      if (!spots.length) return;
      time += dt;
      spots.forEach((spot, i) => {
        const scale = pointerScale(camera.position.distanceTo(at.set(spot.x, spot.y, spot.z)), spot.room);
        at.set(spot.x, spot.y + pointerLift(time, scale, i * 0.11), spot.z);
        mesh.setMatrixAt(i, matrix.compose(at, still, size.setScalar(scale)));
      });
      mesh.instanceMatrix.needsUpdate = true;
    },
    dispose() {
      mesh.removeFromParent();
      geometry.dispose();
      material.dispose();
      mesh.dispose();
    },
  };
}
