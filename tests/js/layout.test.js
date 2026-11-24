// Configurația depozitului în browser (Assets/three/warehouse): locațiile, regulile (aceleași
// mesaje ca LayoutValidator din server) și schimbările din editor. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import { layoutSlots, normalizeLayout, rackFootprint } from "../../src/Logistics.Web/Assets/three/warehouse/layout.js";
import { locationCount, structureIssues, validate } from "../../src/Logistics.Web/Assets/three/warehouse/rules.js";
import {
  addClass, freeRows, generateRows, move, pairRack, removeClass, rotateRack,
} from "../../src/Logistics.Web/Assets/three/warehouse/edit.js";

const fixture = JSON.parse(readFileSync(new URL("../Support/fixtures/warehouse-layout.json", import.meta.url), "utf8"));

/** Hala de 30 × 20 m, cu rafturile date (ca în WarehouseLayoutTest din C#). */
const hall = (...racks) => ({ version: 1, building: { length: 30_000, width: 20_000, height: 8_000 }, racks, zones: [], docks: [], equipment: [], storageClasses: [] });

/** 3 coloane de 1,8 m × 2 niveluri, adânc de 1 m, colțul la (3 m, 4 m), fața spre nord. */
const rack = (row, extra = {}) => ({
  id: `rack-${row}`, row, type: "pallet", x: 3_000, z: 4_000, rotation: 0, depth: 1_000, height: 3_500, numbering: "reverse",
  bays: [1800, 1800, 1800].map((width) => ({ width })), levels: [{ elevation: 150 }, { elevation: 1650 }], storageClass: null, skip: [], ...extra,
});

const pair = () => ({
  ...hall(rack("A"), rack("B", { z: 5_000, rotation: 180, numbering: "forward" })),
  zones: [{ id: "rec", kind: "receiving", name: "RECEPȚIE", x: 20_000, z: 1_000, length: 6_000, width: 5_000 }],
  docks: [{ id: "d1", number: 1, wall: "E", offset: 5_000, width: 3_500 }],
});

const messages = (issues) => issues.map((issue) => [issue.field, issue.message]);

test("depozitul demo e bun de publicat și dă locațiile din fixture, ca serverul", () => {
  assert.deepEqual(validate(fixture.layout), []);
  assert.deepEqual(layoutSlots(normalizeLayout(fixture.layout)).slots.map((s) => s.code), fixture.locations);
  assert.equal(locationCount(fixture.layout), 288);
});

test("două rafturi spate în spate, cu culoarele libere, sunt bune", () => {
  assert.deepEqual(validate(pair()), []);
});

test("structura: coduri, rânduri unice, niveluri care urcă, clase existente", () => {
  const layout = hall(
    rack("a1"),
    rack("B"),
    rack("B", { id: "rack-B2", levels: [{ elevation: 1500 }, { elevation: 1000 }] }),
    rack("C", { storageClass: "nu-exista" }),
  );
  const found = messages(structureIssues(layout));
  assert.deepEqual(found.filter(([field]) => field.startsWith("racks[0]")), [["racks[0].row", "Codul rândului are 1–4 litere mari sau cifre (A, B2, R01)."]]);
  assert.ok(found.some(([f, m]) => f === "racks[2]" && m === "Rândul B apare de două ori."));
  assert.ok(found.some(([f, m]) => f === "racks[2].levels" && m === "Nivelurile urcă de jos în sus și rămân sub capătul stâlpilor."));
  assert.ok(found.some(([f, m]) => f === "racks[3].storageClass" && m === "Rândul C are o clasă de marfă care nu mai există."));
});

test("un document neîntreg e refuzat fără să se strice regulile", () => {
  assert.deepEqual(messages(validate({ building: { length: 30_000, width: 20_000, height: 8_000 }, racks: [null] })),
    [["layout", "Configurația nu e întreagă: lipsesc părți din document."]]);
});

test("așezarea: în hală, fără suprapuneri, nu peste zone libere, cu culoar", () => {
  const layout = {
    ...hall(
      rack("A", { x: 28_000 }),
      rack("B", { z: 8_000 }),
      rack("C", { z: 8_500 }),
      rack("D", { z: 17_000, rotation: 180 }),
      rack("E", { x: 15_000, z: 6_000 }),
    ),
    zones: [{ id: "rec", kind: "receiving", name: "RECEPȚIE", x: 14_000, z: 5_500, length: 6_000, width: 3_000 }],
  };
  const found = messages(validate(layout));
  for (const expected of [
    ["racks[0]", "Rândul A iese din hală."],
    ["racks[1]", "Rândul B se suprapune cu rândul C."],
    ["racks[4]", "Rândul E e peste zona „RECEPȚIE”."],
    ["racks[3]", "În fața rândului D nu încape culoarul de 2,5 m: e prea aproape de perete."],
  ]) assert.ok(found.some(([f, m]) => f === expected[0] && m === expected[1]), `lipsește ${expected[1]}`);
});

test("un raft peste un stâlp sau fără culoarul cerut e refuzat", () => {
  assert.ok(messages(validate(hall(rack("A", { x: 0, z: 0, rotation: 180 })))).some(([, m]) => m === "Rândul A e peste un stâlp al halei."));
  const narrow = { ...hall(rack("A", { rotation: 180 }), rack("B", { z: 4_000 + 1_000 + 2_600 })), minAisle: 3_000 };
  const found = messages(validate(narrow));
  assert.ok(found.some(([f, m]) => f === "racks[0]" && m === "În fața rândului A nu încape culoarul de 3 m: e prea aproape de rândul B."));
  assert.ok(found.some(([f, m]) => f === "racks[1]" && m === "În fața rândului B nu încape culoarul de 3 m: e prea aproape de rândul A."));
});

test("rampele stau pe perete și nu se suprapun", () => {
  const layout = {
    ...pair(),
    docks: [
      { id: "d1", number: 1, wall: "E", offset: 5_000, width: 3_500 },
      { id: "d2", number: 2, wall: "E", offset: 7_000, width: 3_500 },
      { id: "d3", number: 3, wall: "N", offset: 29_500, width: 3_500 },
    ],
  };
  assert.deepEqual(messages(validate(layout)), [["docks[0]", "Rampele 1 și 2 se suprapun."], ["docks[2]", "Ușa rampei 3 iese din perete."]]);
});

test("rotirea păstrează mijlocul raftului", () => {
  const layout = hall(rack("A", { x: 10_000, z: 6_000 }));
  const before = rackFootprint(layout.racks[0]);
  const turned = rotateRack(layout, "rack-A", 90).racks[0];
  const after = rackFootprint(turned);
  assert.equal(turned.rotation, 90);
  assert.equal(after.x + after.length / 2, before.x + before.length / 2);
  assert.equal(after.z + after.width / 2, before.z + before.width / 2);
  assert.equal(rotateRack(rotateRack(rotateRack(rotateRack(layout, "rack-A"), "rack-A"), "rack-A"), "rack-A").racks[0].x, 10_000);
});

test("perechea spate în spate are culoarul ei și coloana 01 la același capăt", () => {
  const { layout, id } = pairRack(hall(rack("A", { z: 6_000 })), "rack-A");
  const partner = layout.racks.find((r) => r.id === id);
  assert.deepEqual([partner.row, partner.rotation, partner.numbering, partner.z], ["B", 180, "forward", 6_000 + 1_000 + 100]);
  assert.deepEqual(validate(layout), []);
  const slots = layoutSlots(normalizeLayout(layout)).byCode;
  assert.equal(slots.get("A-01-1").x.toFixed(3), slots.get("B-01-1").x.toFixed(3)); // același capăt
});

test("generatorul face perechi spate în spate cu culoare, bune de publicat", () => {
  const empty = { ...hall(), building: { length: 60_000, width: 40_000, height: 10_000 } };
  const { layout, ids } = generateRows(empty, {
    x: 3_000, z: 4_000, rows: 6, bays: 12, bayWidth: 2_700, depth: 1_100, levels: 5, firstLevel: 150, pitch: 1_500, aisle: 3_000,
  });
  assert.equal(ids.length, 6);
  assert.deepEqual(layout.racks.map((r) => [r.row, r.rotation]), [["A", 0], ["B", 180], ["C", 0], ["D", 180], ["E", 0], ["F", 180]]);
  assert.equal(layout.racks[1].z - layout.racks[0].z, 1_100 + 100);
  assert.equal(layout.racks[2].z - layout.racks[1].z, 1_100 + 3_000);
  assert.equal(layout.zones.filter((z) => z.kind === "aisle").length, 4); // nord, între perechi (2), sud
  assert.deepEqual(validate({ ...layout, minAisle: 3_000 }), []);
  assert.equal(locationCount(layout), 6 * 12 * 5);
  // coloana 01 spre est (capătul cu calea principală, implicit), la toate
  const slots = layoutSlots(normalizeLayout(layout)).byCode;
  assert.ok(slots.get("A-01-1").x > slots.get("A-12-1").x);
  assert.ok(slots.get("B-01-1").x > slots.get("B-12-1").x);
});

test("generatorul de-a lungul lui z și rândurile libere după cele folosite", () => {
  const start = hall(rack("A"), rack("C", { z: 12_000 }));
  assert.deepEqual(freeRows(start, 3), ["B", "D", "E"]);
  assert.deepEqual(freeRows({ ...hall(), racks: [] }, 1, "Z"), ["Z"]);
  assert.deepEqual([...freeRows({ ...hall(), racks: [] }, 2, "Z")], ["Z", "AA"]);
  const { layout } = generateRows({ ...hall(), building: { length: 40_000, width: 30_000, height: 8_000 } }, {
    x: 4_000, z: 3_000, rows: 2, bays: 5, bayWidth: 1_800, depth: 1_000, levels: 3, direction: "z", aisle: 2_500,
  });
  assert.deepEqual(layout.racks.map((r) => r.rotation), [90, 270]);
  assert.deepEqual(validate(layout), []);
});

test("rampele alunecă pe peretele lor; o clasă scoasă pleacă și de pe rânduri", () => {
  const moved = move(pair(), ["d1", "rack-A"], 500, 1_000);
  assert.equal(moved.docks[0].offset, 6_000); // peretele de est: doar pe z
  assert.deepEqual([moved.racks[0].x, moved.racks[0].z], [3_500, 5_000]);

  const { layout, id } = addClass(pair());
  const assigned = { ...layout, racks: layout.racks.map((r) => ({ ...r, storageClass: id, levels: r.levels.map((l) => ({ ...l, storageClass: id })) })) };
  const cleared = removeClass(assigned, id);
  assert.deepEqual(validate(cleared), []);
  assert.ok(cleared.racks.every((r) => r.storageClass === null && r.levels.every((l) => l.storageClass === undefined)));
});
