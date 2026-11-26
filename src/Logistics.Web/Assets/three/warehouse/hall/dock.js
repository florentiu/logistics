import * as THREE from "three";
import { FLOOR, bake } from "../core/kit.js";
import { floorLabel, signBox } from "../core/text.js";
import { COLORS } from "../core/palette.js";
import { MM, dockFrame } from "../../../warehouse/layout.js";

// O rampă de încărcare într-un perete al halei: portalul vopsit galben cu plăcuța rampei,
// nivelatorul din tablă striată cu tampoanele de cauciuc și marcajul de pe jos, afară. În
// sistemul rampei, afară e +x, iar peretele e la x = 0; camionul (truck.js) se trage cu spatele la
// x = 0,3.

export const TRUCK_OFFSET = 0.3;

/** Înălțimea ușii rampei (m): cât pentru un camion, dar sub ferme. */
export const doorHeight = (building) => Math.min(4.4, building.height * MM - 0.6);

/**
 * @param {ReturnType<import("../core/kit.js").createKit>} kit
 * @param {import("../../../warehouse/layout.js").Dock} dock
 * @param {import("../../../warehouse/layout.js").Building} building
 */
export function createDock(kit, dock, building) {
  const W = dock.width * MM;
  const H = doorHeight(building);
  const yellow = kit.material(COLORS.accentYellow, { surface: "paint" });

  const structure = new THREE.Group();
  for (const z of [-W / 2, W / 2]) {
    const post = kit.mesh(kit.box(0.24, H, 0.28), yellow);
    post.position.set(-0.1, H / 2, z);
    structure.add(post);
  }
  const header = kit.mesh(kit.box(0.26, 0.32, W + 0.3), yellow);
  header.position.set(-0.1, H - 0.05, 0);
  structure.add(header);

  // nivelatorul și tampoanele, la înălțimea podelei camionului
  const leveler = kit.mesh(kit.box(0.45, 1.12, Math.max(0.5, W - 0.2)), kit.material(0xe2e8f0, { surface: "treadPlate" }));
  leveler.position.set(-0.02, 0.56, 0);
  structure.add(leveler);
  const rubber = kit.material(COLORS.tire, { surface: "rubber" });
  for (const z of [-(W / 2 - 0.55), W / 2 - 0.55]) {
    const bumper = kit.mesh(kit.box(0.16, 0.45, 0.24), rubber);
    bumper.position.set(0.26, 0.92, z);
    structure.add(bumper);
  }

  // marcajul de afară: liniile între care intră camionul
  for (const z of [-W / 2, W / 2]) {
    const line = new THREE.Mesh(kit.floorPlane(9.5, 0.1), kit.floorPaint(COLORS.accentYellow));
    line.position.set(4.8, 0.008, z);
    line.renderOrder = FLOOR.mark;
    structure.add(line);
  }

  const labels = new THREE.Group();
  labels.userData.live = true;
  const name = dock.name ?? `RAMPA ${String(dock.number).padStart(2, "0")}`;
  const sign = signBox(kit, name, [0.08, 0.52, 1.6], { background: "#0f172a", color: "#fbbf24" });
  sign.position.set(0.06, H + 0.42, 0);
  labels.add(sign);
  if (dock.floorLabel) {
    labels.add(floorLabel(kit, dock.floorLabel, { x: 3.8, z: W / 2 + 0.95, background: "#b45309", color: "#fffbeb" }));
  }

  const group = new THREE.Group();
  group.add(bake(structure), labels);
  const frame = dockFrame(dock, building);
  group.position.set(frame.x, 0, frame.z);
  group.rotation.y = frame.angle;
  group.userData = { dock: dock.id, labels };
  return group;
}
