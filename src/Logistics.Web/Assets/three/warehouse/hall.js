import * as THREE from "three";
import { bake } from "./kit.js";
import { COLORS } from "./palette.js";
import { MM } from "./layout.js";

// Hala: placa de beton și structura metalică (stâlpii de pe pereții lungi, fermele care trec peste
// lățime, panele de-a lungul ei). Structura se poate ascunde (se vede doar podeaua cu rafturile).

/** n valori egal depărtate între a și b, cu capetele incluse. */
function spread(a, b, n) {
  if (n <= 1) return [(a + b) / 2];
  return Array.from({ length: n }, (_, i) => a + ((b - a) * i) / (n - 1));
}

/** Placa halei. */
export function createHallFloor(kit, building) {
  const L = building.length * MM;
  const W = building.width * MM;
  const slab = new THREE.Mesh(kit.floorPlane(L, W), kit.material(COLORS.floor, { roughness: 0.95, metalness: 0, offset: false }));
  slab.position.set(L / 2, 0.004, W / 2);
  slab.receiveShadow = true;
  return slab;
}

/** Stâlpii, fermele și panele, unite într-un singur grup static. */
export function createHallStructure(kit, building) {
  const group = new THREE.Group();
  const L = building.length * MM;
  const W = building.width * MM;
  const H = building.height * MM;
  const inset = 0.2;

  const steel = kit.material(COLORS.hallSteel, { roughness: 0.85 });
  const piece = (geometry) => kit.mesh(geometry, steel, { line: kit.lines.hall, castShadow: false });

  const columnsX = spread(inset, L - inset, Math.ceil((L - 2 * inset) / ((building.columnSpacing ?? 7700) * MM)) + 1);
  const purlinsZ = spread(inset, W - inset, Math.ceil((W - 2 * inset) / ((building.purlinSpacing ?? 9100) * MM)) + 1);
  const span = W - 2 * inset;

  for (const x of columnsX) {
    for (const z of [inset, W - inset]) {
      const column = piece(kit.box(0.32, H, 0.32));
      column.position.set(x, H / 2, z);
      group.add(column);
    }
    // ferma: talpa de jos și cea de sus, peste toată lățimea
    const bottom = piece(kit.box(0.18, 0.2, span));
    bottom.position.set(x, H - 0.55, W / 2);
    const top = piece(kit.box(0.18, 0.2, span));
    top.position.set(x, H + 0.15, W / 2);
    group.add(bottom, top);
  }

  for (const z of purlinsZ) {
    const purlin = piece(kit.box(L, 0.14, 0.14));
    purlin.position.set(L / 2, H + 0.3, z);
    group.add(purlin);
  }

  return bake(group);
}
