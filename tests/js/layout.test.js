// Configurația depozitului în browser (web/src/warehouse) și piesele scenei 3D (web/src/three/warehouse):
// locațiile, regulile (aceleași mesaje ca LayoutValidator din server) și schimbările din editor.
// node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync } from "node:fs";
import {
  MM, PALLET, buildingColumns, layoutSlots, loadPieces, normalizeLayout, piecesBounds, rackFootprint, walkObstacles,
} from "../../web/src/warehouse/layout.ts";
import { locationCount, structureIssues, validate } from "../../web/src/warehouse/layout-rules.ts";
import {
  addClass, addDock, freeRows, generateRows, keepLevel, move, pairRack, pasteItems, removeClass, retypeRack, rotateRack,
} from "../../web/src/warehouse/layout-edit.ts";
import { RACK_TYPES, rackTypes } from "../../web/src/warehouse/rack-types.ts";
import { scaleLayout, scaleStock } from "../../web/src/dev/demo-layout.ts";
import { EYE, createWalk } from "../../web/src/three/warehouse/navigation/walk.ts";
import { labelPoint, nearbySlots, slotIndex } from "../../web/src/three/warehouse/navigation/walk-labels.ts";
import { createHallColumns, createHallFloor, createRoofFrame } from "../../web/src/three/warehouse/hall/hall.ts";
import { createDock } from "../../web/src/three/warehouse/hall/dock.ts";
import { createRackLayer } from "../../web/src/three/warehouse/racks/racks.ts";
import { createHallShell, lampSpots, solidSpans, wallOpenings } from "../../web/src/three/warehouse/hall/shell.ts";
import { createGround, createZones } from "../../web/src/three/warehouse/hall/floor.ts";
import { FLOOR, SHADOW_ONLY, SOFT_EDGES, createKit, release } from "../../web/src/three/warehouse/core/kit.ts";
import { sceneText } from "../../web/src/three/warehouse/core/text.ts";
import { createEffects } from "../../web/src/three/warehouse/render/effects.ts";
import { Edges } from "../../web/src/three/warehouse/render/edges.ts";
import { QUALITY, deviceQuality } from "../../web/src/three/warehouse/render/quality.ts";
import { BACKGROUND_LINEAR, COLORS, EXPOSURE, GLOW_WHITE, GROUND_LINEAR } from "../../web/src/three/warehouse/core/palette.ts";
import { arrowGeometry, createPointers, pointerSpots } from "../../web/src/three/warehouse/stock/pointers.ts";
import { createFly, flySpeed } from "../../web/src/three/warehouse/navigation/fly.ts";
import { createGoodsHighlight, goodsBoxes, goodsOnRay } from "../../web/src/three/warehouse/stock/highlight.ts";
import { createGhosts } from "../../web/src/three/warehouse/stock/ghosts.ts";
import { createStockLayer, palletParts } from "../../web/src/three/warehouse/stock/stock.ts";
import { createSurfaces } from "../../web/src/three/warehouse/core/surfaces.ts";
import * as THREE from "../../web/node_modules/three/build/three.module.js"; // același three.js ca modulele din web/

const fixture = JSON.parse(readFileSync(new URL("../Support/fixtures/warehouse-layout.json", import.meta.url), "utf8"));

/** Hala de 30 × 20 m, cu rafturile date (ca în WarehouseLayoutTest din C#), întreagă, cum o are editorul. */
const hall = (...racks) => normalizeLayout({ version: 1, building: { length: 30_000, width: 20_000, height: 8_000 }, racks, zones: [], docks: [], equipment: [], storageClasses: [] });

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
  assert.equal(locationCount(normalizeLayout(fixture.layout)), 288);
});

test("depozitul generat pentru măsurat desenul e bun de publicat, cu stocul cerut, același la fiecare încărcare", () => {
  // 130 de rânduri: 65 de perechi, deci patru blocuri de câte 20 (ultimul pe jumătate), în hala lor
  const document = scaleLayout(130);
  assert.deepEqual(validate(document), []);
  const layout = normalizeLayout(document);
  assert.equal(layout.racks.length, 130);
  assert.equal(new Set(layout.racks.map((rack) => rack.row)).size, 130);
  assert.ok(layout.racks.every((rack) => rack.bays.length === 6 && rack.levels.length === 4));
  // culoarul din fața fiecărei perechi și cel de la începutul fiecărui bloc, marcate pe podea, ca din editor
  assert.equal(layout.zones.filter((zone) => zone.kind === "aisle").length, 65 + 4);

  const { slots } = layoutSlots(layout);
  assert.equal(slots.length, 130 * 24);
  const stock = scaleStock(layout, slots, 1_000);
  assert.equal(stock.occupied.length, 1_000);
  assert.equal(new Set(stock.occupied.map((item) => item.code)).size, 1_000);
  assert.deepEqual(scaleStock(layout, slots, 1_000), stock);
  assert.equal(scaleStock(layout, slots, 10 ** 6).occupied.length, slots.length, "cel mult o cutie pe locație");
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

test("fiecare fel de raft are limitele lui și aceleași coduri de locații, ca în server", () => {
  const bays = (count, width) => Array.from({ length: count }, () => ({ width }));
  const levels = (...elevations) => elevations.map((elevation) => ({ elevation }));
  const good = hall(
    rack("A", { type: "shelf", depth: 600, height: 1_300, bays: bays(3, 1_000), levels: levels(100, 500, 900) }),
    rack("B", { type: "floor", z: 7_500, depth: 1_200, height: 2_600, bays: bays(3, 1_300), levels: levels(0, 1_300) }),
    rack("C", { type: "cantilever", z: 11_500, depth: 1_000, height: 2_000, bays: bays(3, 1_500), levels: levels(300, 1_100) }),
  );
  assert.deepEqual(validate(good), []);
  const { slots } = layoutSlots(normalizeLayout(good));
  assert.deepEqual(slots.slice(0, 3).map((s) => s.code), ["A-01-1", "A-01-2", "A-01-3"]);
  assert.equal(locationCount(good), 21);
  assert.deepEqual([...new Set(slots.map((s) => s.type))], ["shelf", "floor", "cantilever"]);

  const bad = hall(
    rack("A", { type: "drive-in" }),
    rack("B", { type: "shelf", depth: 2_000, bays: bays(1, 3_500).concat(bays(1, 1_000)) }),
    rack("C", { type: "floor", height: 3_000, levels: Array.from({ length: 9 }, (_, l) => ({ elevation: 150 + l * 300 })) }),
    rack("D", { type: "cantilever", depth: 3_000, bays: bays(1, 4_000) }),
  );
  assert.deepEqual(messages(structureIssues(bad)), [
    ["racks[0].type", "Felul raftului nu e cunoscut."],
    ["racks[1].depth", "Polițele au cel mult 1,5 m adâncime."],
    ["racks[1].bays[0]", "O coloană de polițe are cel mult 3 m."],
    ["racks[2].levels", "La stivuirea la sol, primul nivel e pe podea (0 m)."],
    ["racks[2].levels", "La stivuirea la sol, cel mult 8 paleți unul peste altul."],
    ["racks[3].depth", "Brațele consolei au cel mult 2,5 m."],
    ["racks[3].bays[0]", "Stâlpii consolei sunt la cel mult 3 m unul de altul."],
  ]);
});

test("schimbarea felului dă măsurile lui, păstrează locul, rândul și locațiile; raftul rămâne bun", () => {
  const start = hall(rack("A", { skip: [{ column: 2, level: 2 }] }));
  for (const type of rackTypes) {
    const layout = retypeRack(start, "rack-A", type);
    const [r] = layout.racks;
    assert.equal(r.type, type);
    assert.deepEqual([r.x, r.z, r.row, r.rotation, r.bays.length, r.levels.length, r.skip.length], [3_000, 4_000, "A", 0, 3, 2, 1]);
    if (type !== "pallet") assert.equal(r.depth, RACK_TYPES[type].preset.depth); // același fel: nu se schimbă nimic
    assert.deepEqual(structureIssues(layout), [], type);
  }
  assert.deepEqual(retypeRack(start, "rack-A", "floor").racks[0].levels.map((l) => l.elevation), [0, 1_300]);
  assert.equal(retypeRack(start, "rack-A", "necunoscut"), start);
  assert.deepEqual(retypeRack(start, "rack-A", "pallet").racks[0], start.racks[0]);
  // la sol, cel mult 8 paleți: nivelurile în plus (și celulele lor) pleacă
  const tall = hall(rack("A", { height: 20_000, levels: Array.from({ length: 10 }, (_, l) => ({ elevation: 150 + l * 1_500 })), skip: [{ column: 1, level: 10 }] }));
  const floor = retypeRack(tall, "rack-A", "floor").racks[0];
  assert.deepEqual([floor.levels.length, floor.skip.length, floor.height], [8, 0, 7 * 1_300 + 1_300]);

  const generated = generateRows(hall(), { x: 3_000, z: 4_000, rows: 2, bays: 4, bayWidth: 1_300, depth: 1_200, levels: 3, firstLevel: 0, pitch: 1_300, type: "floor" });
  assert.deepEqual(generated.layout.racks.map((r) => [r.type, r.height]), [["floor", 3_900], ["floor", 3_900]]);
  assert.deepEqual(validate(generated.layout), []);
});

test("în locație se vede ce încape după felul raftului", () => {
  const slot = (type, width, depth, clearance) => ({ type, width, depth, clearance });
  // paletizare: doi paleți EUR pe o coloană de 1,8 m (câte unul la 0,9 m, ca la capacitate), cu marfa pe ei
  const pallets = loadPieces(slot("pallet", 1.8, 1.1, 1.2));
  assert.deepEqual(
    pallets.map((p) => [+p.x.toFixed(2), p.z, +p.y.toFixed(3), +p.w.toFixed(2), +p.h.toFixed(2), +p.d.toFixed(2), p.pallet.w, +p.pallet.d.toFixed(2)]),
    [[-0.45, 0, PALLET.h, 0.78, 0.81, 1.16, 0.8, 1.2], [0.45, 0, PALLET.h, 0.78, 0.81, 1.16, 0.8, 1.2]],
  );
  assert.equal(loadPieces(slot("pallet", 2.7, 1.1, 1.5)).length, 3);
  assert.equal(loadPieces(slot("pallet", 1.0, 1.1, 1.5)).length, 1);
  const shelf = loadPieces(slot("shelf", 1, 0.6, 0.4));
  assert.equal(shelf.length, 2); // două colete pe o poliță de 1 m, fără paleți
  assert.ok(shelf.every((p) => p.h <= 0.32 && p.d <= 0.52 && p.y === 0 && !p.pallet));
  const floor = loadPieces(slot("floor", 1.3, 3.6, 1.3));
  assert.deepEqual(floor.map((p) => Math.round(p.z * 100) / 100 + 0), [-1.2, 0, 1.2]); // trei paleți pe adâncimea locului
  assert.ok(floor.every((p) => p.y === PALLET.h && p.pallet.w <= 1.2 && p.pallet.d <= 1.2 && p.w < p.pallet.w));
  const [bundle] = loadPieces(slot("cantilever", 1.5, 1, 0.8));
  assert.deepEqual([+bundle.w.toFixed(2), +bundle.h.toFixed(2), +bundle.d.toFixed(2), bundle.pallet], [1.46, 0.4, 0.76, undefined]);
  // conturul locației cuprinde și paleții
  assert.deepEqual(Object.values(piecesBounds(slot("pallet", 1.8, 1.1, 1.2))).map((v) => +v.toFixed(3)), [0, 0, 1.7, 0.95, 1.2]);
});

test("sarcina pe locație: pe raft și pe nivel, în limite, păstrată când se schimbă nivelurile", () => {
  const loaded = hall(rack("A", { maxLoad: 1_000, levels: [{ elevation: 150 }, { elevation: 1_650, maxLoad: 600 }] }));
  assert.deepEqual(validate(loaded), []);
  const wrong = hall(rack("A", { maxLoad: 0, levels: [{ elevation: 150, maxLoad: 200_000 }, { elevation: 1_650 }] }));
  assert.deepEqual(messages(structureIssues(wrong)), [
    ["racks[0].maxLoad", "Sarcina pe locație e între 1 și 100.000 kg."],
    ["racks[0].levels[0]", "Sarcina pe locație e între 1 și 100.000 kg."],
  ]);
  assert.deepEqual(keepLevel({ elevation: 300 }, { elevation: 150, storageClass: "frig", maxLoad: 600 }), { elevation: 300, storageClass: "frig", maxLoad: 600 });
  assert.deepEqual(keepLevel({ elevation: 300 }, undefined), { elevation: 300 });
  // la alt fel de raft, nivelurile își păstrează sarcina
  assert.equal(retypeRack(loaded, "rack-A", "shelf").racks[0].levels[1].maxLoad, 600);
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

test("lipirile repetate păstrează configurația raftului și creează rânduri independente", () => {
  const source = rack("A", { skip: [{ column: 2, level: 1 }], maxLoad: 900 });
  let layout = { ...hall(source), building: { length: 30_000, width: 40_000, height: 8_000 } };
  const copied = [{ kind: "rack", item: source }];
  const target = { x: 16_000, z: 5_000 };
  for (let i = 0; i < 5; i++) {
    const pasted = pasteItems(layout, copied, target);
    const copy = pasted.layout.racks.at(-1);
    assert.deepEqual(pasted.ids, [copy.id]);
    assert.deepEqual({ ...copy, id: source.id, row: source.row, x: source.x, z: source.z }, source);
    assert.notEqual(copy.levels[0], source.levels[0]);
    layout = pasted.layout;
  }
  assert.deepEqual(layout.racks.map((r) => r.row), ["A", "B", "C", "D", "E", "F"]);
  assert.deepEqual([layout.racks[1].x, layout.racks[1].z], [13_300, 4_500]);
  assert.equal(new Set(layout.racks.map((r) => `${r.x}:${r.z}`)).size, layout.racks.length);
  assert.deepEqual(validate(layout), []);
});

test("lipirea unui grup păstrează distanțele și numerează separat rampa pe același perete", () => {
  const layout = {
    ...hall(rack("A")),
    zones: [{ id: "rack-2", kind: "staging", x: 4_000, z: 7_000, length: 1_000, width: 1_000 }],
    docks: [{ id: "d1", number: 999, wall: "E", offset: 5_000, width: 3_500 }],
    equipment: [{ id: "agv-1", kind: "agv", x: 3_000, z: 6_000, rotation: 90 }],
  };
  const items = Object.entries({ rack: layout.racks[0], zone: layout.zones[0], dock: layout.docks[0], equipment: layout.equipment[0] })
    .map(([kind, item]) => ({ kind, item }));
  const { layout: next, ids } = pasteItems(layout, items, { x: 23_000, z: 14_500 });
  const [, r] = next.racks;
  const [, z] = next.zones;
  const [, d] = next.docks;
  const [, e] = next.equipment;
  assert.deepEqual(ids, [r.id, z.id, d.id, e.id]);
  assert.ok(!ids.includes(layout.zones[0].id));
  assert.deepEqual([z.x - r.x, z.z - r.z, e.x - r.x, e.z - r.z], [1_000, 3_000, 0, 2_000]);
  assert.deepEqual([d.wall, d.number, d.offset, d.width], ["E", 1, 5_000 + r.z - 4_000, 3_500]);
  assert.deepEqual(validate(next), []);
});

test("o rampă nouă ia primul număr liber, pe peretele de est", () => {
  const layout = { ...hall(), docks: [{ id: "d1", number: 1, wall: "E", offset: 5_000, width: 3_500 }, { id: "d3", number: 3, wall: "E", offset: 9_500, width: 3_500 }] };
  const { layout: next, id } = addDock(layout);
  const dock = next.docks.find((d) => d.id === id);
  assert.deepEqual([dock.number, dock.wall, dock.offset], [2, "E", 14_000]);
  assert.equal(addDock(next).layout.docks.at(-1).number, 4);
  assert.equal(addDock(hall()).layout.docks[0].number, 1);
});

test("un raft copiat înainte de ștergerea clasei se lipește cu sarcina de pe nivel", () => {
  const source = rack("A", { storageClass: "frig", levels: [{ elevation: 150, storageClass: "frig", maxLoad: 600 }] });
  const layout = { ...hall(source), storageClasses: [{ id: "frig", name: "Frig", color: "#2563eb" }] };
  const items = [{ kind: "rack", item: source }];
  const result = pasteItems(removeClass(layout, "frig"), items);
  assert.equal(result.layout.racks[1].storageClass, null);
  assert.deepEqual(result.layout.racks[1].levels, [{ elevation: 150, storageClass: null, maxLoad: 600 }]);
  assert.deepEqual(validate(result.layout), []);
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

test("plimbarea: la ochii unui om, pornește dintr-un loc liber, merge și nu trece prin rafturi", () => {
  const layout = normalizeLayout(hall(rack("A"))); // raftul A: x 3–8,4 m, z 4–5 m
  assert.equal(walkObstacles(layout).filter((o) => o.minX === 3 && o.minZ === 4).length, 1);

  const camera = new THREE.PerspectiveCamera();
  const controls = { target: new THREE.Vector3(5, 0, 4.5), enabled: true, update() {} }; // privește chiar în raft
  camera.position.set(5, 20, 20);
  const keys = new EventTarget();
  let exited = 0;
  const walk = createWalk({ camera, controls, element: new EventTarget(), keys, onExit: () => exited++ });
  walk.start(layout);
  assert.equal(walk.active, true);
  assert.equal(controls.enabled, false);
  assert.equal(camera.position.y, EYE);
  const { x, z } = walk.state;
  assert.ok(!(x > 2.7 && x < 8.7 && z > 3.7 && z < 5.3), `pornește lângă raft, nu în el (${x.toFixed(2)}, ${z.toFixed(2)})`);

  // spre raft (cu fața spre el) nu trece de el, oricât ar merge
  walk.stop();
  walk.start(layout, { at: { x: 5, z: 2 }, facing: { x: 5, z: 4.5 } });
  const press = (code, type = "keydown") => keys.dispatchEvent(Object.assign(new Event(type), { code }));
  press("KeyW");
  for (let i = 0; i < 100; i++) walk.update(0.05); // 5 s de mers
  assert.ok(walk.state.z <= 4 - 0.3 + 1e-9 && walk.state.z > 3.5, `se oprește în fața raftului (z ${walk.state.z.toFixed(2)})`);
  press("KeyW", "keyup");
  press("ShiftLeft");
  press("KeyA"); // un pas în lături, de-a lungul raftului, alergând: cu fața spre sud, stânga e la est
  walk.update(0.5);
  assert.ok(Math.abs(walk.state.x - (5 + 1.8)) < 1e-6, `aleargă 1,8 m în 0,5 s (x ${walk.state.x.toFixed(2)})`);

  press("Escape");
  assert.equal(exited, 1);
  assert.equal(walk.active, false);
  assert.equal(controls.enabled, true);
  assert.deepEqual(camera.position.toArray(), [5, 20, 20]); // camera înapoi unde era
});

test("etichetele de plimbare: fixe pe fața raftului, pe grinda locației, doar cele din jurul omului", () => {
  const layout = normalizeLayout(hall(rack("A"), rack("B", { z: 5_000, rotation: 180, numbering: "forward" })));
  const { slots, byCode } = layoutSlots(layout);
  // A are fața spre nord (z mic): eticheta e la marginea de nord a raftului, sub grinda nivelului
  const a = labelPoint(byCode.get("A-01-2"));
  assert.ok(Math.abs(a.z - (4.5 - 0.5 - 0.01)) < 1e-9 && Math.abs(a.y - (1.65 - 0.07)) < 1e-9, `A-01-2: z ${a.z}, y ${a.y}`);
  // B are fața spre sud: eticheta e pe latura de sud
  assert.ok(Math.abs(labelPoint(byCode.get("B-01-1")).z - (5.5 + 0.5 + 0.01)) < 1e-9);
  assert.equal(labelPoint(byCode.get("A-01-1")).y, 0.12); // nivelul de jos: nu sub podea

  // din culoarul de nord se văd etichetele lui A, nu și ale lui B (de partea cealaltă, mai departe de 2 m)
  const near = nearbySlots(slots, 5.7, 2.5, { radius: 2 });
  assert.ok(near.length > 0 && near.every((slot) => slot.row === "A"));
  assert.equal(nearbySlots(slots, 5.7, 2.5, { radius: 50, max: 3 }).length, 3);
});

test("în plimbare, etichetele se caută doar în celulele din jurul omului, cu aceleași rezultate ca printre toate", () => {
  const { slots } = layoutSlots(normalizeLayout(scaleLayout(200))); // 4.800 de locații, pe vreo 60 × 200 m
  const index = slotIndex(slots);
  for (const [x, z] of [[10, 20], [40, 90], [-30, -30], [200, 200]]) {
    const around = index.around(x, z);
    assert.ok(around.length < slots.length / 4 || around.length === 0, `în jurul lui (${x}, ${z}): ${around.length}`);
    assert.deepEqual(nearbySlots(around, x, z).map((slot) => slot.code), nearbySlots(slots, x, z).map((slot) => slot.code));
  }
});

test("grinda de margine se sprijină pe stâlpi și își păstrează fața la exterior", () => {
  const kit = createKit();
  const { building } = hall();
  const structure = new THREE.Group().add(createHallColumns(kit, building, "N"), createHallColumns(kit, building, "S"), createRoofFrame(kit, building));

  try {
    for (const [z, dz] of [[-1, 1], [21, -1]]) {
      const direction = new THREE.Vector3(0, 0, dz);
      const faceAt = (x, y) => new THREE.Raycaster(new THREE.Vector3(x, y, z), direction, 0, 1.1)
        .intersectObject(structure, true).find(({ object }) => object.isMesh);

      for (const x of [0.08, 7.6, 29.92]) {
        for (const y of [7.95, 8.01, 8.04, 8.15, 8.34]) {
          const face = faceAt(x, y);
          assert.ok(face && Math.abs(face.distance - 1.04) < 0.001, `gol sau retragere la x=${x}, y=${y}, latura ${z}`);
        }
      }
      assert.ok(faceAt(3.9, 8.15), "grinda continuă între doi stâlpi");
      assert.ok(!faceAt(3.9, 7.95), "deschiderea de sub grindă rămâne liberă");
    }
  } finally {
    release(structure);
    kit.dispose();
  }
});

test("fermele sunt ale acoperișului, iar diagonalele lor leagă tălpile", () => {
  const kit = createKit();
  const shell = createHallShell(kit, hall());
  const direction = new THREE.Vector3(1, 0, 0);
  const hasSteel = (y, z) => new THREE.Raycaster(new THREE.Vector3(-1, y, z), direction, 0, 2)
    .intersectObject(shell.group.getObjectByName("roof"), true).some(({ object }) => object.isMesh);

  try {
    assert.ok(hasSteel(7.8, 0.2 + (20 - 0.4) / 12), "între cele două tălpi există o diagonală");
  } finally {
    release(shell.group);
    kit.dispose();
  }
});

test("conturul pieselor e al materialului: placa video îl citește din userData.edges", () => {
  const kit = createKit();
  try {
    const plain = kit.mesh(kit.box(1, 1, 1), 0x1d4ed8);
    const soft = kit.mesh(kit.box(1, 1, 1), 0x1d4ed8, { edges: SOFT_EDGES });
    assert.equal(plain.material.userData.edges, undefined); // implicit: contur plin
    assert.equal(soft.material.userData.edges, SOFT_EDGES);
    assert.notEqual(soft.material, plain.material); // aceeași culoare, alt contur: alt material
    assert.equal(kit.mesh(kit.box(2, 1, 1), 0x1d4ed8).material, plain.material);
    assert.equal(plain.children.length, 0); // nicio linie: conturul îl desenează render/edges.js
  } finally {
    kit.dispose();
  }
});

test("textul din scenă: din fonturile aplicației, pregătit oriunde ar fi, apoi doar în cadru, eliberat cu grupul", () => {
  const label = sceneText("STAȚII ÎNCĂRCARE", { size: 0.4, color: "#fbbf24", maxWidth: 3 });
  assert.match(label.font, /fonts\/IBMPlexSans-Bold\.woff$/); // nu de pe alte servere
  const code = sceneText("C-03-2", { size: 0.06, font: "mono" });
  assert.equal(code.font.endsWith("IBMPlexMono-Bold.woff"), true);
  // până sunt gata literele, textul n-are mărime: se desenează oriunde ar fi, ca să fie pregătit
  assert.equal(code.frustumCulled, false);
  code.dispatchEvent({ type: "synccomplete" }); // literele gata: textul are mărimea lor
  assert.equal(code.frustumCulled, true, "de acum, în afara cadrului nu se mai desenează");
  assert.equal(label.userData.live, true); // nu se unește cu piesele statice (bake)
  assert.equal(label.geometry.userData.owned, true); // release() o eliberează
  assert.equal(label.material.userData.owned, true);
});

test("calitatea redusă, pe tablete: fără ocluzia ambientală, mai puțini pixeli, umbre mai mici; contururile rămân", () => {
  const media = (coarse) => (query) => ({ matches: coarse && query === "(pointer: coarse)" });
  assert.equal(deviceQuality(media(true)), "low"); // ecranul tactil e dispozitivul principal
  assert.equal(deviceQuality(media(false)), "high");
  assert.equal(deviceQuality(null), "high"); // fără matchMedia
  assert.ok(QUALITY.low.pixelRatio < QUALITY.high.pixelRatio && QUALITY.low.shadowMap < QUALITY.high.shadowMap);

  const scene = new THREE.Scene();
  const camera = new THREE.PerspectiveCamera();
  const high = createEffects(scene, camera, QUALITY.high);
  const low = createEffects(scene, camera, QUALITY.low);
  assert.equal(high.passes.length, 2);
  assert.equal(low.passes.length, 1);
  assert.ok(low.passes[0] instanceof Edges);
  assert.equal(high.passes.at(-1), high.edges, "contururile la sfârșit; scena le oprește cu texturile");
  for (const pass of [...high.passes, ...low.passes]) pass.dispose();
});

test("fundalul, terenul și albul lămpilor ies pe ecran cum trebuie, după tone mapping-ul de la sfârșit", () => {
  // ACESFilmicToneMapping din three.js (tonemapping_pars_fragment), apoi culoarea pentru ecran (sRGB)
  const times = (m, v) => m.map((row) => row[0] * v[0] + row[1] * v[1] + row[2] * v[2]);
  const IN = [[0.59719, 0.35458, 0.04823], [0.076, 0.90834, 0.01566], [0.0284, 0.13383, 0.83777]];
  const OUT = [[1.60475, -0.53108, -0.07367], [-0.10208, 1.10813, -0.00605], [-0.00327, -0.07276, 1.07602]];
  const fit = (x) => (x * (x + 0.0245786) - 0.000090537) / (x * (0.983729 * x + 0.432951) + 0.238081);
  const srgb = (x) => (x <= 0.0031308 ? 12.92 * x : 1.055 * x ** (1 / 2.4) - 0.055);
  const onScreen = (linear) => {
    const mapped = times(OUT, times(IN, linear.map((c) => (c * EXPOSURE) / 0.6)).map(fit));
    return mapped.map((c) => Math.round(srgb(Math.min(1, Math.max(0, c))) * 255));
  };
  const hex = (n) => [(n >> 16) & 255, (n >> 8) & 255, n & 255];

  assert.deepEqual(onScreen(BACKGROUND_LINEAR), hex(COLORS.background));
  assert.deepEqual(onScreen(GROUND_LINEAR), hex(COLORS.ground), "terenul, puțin mai închis decât cerul");
  assert.ok(onScreen([GLOW_WHITE, GLOW_WHITE, GLOW_WHITE]).every((c) => c >= 0xfa), "lămpile rămân albe");
});

test("stâlpii desenați sunt cei din reguli și din plan (buildingColumns)", () => {
  // 18,4 m cu stâlpi la 6 m: socotit în metri, (18,4 − 0,4) / 6 iese puțin peste 3 și desenul
  // punea o pereche de stâlpi în plus față de reguli, plan și plimbare
  const kit = createKit();
  const corners = (pairs) => [...new Set(pairs.map(([x, z]) => `${x.toFixed(3)},${z.toFixed(3)}`))].sort();

  try {
    for (const building of [hall().building, { length: 18_400, width: 20_000, height: 8_000, columnSpacing: 6_000 }]) {
      // colțurile de jos ale stâlpilor, pe podea, din ambele șiruri
      const drawn = ["N", "S"].flatMap((row) => {
        const columns = createHallColumns(kit, building, row);
        const position = columns.children[0].geometry.getAttribute("position");
        const bottom = Array.from({ length: position.count }, (_, i) => i)
          .filter((i) => Math.abs(position.getY(i)) < 1e-6)
          .map((i) => [position.getX(i), position.getZ(i)]);
        release(columns);
        return bottom;
      });
      const expected = buildingColumns(building).flatMap((c) => [
        [c.x * MM, c.z * MM], [(c.x + c.length) * MM, c.z * MM],
        [c.x * MM, (c.z + c.width) * MM], [(c.x + c.length) * MM, (c.z + c.width) * MM],
      ]);
      assert.deepEqual(corners(drawn), corners(expected), `hala de ${building.length / 1000} m`);
    }
  } finally {
    kit.dispose();
  }
});

test("cu texturile se vede placa prin umplutura zonei, marcajele rămân opace, iar culoarele au urme de roți", () => {
  const kit = createKit();
  const zones = createZones(kit, [
    { kind: "aisle", x: 3_000, z: 4_000, length: 12_000, width: 3_000 },
    { kind: "highway", x: 20_000, z: 2_000, length: 3_000, width: 14_000 },
    { kind: "receiving", x: 25_000, z: 2_000, length: 4_000, width: 4_000 },
  ]);
  const [fills, wear, marks] = zones.group.children;
  const fill = fills.children[0];
  const edge = marks.children[0];
  const overview = fill.material;

  try {
    assert.equal(overview.opacity, 1);
    assert.equal(wear.visible, false, "în desenul CAD, fără urme");
    zones.setTextured(true);
    assert.ok(fill.material.opacity < 0.5);
    assert.equal(fill.renderOrder, FLOOR.fill, "rămâne în stratul ei, sub marcaje");
    assert.equal(edge.material.opacity, 1);
    assert.equal(wear.visible, true);
    // doar pe unde circulă stivuitoarele, de-a lungul fiecăruia (textura curge pe x-ul piesei)
    assert.deepEqual(wear.children.map((tracks) => [tracks.position.x, tracks.rotation.y]), [[9, 0], [21.5, Math.PI / 2]]);
    assert.ok(wear.children.every((tracks) => tracks.renderOrder === FLOOR.wear && !tracks.geometry.userData.baked));
    zones.setTextured(false);
    assert.equal(fill.material, overview);
    assert.equal(wear.visible, false);
  } finally {
    release(zones.group);
    kit.dispose();
  }
});

test("ce e pe jos se desenează în straturi, de jos în sus, nu după milimetri: marginile vecine nu se mai bat", () => {
  const kit = createKit();
  const building = hall().building;
  // calea principală lipită de recepție: marginea galbenă a căii și cea albastră a recepției, în același loc
  const zones = createZones(kit, [
    { kind: "highway", x: 3_000, z: 2_000, length: 4_000, width: 14_000 },
    { kind: "receiving", name: "RECEPȚIE", x: 7_000, z: 2_000, length: 6_000, width: 6_000 },
    { kind: "aisle", x: 14_000, z: 4_000, length: 12_000, width: 3_000 },
  ]);
  const slab = createHallFloor(kit, building);
  const dock = createDock(kit, { id: "d1", number: 1, wall: "E", offset: 5_000, width: 3_500, floorLabel: "RAMPA 01" }, building);
  const floorRack = createRackLayer();
  floorRack.set(normalizeLayout(hall(rack("F", { type: "floor", height: 1_500, levels: [{ elevation: 0 }] }))).racks);
  const groups = [zones.group, dock, floorRack.group];
  const painted = [];
  const words = [];
  for (const group of groups) {
    group.traverse((object) => {
      if (!object.isMesh) return;
      if (object.text !== undefined) {
        if (object.rotation.x === -Math.PI / 2) words.push(object); // textul culcat pe jos
      }
      else if (object.renderOrder !== 0) painted.push(object);
    });
  }

  try {
    const order = [FLOOR.ground, FLOOR.shadow, FLOOR.slab, FLOOR.fill, FLOOR.wear, FLOOR.mark, FLOOR.plate, 0];
    assert.deepEqual(order, [...order].sort((a, b) => a - b), "de jos în sus, înaintea a tot ce stă deasupra podelei");
    assert.equal(slab.renderOrder, FLOOR.slab);
    assert.equal(slab.material.depthTest, true, "placa ascunde ce e sub ea");

    // umplutura, urmele, marcajele zonelor, liniile rampei, locurile de la sol, plăcuțele: fără test de
    // adâncime (nu se mai bat cu placa sau între ele), în ordinea straturilor, printre piesele opace
    const layers = new Set(painted.map((mesh) => mesh.renderOrder));
    assert.deepEqual([...layers].sort((a, b) => a - b), [FLOOR.fill, FLOOR.wear, FLOOR.mark, FLOOR.plate]);
    for (const mesh of painted) {
      assert.equal(mesh.material.depthTest, false);
      assert.equal(mesh.material.depthWrite, false);
      assert.equal(mesh.material.transparent, false, "în ordinea straturilor, nu sortată după distanță");
      // amestecată după alfa, dar imaginea rămâne opacă acolo (altfel s-ar vedea pagina prin ea)
      assert.equal(mesh.material.blending, THREE.CustomBlending);
      assert.equal(mesh.material.blendSrcAlpha, THREE.OneFactor);
      assert.equal(mesh.material.blendDstAlpha, THREE.OneMinusSrcAlphaFactor);
    }
    // două margini în același loc: materiale diferite în același strat, deci aceeași ordine din orice unghi
    const edges = painted.filter((mesh) => mesh.renderOrder === FLOOR.mark && mesh.parent === zones.group.children[2]);
    assert.ok(new Set(edges.map((mesh) => mesh.material.color.getHex())).size >= 2);
    // textul plăcuțelor de pe jos: ascuns de ce stă în fața lui, tras spre cameră față de placă
    assert.ok(words.length > 0);
    for (const text of words) assert.ok(text.material.depthTest && text.material.polygonOffset && text.material.polygonOffsetUnits < 0);

    // terenul: sub placă (tras înapoi), întâi, apoi umbrele de pe el; plin în culoarea lui, sau, în
    // configurație (unde se așază lucrurile), doar caroiajul
    const plain = createGround({ minX: 0, minZ: 0, maxX: 30, maxZ: 20 });
    const gridded = createGround({ minX: 0, minZ: 0, maxX: 30, maxZ: 20 }, { grid: true });
    for (const ground of [plain, gridded]) {
      assert.deepEqual(ground.children.map((mesh) => mesh.renderOrder), [FLOOR.ground, FLOOR.shadow]);
      for (const mesh of ground.children) {
        assert.ok(mesh.material.polygonOffset && mesh.material.polygonOffsetUnits > 0);
        assert.equal(mesh.material.blendSrcAlpha, THREE.OneFactor);
      }
    }
    assert.equal(plain.children[1].userData.edges, false, "fără contur la orizont, pe marginea terenului");
    assert.equal(plain.children[0].material.depthWrite, false);
    assert.equal(plain.children[0].material.defines.GRID, undefined, "pe Locații, fără pătrățele");
    assert.equal(gridded.children[0].material.defines.GRID, "");
    release(plain);
    release(gridded);
  } finally {
    release(zones.group);
    release(dock);
    floorRack.dispose();
    kit.dispose();
  }
});

test("hala închisă din plimbare: pereții cu golurile rampelor, lămpile deasupra culoarelor", () => {
  const docks = [
    { id: "d1", number: 1, wall: "E", offset: 5_000, width: 3_500 },
    { id: "d2", number: 2, wall: "N", offset: 10_000, width: 3_000 },
  ];
  const layout = normalizeLayout({ ...hall(rack("A", { z: 3_000, height: 7_000 })), docks });
  const openings = wallOpenings(layout);
  assert.deepEqual(openings.E, [{ from: 3.25, to: 6.75, height: 4.4 }]); // ușa, cât pentru un camion
  assert.deepEqual([openings.N.length, openings.S.length, openings.W.length], [1, 0, 0]);
  assert.deepEqual(solidSpans(0, 20, openings.E), [{ from: 0, to: 3.25 }, { from: 6.75, to: 20 }]);
  // golurile care se suprapun sau ies din perete
  assert.deepEqual(solidSpans(0, 10, [{ from: -1, to: 2 }, { from: 1, to: 4 }, { from: 9, to: 12 }]), [{ from: 4, to: 9 }]);

  // un caroiaj de 6 m sub acoperiș; deasupra raftului de 7 m (sub lampa de la 7,2 m) nu e loc
  const { y, spots } = lampSpots(layout);
  assert.equal(y, 7.2);
  assert.equal(spots.length, 14);
  assert.ok(!spots.some((spot) => spot.x === 3 && spot.z < 4));
  assert.equal(lampSpots(normalizeLayout(hall(rack("A", { z: 3_000 })))).spots.length, 15);

  const kit = createKit();
  const shell = createHallShell(kit, layout);
  const box = new THREE.Box3().setFromObject(shell.group);
  assert.ok(box.min.x < 0 && box.min.z < 0 && box.max.x > 30 && box.max.z > 20 && box.max.y > 8.4, "închide hala, cu acoperișul peste ferme");
  release(shell.group);
  kit.dispose();
});

test("hala se deschide ca un container: afară, fără acoperiș și fără pereții dintre cameră și hală; în plimbare, închisă", () => {
  const kit = createKit();
  const shell = createHallShell(kit, hall()); // 30 × 20 m
  const shown = () => ["wall-N", "wall-S", "wall-E", "wall-W", "roof"].filter((name) => shell.group.getObjectByName(name).visible).join(" ");

  try {
    assert.equal(shell.setCutaway(null), false, "închisă, cum se face: nimic de redesenat");
    assert.equal(shown(), "wall-N wall-S wall-E wall-W roof");
    // din ansamblu, de sus, dinspre sud-est: pereții de sud și de est stau între cameră și hală
    assert.equal(shell.setCutaway({ x: 40, z: 35 }), true);
    assert.equal(shown(), "wall-N wall-W");
    assert.equal(shell.setCutaway({ x: 41, z: 36 }), false, "tot de acolo: nimic de redesenat");
    // de deasupra halei (planul): toți pereții, ca margini; acoperișul, nu
    shell.setCutaway({ x: 15, z: 10.1 });
    assert.equal(shown(), "wall-N wall-S wall-E wall-W");
    shell.setCutaway({ x: -5, z: -5 }); // dinspre nord-vest
    assert.equal(shown(), "wall-S wall-E");
    shell.setCutaway(null); // plimbarea
    assert.equal(shown(), "wall-N wall-S wall-E wall-W roof");

    // stâlpii se ascund cu peretele lângă care stau (nord sau sud)
    const steelAt = (name, z) => new THREE.Raycaster(new THREE.Vector3(-1, 4, z), new THREE.Vector3(1, 0, 0), 0, 40)
      .intersectObject(shell.group.getObjectByName(name), true).length > 0;
    assert.ok(steelAt("wall-N", 0.2) && !steelAt("wall-S", 0.2), "șirul de lângă peretele de nord");
    assert.ok(steelAt("wall-S", 19.8) && !steelAt("wall-N", 19.8), "șirul de lângă peretele de sud");
    // și se opresc sub grinzile de margine: ce e deasupra lor e al acoperișului
    const columns = createHallColumns(kit, hall().building, "S");
    assert.ok(new THREE.Box3().setFromObject(columns).max.y < 8.1);
    release(columns);
  } finally {
    release(shell.group);
    kit.dispose();
  }
});

test("săgețile căutării: una deasupra fiecărei coloane găsite; plutirea o face placa video", () => {
  const layout = normalizeLayout(hall(rack("A", { height: 3_500 }), rack("B", { z: 5_000, rotation: 180, numbering: "forward" })));
  const { byCode } = layoutSlots(layout);
  // A-01-1 și A-01-2 sunt aceeași coloană: o săgeată; B-02-1 alta; X-99-9 nu e pe plan
  const spots = pointerSpots(layout, byCode, ["A-01-1", "A-01-2", "B-02-1", "X-99-9"]);
  assert.equal(spots.length, 2);
  const a = byCode.get("A-01-1");
  assert.deepEqual([spots[0].x, spots[0].z], [a.x, a.z]);
  assert.ok(Math.abs(spots[0].y - (3.5 + 0.12)) < 1e-9, `deasupra raftului: ${spots[0].y}`);
  assert.ok(Math.abs(spots[0].room - (8 - 0.3 - 3.62)) < 1e-9);
  assert.deepEqual(pointerSpots(layout, byCode, []), []);

  // vârful în jos, la y = 0; coada în sus
  const geometry = arrowGeometry();
  geometry.computeBoundingBox();
  assert.ok(Math.abs(geometry.boundingBox.min.y) < 1e-6 && Math.abs(geometry.boundingBox.max.y - 0.82) < 1e-6);

  // set() pune locurile o dată (și cât loc e până la acoperiș); mărimea și plutirea sunt în shader
  const pointers = createPointers();
  pointers.set(spots);
  assert.equal(pointers.count, 2);
  const place = new THREE.Matrix4();
  pointers.mesh.getMatrixAt(1, place);
  assert.ok(new THREE.Vector3().setFromMatrixPosition(place).distanceTo(spots[1]) < 1e-5); // float32, pe placa video
  assert.equal(pointers.mesh.geometry.getAttribute("room").getX(0), Math.fround(spots[0].room));
  const shaders = [pointers.mesh.material, pointers.mesh.customDepthMaterial].map((material) => {
    const shader = { uniforms: {}, vertexShader: "#include <common>\nvoid main() {\n#include <begin_vertex>\n}" };
    material.onBeforeCompile(shader);
    return shader;
  });
  for (const shader of shaders) {
    assert.match(shader.vertexShader, /attribute float room;/);
    assert.match(shader.vertexShader, /vec3 transformed = position \* scale/);
  }
  assert.equal(shaders[0].uniforms.time, shaders[1].uniforms.time, "săgeata și umbra ei plutesc la fel");

  // pe cadru, procesorul trimite doar timpul și locul camerei; săgețile nu le mai mută el
  const moved = pointers.mesh.instanceMatrix.version;
  const camera = new THREE.PerspectiveCamera();
  camera.position.set(1, 2, 3);
  pointers.update(0.5, camera);
  pointers.update(0.25, camera);
  assert.equal(shaders[0].uniforms.time.value, 0.75);
  assert.deepEqual(shaders[0].uniforms.viewer.value.toArray(), [1, 2, 3]);
  assert.equal(pointers.mesh.instanceMatrix.version, moved);
  pointers.dispose();
});

test("zborul peste depozit: WASD pe direcția camerei, la aceeași înălțime, în hală; Q/E rotesc, R/F apropie", () => {
  const camera = new THREE.PerspectiveCamera();
  const controls = { target: new THREE.Vector3(15, 0, 10), minDistance: 3, maxDistance: 100 };
  camera.position.set(15, 20, 30); // privește spre nord (-z), de sus
  camera.lookAt(controls.target);
  const keys = new EventTarget();
  let walking = false;
  const fly = createFly({ camera, controls, keys, enabled: () => !walking });
  fly.setBounds({ minX: -4, minZ: -4, maxX: 34, maxZ: 24 });
  const press = (code, type = "keydown") => keys.dispatchEvent(Object.assign(new Event(type), { code }));
  const run = (seconds) => { for (let t = 0; t < seconds; t += 0.05) fly.update(0.05); };
  const height = camera.position.y;
  const offset = camera.position.clone().sub(controls.target);

  press("KeyW");
  run(0.5);
  assert.ok(controls.target.z < 10 - 1 && Math.abs(controls.target.x - 15) < 1e-6, `înainte = spre nord (z ${controls.target.z.toFixed(2)})`);
  assert.equal(camera.position.y, height); // aceeași înălțime
  assert.ok(camera.position.clone().sub(controls.target).distanceTo(offset) < 1e-6, "unghiul rămâne");
  run(10); // oricât ar merge, nu iese din hală
  assert.ok(Math.abs(controls.target.z - -4) < 1e-6);
  press("KeyW", "keyup");
  run(2); // se oprește lin
  assert.equal(fly.update(0.05), false);

  press("ArrowRight");
  const x = controls.target.x;
  run(0.5);
  assert.ok(controls.target.x > x + 1, "săgeata dreapta: spre est");
  press("ArrowRight", "keyup");
  run(2);

  // mai repede de sus: de la 40 m de punctul privit, 18 m/s (cu Shift, de 3 ori); de aproape, 2,5 m/s
  assert.equal(flySpeed(40), 18);
  assert.equal(flySpeed(1), 2.5);
  assert.equal(flySpeed(1000), 40);

  // Q: rotește în jurul punctului privit, la aceeași distanță; R: se apropie, cel mult până la 3 m
  const distance = camera.position.distanceTo(controls.target);
  press("KeyQ");
  run(1);
  press("KeyQ", "keyup");
  run(2);
  assert.ok(Math.abs(camera.position.distanceTo(controls.target) - distance) < 1e-6);
  assert.ok(Math.abs(camera.position.x - controls.target.x) > 1, "s-a rotit");
  press("KeyR");
  run(20);
  assert.ok(Math.abs(camera.position.distanceTo(controls.target) - 3) < 1e-6);
  press("KeyR", "keyup");

  // în plimbare (sau într-un câmp de text), tastele nu mută camera
  walking = true;
  const before = controls.target.clone();
  press("KeyD");
  run(1);
  assert.deepEqual(controls.target.toArray(), before.toArray());
  fly.dispose();
});

test("marfa scoasă în evidență: cutiile cu paleții lor, cât e ocupat, cu un strat puțin mai mare", () => {
  const layout = normalizeLayout(hall(rack("A")));
  const { byCode } = layoutSlots(layout);
  const slot = byCode.get("A-02-1"); // coloană de 1,8 m: doi paleți
  const boxes = goodsBoxes(slot);
  assert.equal(boxes.length, 2);
  assert.equal(boxes[0].w, 0.8); // lat cât paletul (cutia e mai îngustă)
  assert.ok(Math.abs(boxes[0].y - boxes[0].h / 2) < 1e-9, "de la grindă în sus, cu paletul");
  assert.equal(goodsBoxes(slot, 0.5).length, 1); // pe jumătate: un palet

  // la hover: stratul și conturul cutiilor
  const hovered = createGoodsHighlight({ color: 0x38bdf8, opacity: 0.26 });
  hovered.show(slot, null);
  assert.equal(hovered.group.children.length, 2);
  assert.equal(hovered.group.children[1].isLineSegments, true);
  hovered.dispose();

  // la locația aleasă: doar stratul, care pulsează, fără linii
  const glow = createGoodsHighlight({ color: 0x0284c7, opacity: 0.26, pulse: 0.3, edges: false });
  glow.show(slot, null);
  assert.equal(glow.visible, true);
  assert.equal(glow.group.children.length, 1);
  const [shell] = glow.group.children;
  assert.equal(shell.count, 2);
  const box = new THREE.Box3().setFromObject(shell);
  assert.ok(box.min.y < slot.y && box.max.y > slot.y + boxes[0].h, "acoperă marfa, cu paletul");
  const before = shell.material.opacity;
  glow.update(0.4); // pulsează
  assert.notEqual(shell.material.opacity, before);
  glow.show(slot, null); // același loc: nu se reface
  assert.equal(glow.group.children[0], shell);
  glow.hide();
  assert.equal(glow.visible, false);
  glow.dispose();
});

test("rândul se alege din plăcuța lui de sus; restul raftului rămâne al locațiilor", () => {
  const layout = normalizeLayout(hall(rack("A"), rack("F", { type: "floor", z: 9_000, height: 1_500, levels: [{ elevation: 0 }] })));
  const racks = createRackLayer();
  racks.set(layout.racks);
  racks.group.updateMatrixWorld(true); // pozițiile în lume, pentru țintele de mai jos
  // ce ar alege un clic, ca view.ts: rândul plăcuței lovite prima (signAt); pe altceva, nimic
  const entityAt = (from, to) => {
    const direction = new THREE.Vector3().subVectors(to, from).normalize();
    const [hit] = new THREE.Raycaster(from, direction).intersectObject(racks.group, true).filter(({ object }) => object.isMesh);
    return hit ? racks.signAt(hit) : undefined; // undefined: nimic lovit
  };

  try {
    const [boards] = racks.signTargets();
    for (const [index, { id, row }] of layout.racks.entries()) {
      // spre mijlocul plăcuței: rândul
      const at = new THREE.Vector3().setFromMatrixPosition(boards.getMatrixAt(index, new THREE.Matrix4()));
      assert.deepEqual(entityAt(at.clone().add(new THREE.Vector3(0, 0, -5)), at), { type: "rack", id, row });
    }
    // pe structura raftului (un montant, o grindă): nu rândul; acolo clicul alege locația
    const footprint = rackFootprint(layout.racks[0]);
    const middle = new THREE.Vector3((footprint.x + footprint.length / 2) * MM, (layout.racks[0].height * MM) / 2, (footprint.z + footprint.width / 2) * MM);
    assert.equal(entityAt(middle.clone().add(new THREE.Vector3(0, 0, -5)), middle) ?? null, null);
  } finally {
    racks.dispose();
  }
});

test("marfa unei locații pe raza clicului: unde o lovește, ca să nu fure clicul plăcuței din spatele locației goale", () => {
  const layout = normalizeLayout(hall(rack("A", { rotation: 90 })));
  const slot = layoutSlots(layout).slots[0];
  const [box] = goodsBoxes(slot);
  // centrul mărfii, în lume (locația e rotită cu raftul)
  const center = new THREE.Vector3(box.x, box.y, box.z).applyAxisAngle(new THREE.Vector3(0, 1, 0), slot.angle).add(new THREE.Vector3(slot.x, slot.y, slot.z));
  const from = center.clone().add(new THREE.Vector3(0, 0.2, -6));
  const through = new THREE.Ray(from, center.clone().sub(from).normalize());
  const distance = goodsOnRay(slot, null, through);
  assert.ok(distance > 0 && distance < from.distanceTo(center), "o lovește înainte de mijlocul ei");
  // pe lângă marfă (deasupra ei, prin locație): nimic
  const above = new THREE.Ray(from.clone().add(new THREE.Vector3(0, box.h + 0.3, 0)), through.direction.clone());
  assert.equal(goodsOnRay(slot, null, above), null);
  // mai puțină marfă: din doi paleți rămâne unul, deci raza prin al doilea nu mai atinge nimic
  const second = goodsBoxes(slot)[1];
  const middle = new THREE.Vector3(second.x, second.y, second.z).applyAxisAngle(new THREE.Vector3(0, 1, 0), slot.angle).add(new THREE.Vector3(slot.x, slot.y, slot.z));
  // din fața raftului, pe adâncimea lui: trece doar prin al doilea palet
  const start = middle.clone().add(new THREE.Vector3(0, 0, -6).applyAxisAngle(new THREE.Vector3(0, 1, 0), slot.angle));
  const toSecond = new THREE.Ray(start, middle.clone().sub(start).normalize());
  assert.ok(goodsOnRay(slot, null, toSecond) !== null);
  assert.equal(goodsOnRay(slot, 0.4, toSecond), null);
});

/** Câte piese de marfă ar desena placa video din camera dată: ce se vede, e pe straturile ei și în cadru (ca three.js). */
function drawnPieces(group, camera) {
  camera.updateMatrixWorld();
  const frustum = new THREE.Frustum().setFromProjectionMatrix(new THREE.Matrix4().multiplyMatrices(camera.projectionMatrix, camera.matrixWorldInverse));
  group.updateMatrixWorld(true);
  let pieces = 0;
  group.traverseVisible((object) => {
    if (object.isInstancedMesh && object.layers.test(camera.layers) && (!object.frustumCulled || frustum.intersectsObject(object))) pieces += object.count;
  });
  return pieces;
}

test("marfa din celulele din afara cadrului nu se desenează: în culoar rămâne doar cea din fața camerei", () => {
  // A (z 4–5 m) și B (z 44–45 m, în altă celulă de 32 m), cu marfă pe toate locațiile; camera în fața lui A, cu B în spate
  const layout = normalizeLayout({ ...hall(rack("A"), rack("B", { z: 44_000 })), building: { length: 30_000, width: 50_000, height: 8_000 } });
  const { slots } = layoutSlots(layout);
  const camera = new THREE.PerspectiveCamera(36, 1.6, 0.1, 500);
  camera.position.set(5.7, 2, 9);
  camera.lookAt(5.7, 1.5, 4.5);
  camera.updateProjectionMatrix();
  const only = (row) => slots.filter((slot) => row === null || slot.row === row).map((slot) => ({ slot, color: 0x2563eb, fill: null }));

  const stock = createStockLayer();
  try {
    stock.set(only("A"), []);
    stock.update(camera, 900);
    const front = drawnPieces(stock.group, camera);
    assert.ok(front > 0, "marfa din fața camerei se desenează");

    stock.set(only(null), []);
    stock.update(camera, 900);
    assert.equal(drawnPieces(stock.group, camera), front, "marfa lui B, din spatele camerei, nu se desenează");
  } finally {
    stock.dispose();
  }
});

test("umbra mărfii: cutia și paletul ca blocuri care doar fac umbră, nu scândurile și calupurile", () => {
  const layout = normalizeLayout(hall(rack("A")));
  const { slots } = layoutSlots(layout);
  const pallets = slots.flatMap((slot) => loadPieces(slot)).length;
  const seen = new THREE.Layers(); // camera scenei (și contururile, și clicurile): stratul 0
  const sun = new THREE.Layers(); // camera umbrei soarelui (view.js): și stratul pieselor care doar fac umbră
  sun.enable(SHADOW_ONLY);
  // ce ar desena placa video pentru o cameră cu straturile date (ca three.js: vizibil și pe strat)
  const drawn = (layers, keep) => {
    let pieces = 0;
    stock.group.traverseVisible((object) => {
      if (object.isInstancedMesh && object.layers.test(layers) && keep(object)) pieces += object.count;
    });
    return pieces;
  };
  const camera = new THREE.PerspectiveCamera(36, 1.6, 0.1, 5_000);
  const stock = createStockLayer();
  stock.set(slots.map((slot) => ({ slot, color: 0x2563eb, fill: null })), []);

  try {
    for (const distance of [5, 3_000]) { // aproape (paletul în piese) și departe (paletul un bloc)
      camera.position.set(5.7, 2, -distance);
      camera.lookAt(5.7, 1, 4.5);
      stock.update(camera, 900);
      assert.equal(drawn(sun, (object) => object.castShadow), 2 * pallets, `la ${distance} m: umbra cutiei și a blocului, pe palet`);
      assert.equal(drawn(seen, (object) => object.castShadow), 0, `la ${distance} m: ce se vede nu mai face și umbră`);
    }
    // umbra cutiei: ca a cutiei desenate (three.js o ia de pe fețele dinspre spate); umbra blocului pornește de pe
    // fețele dinspre soare, ca la paletul plin: marginea care iese peste grindă o umbrește (de pe fundul blocului,
    // așezat pe grindă, n-ar umbri-o)
    const shadow = (name) => stock.group.getObjectByName(name);
    assert.equal(shadow("carton-shadow").material.shadowSide, null);
    assert.equal(shadow("pallet-shadow").material.shadowSide, THREE.FrontSide);
  } finally {
    stock.dispose();
  }
});

test("de departe, paletul e un bloc: detaliul după pixelii de pe ecran, de la colțul cel mai apropiat al celulei", () => {
  const surfaces = createSurfaces();
  const stock = createStockLayer(surfaces);
  // golul pentru furci (cât calupul de înalt): de la ce distanță are `pixels` pixeli pe un ecran înalt de `height`
  const gap = palletParts(0, 0, PALLET).blocks[0][4];
  const camera = new THREE.PerspectiveCamera(36, 1.6, 0.1, 500);
  const at = (pixels, height) => gap * height / (2 * Math.tan(THREE.MathUtils.degToRad(camera.fov) / 2) * pixels);
  /** Câte instanțe desenează camera, pe suprafețe, din `distance` m de capătul (pe x) al rândului dat. */
  const look = (row, distance, height = 900) => {
    const end = rackFootprint(row);
    camera.position.set((end.x + end.length) * MM + distance, 1.5, (end.z + end.width / 2) * MM); // în prelungirea rândului
    camera.lookAt(end.x * MM, 1.5, (end.z + end.width / 2) * MM);
    camera.updateProjectionMatrix();
    stock.update(camera, height);
    const shown = {};
    stock.group.traverseVisible((object) => {
      if (!object.isInstancedMesh || !object.layers.test(camera.layers)) return; // ce desenează camera
      const surface = surfaces.surfaceOf(object.material);
      shown[surface] = (shown[surface] ?? 0) + object.count;
    });
    return shown;
  };
  const fill = (layout) => {
    const { slots } = layoutSlots(layout);
    stock.set(slots.map((slot) => ({ slot, color: 0x2563eb, fill: null })), []);
    return slots.flatMap((slot) => loadPieces(slot)).length;
  };

  try {
    // un rând scurt, într-o singură celulă
    const short = rack("A");
    const pallets = fill(normalizeLayout(hall(short)));
    // golul are 3 pixeli: paletul în piese
    const near = look(short, at(3, 900));
    assert.equal(near.tape, pallets, "banda adezivă");
    assert.equal(near.palletBlock, 9 * pallets, "calupurile");
    assert.equal(near.palletWood, 11 * pallets, "scândurile");

    // 1 pixel: paletul e un singur bloc (în culoarea calupurilor), fără bandă; cutia și etichetele cu dunga rămân
    const onePixel = at(1, 900);
    const far = look(short, onePixel);
    assert.equal(far.tape ?? 0, 0);
    assert.equal(far.palletWood ?? 0, 0);
    assert.equal(far.palletBlock, pallets);
    assert.equal(far.cardboard, pallets);
    assert.equal(far.label, 2 * pallets);

    // la aceeași distanță: pe un ecran de 4 ori mai înalt sau mărit în plimbare (fov), din nou în piese
    assert.equal(look(short, onePixel, 3_600).palletBlock, 9 * pallets);
    camera.fov /= 4;
    assert.equal(look(short, onePixel).palletBlock, 9 * pallets);
    camera.fov *= 4;

    // un rând de 54 m, peste două celule: din capătul lui, doar celula apropiată are paletul în piese
    const long = rack("A", { bays: Array.from({ length: 30 }, () => ({ width: 1_800 })) });
    const all = fill(normalizeLayout({ ...hall(long), building: { length: 80_000, width: 20_000, height: 8_000 } }));
    const partly = look(long, at(3, 900));
    assert.ok(partly.palletWood > 0 && partly.palletWood < 11 * all, `${partly.palletWood} scânduri, din ${11 * all}`);
    assert.equal(partly.cardboard, all, "cutiile, pe tot rândul");
  } finally {
    stock.dispose();
    surfaces.dispose();
  }
});

test("rafturile din fundal: aproape transparente, fără umbre, cu materialele împărțite; apoi înapoi", () => {
  const steel = new THREE.MeshStandardMaterial({ color: 0x1d4ed8 });
  const rack = (n) => {
    const group = new THREE.Group();
    const upright = new THREE.Mesh(new THREE.BoxGeometry(1, 1, 1), steel);
    upright.castShadow = true;
    group.add(upright);
    group.name = n;
    return group;
  };
  const [a, b, c] = [rack("A"), rack("B"), rack("C")];
  const sign = sceneText("B", { size: 0.2 }); // plăcuța rândului
  b.add(sign);
  const signMaterial = sign.material;
  const ghosts = createGhosts();

  ghosts.fade([b, c]); // A e cel ales
  const [bodyA, bodyB, bodyC] = [a, b, c].map((g) => g.children[0]);
  assert.equal(bodyA.material, steel);
  assert.equal(bodyB.material, bodyC.material); // o fantomă pe material
  assert.ok(bodyB.material.transparent && bodyB.material.opacity < 0.2 && !bodyB.material.depthWrite);
  assert.equal(bodyB.castShadow, false);
  // textul se estompează prin opacitatea lui: clonat, materialul de text s-ar deriva de două ori
  assert.ok(sign.fillOpacity < 0.2);
  assert.equal(sign.material, signMaterial);
  assert.equal(ghosts.count, 3);

  ghosts.fade([b]); // de două ori: nimic nou
  assert.equal(ghosts.count, 3);

  ghosts.restore();
  assert.equal(bodyB.material, steel);
  assert.equal(bodyB.castShadow, true);
  assert.equal(sign.fillOpacity, 1);
  assert.equal(steel.transparent, false); // originalul nu s-a atins
  ghosts.dispose();
});

test("plimbarea și rotița: înainte mărește, înapoi micșorează, apoi urcă lin în ansamblu, deasupra omului", () => {
  const layout = normalizeLayout(hall(rack("A")));
  const camera = new THREE.PerspectiveCamera(36);
  const controls = { target: new THREE.Vector3(15, 0, 10), enabled: true, update() {} };
  camera.position.set(15, 30, 40);
  const element = new EventTarget();
  let exited = 0;
  const walk = createWalk({ camera, controls, element, keys: new EventTarget(), onExit: () => exited++ });
  walk.start(layout, { at: { x: 5, z: 2 }, facing: { x: 25, z: 2 } }); // pe culoarul de nord, cu fața spre est
  const wheel = (deltaY) => {
    const event = Object.assign(new Event("wheel", { cancelable: true }), { deltaY, deltaMode: 0 });
    element.dispatchEvent(event);
    return event.defaultPrevented;
  };
  const run = (seconds) => { for (let t = 0; t < seconds; t += 0.05) walk.update(0.05); };
  assert.equal(camera.fov, 70);

  assert.equal(wheel(-100), true); // pagina nu derulează
  wheel(-100);
  run(1);
  assert.ok(Math.abs(camera.fov - 70 * 0.85 ** 2) < 0.1, `mărit: ${camera.fov}`);
  for (let i = 0; i < 20; i++) wheel(-100);
  run(1);
  assert.ok(Math.abs(camera.fov - 17) < 0.1, "cel mult ~×4");

  // înapoi: întâi micșorează până la vederea întreagă, fără să iasă
  for (let i = 0; i < 10; i++) wheel(100);
  run(1);
  assert.ok(Math.abs(camera.fov - 70) < 0.1);
  assert.equal(walk.active, true);
  assert.equal(walk.leaving, false);

  // încă înapoi: urcă lin deasupra omului (nu se întoarce unde era camera înainte)
  wheel(100);
  wheel(100);
  assert.equal(walk.leaving, true);
  run(0.5);
  assert.equal(walk.active, true); // pe drum
  assert.ok(camera.position.y > EYE + 1);
  run(1);
  assert.equal(walk.active, false);
  assert.equal(exited, 1);
  assert.equal(controls.enabled, true);
  assert.equal(camera.fov, 36); // unghiul de ansamblu
  assert.ok(Math.abs(controls.target.x - 7.5) < 1e-6 && Math.abs(controls.target.z - 2) < 1e-6, `privește locul de lângă om: ${controls.target.toArray()}`);
  assert.ok(Math.abs(camera.position.y - 12) < 1e-6 && camera.position.x < controls.target.x, "de sus, din spatele lui");
  assert.equal(wheel(100), false); // după ieșire, rotița e iar a orbitei
});
