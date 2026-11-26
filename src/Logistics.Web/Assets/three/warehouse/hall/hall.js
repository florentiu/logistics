import * as THREE from "three";
import { bake } from "../core/kit.js";
import { COLORS } from "../core/palette.js";
import { COLUMN_INSET, COLUMN_SIZE, MM, buildingColumns } from "../../../warehouse/layout.js";
import { mapBoxUv } from "./finishes.js";

// Hala: placa de beton și structura metalică (stâlpii, grinzile de margine, fermele și panele).
// Structura se poate ascunde (se vede doar podeaua cu rafturile).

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

/** Stâlpii, grinzile de margine, fermele și panele, unite într-un singur grup static. */
export function createHallStructure(kit, building, columnMaterial = null) {
  const group = new THREE.Group();
  const L = building.length * MM;
  const W = building.width * MM;
  const H = building.height * MM;
  const inset = COLUMN_INSET * MM;

  const steel = kit.material(COLORS.hallSteel, { roughness: 0.85 });
  const piece = (geometry, material = steel) => kit.mesh(geometry, material, { line: kit.lines.hall, castShadow: false });

  // Stâlpii sunt cei din reguli, din plan și din plimbare (buildingColumns, ca în server), câte
  // o pereche nord–sud pe fiecare ax; pe fiecare ax stă și o fermă.
  const columns = buildingColumns(building).map((c) => ({ x: (c.x + c.length / 2) * MM, z: (c.z + c.width / 2) * MM }));
  const columnsX = [...new Set(columns.map((c) => c.x))];
  const purlinsZ = spread(inset, W - inset, Math.ceil((W - 2 * inset) / ((building.purlinSpacing ?? 9100) * MM)) + 1);
  const span = W - 2 * inset;
  const columnSize = COLUMN_SIZE * MM;
  const purlinSize = 0.14;
  const purlinY = H + 0.3;
  const eaveHeight = 0.34;
  const eaveTop = purlinY + purlinSize / 2;
  const columnHeight = eaveTop - eaveHeight;
  const sideZ = [inset, W - inset];

  // Grinzile longitudinale se reazemă pe toată lățimea stâlpilor, inclusiv la colțuri.
  const eave = kit.box(L - 2 * inset + columnSize, eaveHeight, columnSize);
  for (const z of sideZ) {
    const beam = piece(eave);
    beam.position.set(L / 2, eaveTop - eaveHeight / 2, z);
    group.add(beam);
  }

  const chordHeight = 0.2;
  const bottomY = H - 0.55;
  const topY = H + 0.15;
  const chord = kit.box(0.18, chordHeight, span);
  // Diagonalele formează triunghiuri între tălpi și ajung la aceeași înălțime la ambele capete.
  const panels = 2 * Math.max(1, Math.ceil(span / 7));
  const pitch = span / panels;
  const rise = topY - bottomY;
  const brace = kit.box(0.08, 0.08, Math.hypot(pitch, rise));
  const angle = Math.atan2(rise, pitch);

  for (const { x, z } of columns) {
    const column = piece(kit.box(columnSize, columnHeight, columnSize), columnMaterial ?? steel);
    column.position.set(x, columnHeight / 2, z);
    group.add(column);
  }

  for (const x of columnsX) {
    const bottom = piece(chord);
    bottom.position.set(x, bottomY, W / 2);
    const top = piece(chord);
    top.position.set(x, topY, W / 2);
    group.add(bottom, top);

    for (let panel = 0; panel < panels; panel++) {
      const diagonal = piece(brace);
      diagonal.position.set(x, (bottomY + topY) / 2, inset + (panel + 0.5) * pitch);
      diagonal.rotation.x = panel % 2 === 0 ? -angle : angle;
      group.add(diagonal);
    }
  }

  for (const z of purlinsZ.slice(1, -1)) {
    const purlin = piece(kit.box(L, purlinSize, purlinSize));
    purlin.position.set(L / 2, purlinY, z);
    group.add(purlin);
  }

  bake(group);
  const painted = group.children.find((mesh) => mesh.material === columnMaterial);
  if (painted) mapBoxUv(painted.geometry, 0.45);
  return group;
}
