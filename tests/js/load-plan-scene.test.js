// Scena 3D a simulărilor de încărcare (web/src/three/cargo): containerul și semiremorca, cu peretele dinspre
// privitor ascuns, și marfa desenată ca în depozit, cu instanțe. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import * as THREE from "../../web/node_modules/three/build/three.module.js"; // același three.js ca modulele din web/
import { createContainer, FLOOR } from "../../web/src/three/cargo/container.ts";
import { createTrailer } from "../../web/src/three/cargo/trailer.ts";
import { createGoods, piecesOf } from "../../web/src/three/cargo/goods.ts";
import { TRUCK_FLOOR } from "../../web/src/three/warehouse/equipment/truck.ts";
import { createKit, release } from "../../web/src/three/warehouse/core/kit.ts";
import { createSurfaces } from "../../web/src/three/warehouse/core/surfaces.ts";

const forty = { length: 11.998, width: 2.33, height: 2.655 }; // 40' HC, în m

/** Piesele care se pot ascunde (userData.live), după cum se văd acum. */
const shown = (body) => body.group.children.filter((child) => child.userData.live).map((child) => child.visible);

test("containerul: capătul închis spre +x, ușile spre -x, peretele dinspre privitor și acoperișul se ascund", () => {
  const kit = createKit();
  try {
    const dry = createContainer(kit, { ...forty, body: "dry" });
    assert.equal(dry.floor, FLOOR);
    assert.ok(dry.front > forty.length / 2 && dry.rear < -forty.length / 2, "încadrat de la uși la capăt");
    assert.ok(dry.height > FLOOR + forty.height);

    // pereții laterali (-z, +z), apoi acoperișul
    dry.setCutaway(1);
    assert.deepEqual(shown(dry), [true, false, false], "privit dinspre +z: peretele de acolo și acoperișul, ascunse");
    dry.setCutaway(-1);
    assert.deepEqual(shown(dry), [false, true, false]);
    dry.setCutaway(null);
    assert.deepEqual(shown(dry), [true, true, true], "închis: tot");

    const reefer = createContainer(kit, { ...forty, body: "reefer" });
    assert.ok(reefer.front > dry.front, "agregatul de frig iese în față");
    release(dry.group);
    release(reefer.group);
  } finally {
    kit.dispose();
  }
});

test("semiremorca: podeaua camionului, tractorul în față; la prelată, cea ascunsă e trasă spre capete", () => {
  const kit = createKit();
  try {
    const curtain = createTrailer(kit, { length: 13.62, width: 2.48, height: 2.65, body: "curtain" });
    assert.equal(curtain.floor, TRUCK_FLOOR);
    assert.ok(curtain.front > 13.62 / 2 + 2, "cabina tractorului, în fața semiremorcii");

    // pereții (-z, +z), prelata trasă (-z, +z), acoperișul
    curtain.setCutaway(1);
    assert.deepEqual(shown(curtain), [true, false, false, true, false]);
    curtain.setCutaway(null);
    assert.deepEqual(shown(curtain), [true, true, false, false, true]);
    release(curtain.group);
  } finally {
    kit.dispose();
  }
});

test("marfa: un palet se vede ca un bloc de cutii pe paletul EUR; o cutie fără palet, întreagă", () => {
  const size = { L: 12, W: 2.33 };
  const pallet = piecesOf({ x: 0, y: 0, z: 0, l: 1_200, w: 800, h: 1_000, item: { kind: "pallet" } }, size);
  assert.ok(pallet.pallet, "paletul de sub cutii");
  assert.equal(pallet.cartons.length, 3 * 3 * 3, "40 × 30 × 30 cm, cât încap pe 1,2 × 0,8 m și 0,86 m de marfă");
  assert.ok(pallet.cartons.every((carton) => carton.y > 0.144), "cutiile stau pe palet");
  assert.equal(pallet.cartons.filter((carton) => carton.top).length, 9, "banda, pe rândul de sus");
  assert.equal(pallet.cartons.reduce((n, carton) => n + carton.outer.length, 0), 2 * 9, "etichetele, pe fețele care se văd");
  // capătul spre +x: bucata de la x = 0 (lângă capăt) are mijlocul aproape de +L/2
  assert.ok(Math.abs(pallet.pallet.x - (size.L / 2 - 0.6)) < 1e-9);

  const box = piecesOf({ x: 0, y: 0, z: 0, l: 600, w: 400, h: 400, item: { kind: "box" } }, size);
  assert.equal(box.pallet, null);
  assert.equal(box.cartons.length, 1);
});

test("marfa desenată cu instanțe: câte o țintă pe bucată și aceleași instanțe când o bucată doar se mută", () => {
  const surfaces = createSurfaces();
  const goods = createGoods(surfaces);
  const item = { kind: "pallet" };
  const boxes = [
    { x: 0, y: 0, z: 0, l: 1_200, w: 800, h: 1_000, item },
    { x: 1_200, y: 0, z: 0, l: 1_200, w: 800, h: 1_000, item },
  ];
  try {
    goods.set(boxes, () => "#2563eb", { L: 12, W: 2.33 });
    const hits = goods.hits;
    assert.equal(hits.count, 2, "câte o cutie nevăzută pe bucată, pentru mouse");
    const meshes = goods.group.children.length;
    assert.ok(goods.group.children.some((mesh) => mesh.instanceColor), "culoarea mărfii, pe instanțe");

    goods.set([boxes[0], { ...boxes[1], z: 900 }], () => "#2563eb", { L: 12, W: 2.33 });
    assert.equal(goods.hits, hits, "mutată: aceleași instanțe");
    assert.equal(goods.group.children.length, meshes);

    goods.set([boxes[0]], () => "#2563eb", { L: 12, W: 2.33 });
    assert.notEqual(goods.hits, hits, "alte numere de piese: instanțe noi");
    assert.equal(goods.hits.count, 1);
  } finally {
    goods.dispose();
    surfaces.dispose();
  }
});
