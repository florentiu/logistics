import * as THREE from "three";
import { bake } from "./kit.js";
import { COLORS } from "./palette.js";
import { MM, rackColumns, rackFrame, rackLength } from "./layout.js";

// Un raft de paletizare: cadrele (doi stâlpi albaștri cu contravântuiri) între coloane, grinzile
// portocalii pe față și pe spate la fiecare nivel, polițele și plăcuța rândului deasupra capătului
// cu coloana 01. Piesele sunt unite (bake): câteva apeluri de desenare pe raft, oricât de lung.

const UPRIGHT = 0.09;
const INSET = 0.05; // stâlpii și grinzile, de la marginea adâncimii

/**
 * @param {ReturnType<import("./kit.js").createKit>} kit
 * @param {import("./layout.js").Rack} rack
 * @returns {THREE.Group} raftul, așezat pe hală; userData.labels = plăcuța (se poate ascunde)
 */
export function createRack(kit, rack) {
  const L = rackLength(rack) * MM;
  const D = rack.depth * MM;
  const H = rack.height * MM;
  const elevations = rack.levels.map((level) => level.elevation * MM);

  const blue = kit.material(COLORS.rackBlue, { roughness: 0.78, metalness: 0.12 });
  const orange = kit.material(COLORS.rackOrange, { roughness: 0.75, metalness: 0.08 });
  const deck = kit.material(COLORS.rackDeck, { roughness: 0.9 });

  const structure = new THREE.Group();
  const halfD = D / 2 - INSET;

  // cadrele: la începutul raftului și după fiecare coloană
  const frames = [-L / 2];
  for (const bay of rack.bays) frames.push(frames.at(-1) + bay.width * MM);
  const braces = [...elevations.slice(1), H - 0.1];
  for (const x of frames) {
    for (const z of [-halfD, halfD]) {
      const upright = kit.mesh(kit.box(UPRIGHT, H, UPRIGHT), blue, { castShadow: false });
      upright.position.set(x, H / 2, z);
      structure.add(upright);
    }
    for (const y of braces) {
      const brace = new THREE.Mesh(kit.box(0.05, 0.05, D - 0.1), blue);
      brace.position.set(x, y, 0);
      structure.add(brace);
    }
  }

  // la fiecare nivel: grinda din față și cea din spate, polița dintre ele
  for (const y of elevations) {
    for (const z of [-halfD, halfD]) {
      const beam = kit.mesh(kit.box(L, 0.1, 0.07), orange, { castShadow: false });
      beam.position.set(0, y - 0.05, z);
      structure.add(beam);
    }
    const shelf = new THREE.Mesh(kit.box(Math.max(0.1, L - 0.12), 0.03, Math.max(0.1, D - 0.16)), deck);
    shelf.position.set(0, y - 0.015, 0);
    shelf.receiveShadow = true;
    structure.add(shelf);
  }

  // plăcuța rândului, la capătul cu coloana 01
  const labels = new THREE.Group();
  labels.userData.live = true;
  const first = rackColumns(rack)[0];
  const end = first ? Math.sign(first.center) || -1 : -1;
  const sign = new THREE.Mesh(kit.box(0.06, 0.44, Math.max(0.3, D - 0.16)), kit.signMaterial(rack.row, { width: 160, height: 80 }));
  sign.position.set(end * (L / 2 + 0.06), H - 0.27, 0);
  labels.add(sign);

  const group = new THREE.Group();
  group.add(bake(structure), labels);
  const frame = rackFrame(rack);
  group.position.set(frame.x, 0, frame.z);
  group.rotation.y = frame.angle;
  group.userData = { rack: rack.id, labels };
  return group;
}
