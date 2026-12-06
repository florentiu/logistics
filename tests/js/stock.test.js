// Stocul de pe rafturi pe tot depozitul (web/src/three/warehouse/stock/stock.ts): câteva piese desenate oricâte
// locații ar fi, decupate pe celule și cu detaliul după pixelii de pe ecran; căutarea doar împarte marfa între plină și
// estompată. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import * as THREE from "../../web/node_modules/three/build/three.module.js"; // același three.js ca modulele din web/
import { SHADOW_ONLY } from "../../web/src/three/warehouse/core/kit.ts";
import { createStockLayer } from "../../web/src/three/warehouse/stock/stock.ts";
import { layoutSlots, loadPieces, normalizeLayout } from "../../web/src/warehouse/layout.ts";
import { scaleLayout } from "../../web/src/dev/demo-layout.ts";

const seen = new THREE.Layers(); // camera scenei: stratul 0

/** Ce desenează camera scenei: piesele vizibile, cu câte instanțe are fiecare (un apel de desenare pe piesă). */
function drawn(stock) {
  const meshes = [];
  stock.group.traverseVisible((object) => {
    if (object.isInstancedMesh && object.layers.test(seen) && object.count > 0) meshes.push(object);
  });
  return meshes;
}

const camera = new THREE.PerspectiveCamera(36, 16 / 9, 0.1, 20_000);

function look(stock, from, to, height = 1_080) {
  camera.position.set(...from);
  camera.lookAt(...to);
  camera.updateMatrixWorld();
  return stock.update(camera, height);
}

const items = (slots) => slots.map((slot) => ({ slot, color: 0x2563eb, fill: null }));

test("marfa se desenează în câteva piese pe tot depozitul: tot atâtea pentru 20 sau 20.000 de locații", () => {
  const { slots } = layoutSlots(normalizeLayout(scaleLayout(1_000))); // 24.000 de locații
  const stock = createStockLayer();
  try {
    for (const count of [20, 20_000]) {
      stock.set(items(slots.slice(0, count)), []);
      look(stock, [100, 40, -60], [150, 0, 200]); // de aproape, peste primele rânduri: toate treptele de detaliu
      const meshes = drawn(stock);
      assert.ok(meshes.length <= 7, `cutia, banda, etichetele, dungile, scândurile, calupurile, paletul ca bloc: ${meshes.length}`);
      look(stock, [500, 1_500, -1_500], [500, 0, 500]); // de departe: cutia și paletul ca bloc
      assert.equal(drawn(stock).length, 2, `${count} de locații, de departe`);
    }
  } finally {
    stock.dispose();
  }
});

test("de foarte departe, unde eticheta ar avea sub un pixel, rămân cutia și paletul ca bloc", () => {
  const { slots } = layoutSlots(normalizeLayout(scaleLayout(40)));
  const pallets = slots.flatMap((slot) => loadPieces(slot)).length;
  const stock = createStockLayer();
  try {
    stock.set(items(slots), []);
    // eticheta are cel mult 0,22 m: pe 1.080 px, cu 36°, are un pixel la 0,22 × 1.080 / (2 tan 18°) ≈ 366 m
    look(stock, [5, 200, -200], [5, 0, 50]); // vreo 300 m: etichetele, nu și piesele paletului
    const middle = Object.fromEntries(drawn(stock).map((mesh) => [mesh.name, mesh.count]));
    assert.deepEqual(Object.keys(middle).sort(), ["body", "label", "stripe", "whole"]);
    assert.equal(middle.label, 2 * pallets);

    look(stock, [5, 600, -600], [5, 0, 50]); // vreo 870 m
    const far = Object.fromEntries(drawn(stock).map((mesh) => [mesh.name, mesh.count]));
    assert.deepEqual(far, { body: pallets, whole: pallets });
    assert.equal(look(stock, [5, 600, -600], [5, 0, 50]), false, "tot de acolo: nimic de schimbat");
  } finally {
    stock.dispose();
  }
});

test("căutarea împarte marfa între plină și estompată, iar umbra rămâne doar a celei pline", () => {
  const { slots } = layoutSlots(normalizeLayout(scaleLayout(4)));
  const pallets = (list) => list.flatMap((slot) => loadPieces(slot)).length;
  const stock = createStockLayer();
  const shadows = () => {
    let pieces = 0;
    stock.group.traverseVisible((object) => {
      if (object.isInstancedMesh && object.castShadow && !object.layers.test(seen)) pieces += object.count;
    });
    return pieces;
  };
  try {
    stock.set(items(slots), []);
    look(stock, [5, 6, -10], [5, 1, 8]);
    const all = pallets(slots);
    assert.equal(shadows(), 2 * all, "cutia și paletul, ca blocuri care doar fac umbră");

    const found = slots.slice(0, 10);
    stock.setFilter(new Set(found.map((slot) => slot.code)));
    look(stock, [5, 6, -10], [5, 1, 8]);
    const bodies = drawn(stock).filter((mesh) => mesh.name === "body");
    assert.deepEqual(bodies.map((mesh) => [mesh.material.transparent, mesh.count]), [[false, pallets(found)], [true, all - pallets(found)]]);
    assert.equal(shadows(), 2 * pallets(found));

    stock.setFilter(null);
    look(stock, [5, 6, -10], [5, 1, 8]);
    assert.deepEqual(drawn(stock).filter((mesh) => mesh.name === "body").map((mesh) => mesh.count), [all]);
  } finally {
    stock.dispose();
  }
});

test("piesele care doar fac umbră nu se decupează după camera scenei: umbra unei cutii din afara cadrului poate cădea în el", () => {
  const { slots } = layoutSlots(normalizeLayout(scaleLayout(4)));
  const stock = createStockLayer();
  try {
    stock.set(items(slots), []);
    look(stock, [5, 6, -10], [5, 6, -100]); // cu spatele la marfă
    assert.equal(drawn(stock).length, 0);
    let shadows = 0;
    stock.group.traverseVisible((object) => {
      if (object.isInstancedMesh && object.layers.isEnabled(SHADOW_ONLY)) shadows += object.count;
    });
    assert.equal(shadows, 2 * slots.flatMap((slot) => loadPieces(slot)).length);
  } finally {
    stock.dispose();
  }
});
