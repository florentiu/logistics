// Piesele depozitului (surse de portat, legacy-ui/Assets/three/warehouse): din ce suprafață e făcută fiecare (hala,
// rampa, rafturile, echipamentele, stocul) și fantomele materialelor. Trec lângă nucleul lor
// (web/src/three/warehouse/core, surfaces.test.js) odată cu portarea scenei depozitului.
// node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import * as THREE from "three";
import { SurfaceMaterial } from "../../legacy-ui/Assets/three/warehouse/core/surface-material.js";
import { createSurfaces } from "../../legacy-ui/Assets/three/warehouse/core/surfaces.js";
import { createKit, release } from "../../legacy-ui/Assets/three/warehouse/core/kit.js";
import { createStockLayer } from "../../legacy-ui/Assets/three/warehouse/stock/stock.js";
import { createGhosts } from "../../legacy-ui/Assets/three/warehouse/stock/ghosts.js";
import { createHallShell } from "../../legacy-ui/Assets/three/warehouse/hall/shell.js";
import { createHallFloor, createHallStructure } from "../../legacy-ui/Assets/three/warehouse/hall/hall.js";
import { createGround } from "../../legacy-ui/Assets/three/warehouse/hall/floor.js";
import { createDock } from "../../legacy-ui/Assets/three/warehouse/hall/dock.js";
import { createRack } from "../../legacy-ui/Assets/three/warehouse/racks/rack.js";
import { createTruck } from "../../legacy-ui/Assets/three/warehouse/equipment/truck.js";
import { equipmentFactory } from "../../legacy-ui/Assets/three/warehouse/equipment/registry.js";
import { layoutSlots, normalizeLayout } from "../../legacy-ui/Assets/warehouse/layout.js";

const hall = (extra = {}) => normalizeLayout({
  version: 1, building: { length: 30_000, width: 20_000, height: 8_000 }, racks: [], zones: [], docks: [], equipment: [], storageClasses: [], ...extra,
});

/** Un raft de felul dat, cu toate câmpurile documentului. */
const rack = (row, type, extra = {}) => ({
  id: `rack-${row}`, row, type, x: 2_000, z: 3_000, rotation: 0, depth: 1_100, height: 6_000, numbering: "forward",
  bays: [{ width: 2_700 }], levels: [{ elevation: 0 }, { elevation: 1_800 }], storageClass: null, skip: [], ...extra,
});

/** Materialele pieselor unui grup, fără dubluri. */
function materialsOf(group) {
  const found = new Set();
  group.traverse((object) => {
    for (const material of [object.material ?? []].flat()) found.add(material);
  });
  return [...found];
}

test("fiecare piesă a depozitului e din materialul ei: hala, rampa, rafturile, marfa, echipamentele", () => {
  const surfaces = createSurfaces();
  const kit = createKit(surfaces);
  const surfacesIn = (group) => new Set(materialsOf(group).map((material) => surfaces.surfaceOf(material)).filter(Boolean));
  const layout = hall({
    racks: [
      rack("A", "pallet"),
      rack("B", "shelf", { z: 8_000, depth: 600, height: 2_400, bays: [{ width: 1_000 }], levels: [{ elevation: 300 }, { elevation: 1_200 }] }),
      rack("C", "cantilever", { z: 12_000 }),
    ],
    docks: [{ id: "d1", number: 1, wall: "E", offset: 5_000, width: 3_500 }],
  });
  const groups = [];
  const keep = (group) => (groups.push(group), group);

  try {
    assert.deepEqual(surfacesIn(keep(createHallFloor(kit, layout.building))), new Set(["concrete"]));
    assert.deepEqual(surfacesIn(keep(createHallStructure(kit, layout.building))), new Set(["paint"]));
    assert.deepEqual(surfacesIn(keep(createHallShell(kit, layout))), new Set(["wallPanel", "roofPanel", "plinth", "aluminium", "diffuser"]));
    assert.deepEqual(surfacesIn(keep(createDock(kit, layout.docks[0], layout.building))), new Set(["paint", "treadPlate", "rubber"]));
    const paints = { pallet: ["rackBlue", "rackOrange", "paint"], shelf: ["paint"], cantilever: ["rackBlue", "rackOrange"] };
    for (const rack of layout.racks) assert.deepEqual(surfacesIn(keep(createRack(kit, rack))), new Set(paints[rack.type]), rack.type);

    // afară nu e nicio suprafață: terenul rămâne fundalul, cu umbrele
    assert.deepEqual(surfacesIn(keep(createGround({ minX: 0, minZ: 0, maxX: 30, maxZ: 20 }, { grid: true }))), new Set());

    const truck = createTruck(kit);
    keep(truck.group);
    assert.ok(["rubber", "paint", "plastic", "glass"].every((name) => surfacesIn(truck.group).has(name)));
    const agv = equipmentFactory("agv")(kit, { id: "agv-1", kind: "agv", x: 0, z: 0 });
    keep(agv.group);
    assert.ok(["rubber", "paint", "plastic"].every((name) => surfacesIn(agv.group).has(name)));
    const conveyor = equipmentFactory("conveyor")(kit, { id: "c-1", kind: "conveyor", x: 0, z: 0 });
    keep(conveyor.group);
    assert.ok(["rubber", "paint", "aluminium"].every((name) => surfacesIn(conveyor.group).has(name)));
  } finally {
    for (const group of groups) release(group);
    kit.dispose();
    surfaces.dispose();
  }
});

test("marfa: carton pe cutiile pline și estompate, paleți din lemn și așchii, etichete tipărite", () => {
  const surfaces = createSurfaces();
  const stock = createStockLayer(surfaces);
  const layout = hall({ racks: [rack("A", "pallet")] });
  const slots = layoutSlots(layout).slots.slice(0, 2);
  stock.set(slots.map((slot) => ({ slot })), [], new Set([slots[0].code]));

  try {
    const meshes = [];
    stock.group.traverse((object) => {
      if (object.isInstancedMesh) meshes.push(object);
    });
    const by = (name) => meshes.filter((mesh) => surfaces.surfaceOf(mesh.material) === name);
    const cartons = by("cardboard");
    assert.equal(cartons.length, 2, "cutiile pline și cele estompate");
    assert.equal(cartons[0].material, stock.cartonMaterial);
    assert.ok(cartons[1].material.transparent);
    assert.ok(by("palletWood").every((mesh) => mesh.material.projection === "grain"), "fibra lemnului pe lungimea scândurii");
    assert.equal(by("palletWood").length, 2);
    assert.equal(by("palletBlock").length, 4, "calupurile (de aproape) și paletul ca bloc (de departe), pline și estompate");
    assert.equal(by("label").length, 2);
    assert.equal(by("tape").length, 2);
  } finally {
    stock.dispose();
    surfaces.dispose();
  }
});

test("fantomele urmează materialul când i se schimbă texturile", () => {
  const material = new SurfaceMaterial({ color: 0x1d4ed8 });
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(), material);
  const group = new THREE.Group().add(mesh);
  const ghosts = createGhosts();

  ghosts.fade([group]);
  assert.equal(mesh.material.map, null);
  ghosts.restore();
  material.map = new THREE.Texture();
  material.needsUpdate = true;
  ghosts.fade([group]);
  assert.equal(mesh.material.map, material.map, "fantoma are textura nouă");
  assert.ok(mesh.material.transparent && mesh.material.opacity < 0.2);
  assert.ok(mesh.material instanceof SurfaceMaterial, "și așezarea ei în metri");
  ghosts.dispose();
  assert.equal(mesh.material, material);
  material.map.dispose();
  mesh.geometry.dispose();
});
