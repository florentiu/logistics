// Rafturile depozitului desenate în loturi (web/src/three/warehouse/racks/racks.ts): câte o piesă pe material pentru
// tot depozitul, oricâte rânduri ar fi, decupate după cameră și cu detaliul cât se vede. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import * as THREE from "../../web/node_modules/three/build/three.module.js"; // același three.js ca modulele din web/
import { createRackLayer } from "../../web/src/three/warehouse/racks/racks.ts";
import { normalizeLayout } from "../../web/src/warehouse/layout.ts";
import { scaleLayout, typesLayout } from "../../web/src/dev/demo-layout.ts";

/** E obiectul în grupul dat (el sau un părinte al lui)? */
function within(object, group) {
  for (let at = object; at; at = at.parent) if (at === group) return true;
  return false;
}

/** Piesele desenate ale structurii (fără plăcuțe): fiecare e un apel de desenare pe trecere. */
function structureDraws(layer) {
  let draws = 0;
  layer.group.traverse((object) => {
    if (object.isMesh && !within(object, layer.signs)) draws++;
  });
  return draws;
}

/** Triunghiurile structurii care s-ar desena acum: ale instanțelor vizibile din loturi, cu geometria lor de acum. */
function drawnTriangles(layer) {
  let triangles = 0;
  layer.group.traverse((object) => {
    if (!object.isBatchedMesh) return;
    for (let i = 0; i < object.instanceCount; i++) {
      if (object.getVisibleAt(i)) triangles += object.getGeometryRangeAt(object.getGeometryIdAt(i)).count / 3;
    }
  });
  return triangles;
}

/** Rafturile tuturor felurilor (typesLayout), de `copies` ori, unele după altele pe x. */
function everyType(copies) {
  const types = normalizeLayout(typesLayout()).racks;
  return Array.from({ length: copies }, (_, copy) =>
    types.map((rack) => ({ ...rack, id: `${rack.id}-${copy}`, row: `${rack.row}${copy}`, x: rack.x + copy * 40_000 })),
  ).flat();
}

const camera = new THREE.PerspectiveCamera(36, 16 / 9, 0.1, 20_000);

/** Camera în `from`, privind spre `to` (m); apoi rafturile se potrivesc ei, pentru un desen înalt de 1.080 px. */
function look(layer, from, to) {
  camera.position.set(...from);
  camera.lookAt(...to);
  camera.updateMatrixWorld();
  return layer.update(camera, 1_080);
}

test("rafturile se desenează în loturi: aceleași câteva piese pentru 2 sau 2.000 de rânduri, oricare le-ar fi felul", () => {
  const layer = createRackLayer();
  try {
    layer.set(normalizeLayout(scaleLayout(2)).racks);
    const pallet = structureDraws(layer);
    assert.ok(pallet > 0 && pallet <= 4, `paletizarea: stâlpii, contravântuirile, grinzile, polițele (${pallet})`);
    layer.set(normalizeLayout(scaleLayout(2_000)).racks);
    assert.equal(structureDraws(layer), pallet);
    layer.group.traverse((object) => {
      if (object.isBatchedMesh) assert.equal(object.instanceCount, 2_000, "câte o instanță pe raft, în fiecare lot");
    });

    layer.set(everyType(1));
    const mixed = structureDraws(layer);
    layer.set(everyType(50));
    assert.equal(structureDraws(layer), mixed, "toate felurile de raft, de 50 de ori: tot atâtea piese");
  } finally {
    layer.dispose();
  }
});

test("de aproape, rafturile întregi; de unde piesele subțiri ar avea sub un pixel, fără ele; în afara cadrului, nimic", () => {
  const layer = createRackLayer();
  try {
    layer.set(normalizeLayout(scaleLayout(40)).racks); // un bloc: 20 de perechi, cam 11 × 100 m
    assert.equal(look(layer, [-8, 6, -20], [10, 2, 40]), true);
    const near = drawnTriangles(layer);
    assert.ok(near > 0);
    assert.equal(look(layer, [-8, 6, -20], [10, 2, 40]), false, "tot de acolo: nimic de schimbat");

    look(layer, [10, 900, -1_400], [10, 0, 50]);
    const far = drawnTriangles(layer);
    assert.ok(far > 0 && far < near * 0.75, `de departe, fără contravântuiri: ${far} din ${near}`);

    look(layer, [10, 6, -20], [10, 6, -200]); // cu spatele la rafturi
    assert.equal(drawnTriangles(layer), 0);
  } finally {
    layer.dispose();
  }
});

test("rândul ales se desenează separat, întreg, iar restul e ce estompează vederea, fără plăcuța lui", () => {
  const layer = createRackLayer();
  const racks = normalizeLayout(scaleLayout(6)).racks;
  try {
    layer.set(racks);
    look(layer, [-8, 6, -20], [10, 2, 10]);
    const all = drawnTriangles(layer);
    const draws = structureDraws(layer);

    layer.setFront(racks[2].id);
    const alone = structureDraws(layer) - draws; // piesele lui, în afara loturilor
    assert.ok(alone > 0);
    assert.ok(drawnTriangles(layer) < all, "în loturi nu se mai desenează");
    const behind = layer.behind();
    assert.ok(behind.some((object) => object.isBatchedMesh), "loturile, cu toți ceilalți");
    assert.ok(behind.some((object) => within(object, layer.signs) && object.isInstancedMesh), "și plăcuțele lor");

    layer.setFront(null);
    assert.equal(structureDraws(layer), draws);
    look(layer, [-8, 6, -20], [10, 2, 10]);
    assert.equal(drawnTriangles(layer), all);
  } finally {
    layer.dispose();
  }
});

/** Plăcuțele desenate: ce e în grupul lor și se vede, cu instanțele fiecărei piese (un apel de desenare pe piesă). */
function signDraws(layer) {
  const drawn = [];
  layer.signs.traverseVisible((object) => {
    if (object.isMesh) drawn.push(object);
  });
  return drawn;
}

/** Mijlocul plăcuței rândului cu indicele dat, în lume. */
function boardCenter(layer, index) {
  const [boards] = layer.signTargets();
  const matrix = new THREE.Matrix4();
  boards.getMatrixAt(index, matrix);
  return new THREE.Vector3().setFromMatrixPosition(matrix);
}

test("plăcuțele: o singură piesă pentru toate rândurile, iar textul, într-un lot, doar unde literele au măcar 2 pixeli", () => {
  const layer = createRackLayer();
  try {
    layer.set(normalizeLayout(scaleLayout(2_000)).racks);
    const boards = signDraws(layer).filter((object) => object.isInstancedMesh);
    assert.equal(boards.length, 1);
    assert.equal(boards[0].count, 2_000, "plăcuța fiecărui rând");

    look(layer, [-8, 6, -20], [10, 2, 40]); // de aproape, la începutul primului bloc
    const near = layer.labelled();
    assert.ok(near.length > 0, "codurile rândurilor din apropiere");
    assert.ok(near.length < 2_000, "nu și ale celor de departe");
    assert.ok(signDraws(layer).length <= 3, `plăcuțele și textul: ${signDraws(layer).length} apeluri`);
    // literele au 0,21 m: pe 1.080 px, cu 36°, au 2 pixeli la 0,21 × 1.080 / (2 tan 18° × 2) ≈ 175 m
    for (const row of near) {
      const index = Number.parseInt(row, 36);
      assert.ok(boardCenter(layer, index).distanceTo(camera.position) < 180, `rândul ${row}`);
    }

    look(layer, [500, 1_500, -1_500], [500, 0, 500]); // de departe: fără text
    assert.deepEqual(layer.labelled(), []);
  } finally {
    layer.dispose();
  }
});

test("un clic pe plăcuță alege rândul; în plimbare, plăcuțele coboară la ochi, apoi urcă la loc", () => {
  const racks = normalizeLayout(scaleLayout(6)).racks;
  const layer = createRackLayer();
  try {
    layer.set(racks);
    layer.group.updateMatrixWorld(true);
    for (const [index, { id, row }] of racks.entries()) {
      const center = boardCenter(layer, index);
      const from = center.clone().add(new THREE.Vector3(5, 0, 0)); // din prelungirea rândului, spre capătul lui
      const [hit] = new THREE.Raycaster(from, center.clone().sub(from).normalize()).intersectObjects(layer.signTargets(), false);
      assert.deepEqual(layer.signAt(hit), { type: "rack", id, row });
    }
    const top = boardCenter(layer, 0).y;
    assert.ok(top > 4);
    layer.lowerSigns(1.95);
    assert.ok(Math.abs(boardCenter(layer, 0).y - 1.95) < 1e-6, "la ochi (matricile plăcilor sunt pe 32 de biți)");
    layer.lowerSigns(null);
    assert.equal(boardCenter(layer, 0).y, top);
  } finally {
    layer.dispose();
  }
});

test("rândul ales își are plăcuța separat, cu textul ei; celelalte rămân în spate, fără text", () => {
  const racks = normalizeLayout(scaleLayout(6)).racks;
  const layer = createRackLayer();
  try {
    layer.set(racks);
    look(layer, [-8, 6, -20], [10, 2, 10]);
    assert.equal(layer.labelled().length, racks.length);
    layer.setFront(racks[2].id);
    assert.deepEqual(layer.labelled(), [racks[2].row]);
    const front = signDraws(layer).filter((object) => !object.isInstancedMesh && object.userData.entity);
    assert.deepEqual(front.map((object) => object.userData.entity.id), [racks[2].id], "plăcuța lui, de ales cu un clic");
    layer.setFront(null);
    look(layer, [-8, 6, -20], [10, 2, 10]);
    assert.equal(layer.labelled().length, racks.length);
  } finally {
    layer.dispose();
  }
});
