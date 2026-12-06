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
    assert.equal(layer.signs.children.length, 200, "plăcuța fiecărui rând");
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
    const signs = behind.filter((object) => within(object, layer.signs));
    assert.equal(signs.length, racks.length - 1);
    assert.ok(signs.every((sign) => sign.userData.entity.id !== racks[2].id));

    layer.setFront(null);
    assert.equal(structureDraws(layer), draws);
    look(layer, [-8, 6, -20], [10, 2, 10]);
    assert.equal(drawnTriangles(layer), all);
  } finally {
    layer.dispose();
  }
});
