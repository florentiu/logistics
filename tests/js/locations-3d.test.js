// Locațiile în 3D (web/src/warehouse/locations-3d.ts): ce se calculează din scenă fără desen — stocul de desenat,
// cifrele, clasele de marfă, activitatea pe rânduri și locațiile din afara planului. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { layoutSlots, normalizeLayout } from "../../web/src/warehouse/layout.ts";
import {
  activityHeat, busiestRows, classLegend, figures, offPlan, pickActivity, sceneStock,
} from "../../web/src/warehouse/locations-3d.ts";

const classes = [
  { id: "cold", name: "Frig", color: "#0284c7", mode: "preferred" },
  { id: "chem", name: "Chimicale", color: "#dc2626", mode: "exclusive" },
];

/** O locație din scenă, ca în GET /api/warehouse/scene: fereastra ei de pe hartă și clasa după care se colorează. */
function located(code, { products = 0, blocked = null, ratio = null, storageClass = null } = {}) {
  return {
    cell: {
      code, column: 1, state: "", tone: "", blocked, expired: false, preview: null,
      fill: ratio === null ? null : { text: null, ratio, percent: Math.round(ratio * 100), full: ratio >= 1, over: ratio > 1 },
      products: Array.from({ length: products }, (_, i) => ({ code: `P${i}`, name: `Produs ${i}`, quantity: 1, unit: "buc", lots: [] })),
    },
    class: storageClass,
  };
}

const locations = [
  located("A-01-1", { products: 2, ratio: 0.5, storageClass: "cold" }),
  located("A-01-2", { products: 1, storageClass: "chem", blocked: "Deteriorat" }), // ocupată și blocată
  located("A-02-1", { blocked: "Inventar" }),
  located("A-02-2", { storageClass: "cold" }), // goală: clasa rândului, fără marfă
  located("B-01-1", { products: 1 }), // fără clasă
  located("Z-99-1", { products: 1 }), // nu e pe plan
];

const layout = normalizeLayout({
  version: 1, building: { length: 30_000, width: 20_000, height: 8_000 }, zones: [], docks: [], equipment: [], storageClasses: classes,
  racks: [
    { id: "rack-A", row: "A", type: "pallet", x: 3_000, z: 4_000, depth: 1_000, height: 3_500, bays: [{ width: 1_800 }, { width: 1_800 }], levels: [{ elevation: 0 }, { elevation: 1_500 }] },
    { id: "rack-B", row: "B", type: "pallet", x: 3_000, z: 8_000, depth: 1_000, height: 3_500, bays: [{ width: 1_800 }], levels: [{ elevation: 0 }] },
  ],
});
const { byCode } = layoutSlots(layout);

test("stocul de desenat: locațiile cu marfă, cu culoarea clasei mărfii și ocuparea; cele blocate", () => {
  const stock = sceneStock(locations, classes);
  assert.deepEqual(stock.occupied, [
    { code: "A-01-1", color: "#0284c7", fill: 0.5 },
    { code: "A-01-2", color: "#dc2626", fill: null },
    { code: "B-01-1", color: null, fill: null },
    { code: "Z-99-1", color: null, fill: null },
  ]);
  assert.deepEqual(stock.blocked, ["A-01-2", "A-02-1"]);
});

test("cifrele: o locație ocupată și blocată nu se scade de două ori din cele libere", () => {
  const stock = sceneStock(locations, classes);
  assert.deepEqual(figures(["A-01-1", "A-01-2", "A-02-1", "A-02-2"], stock), { total: 4, full: 2, free: 1, blocked: 2 });
  assert.deepEqual(figures([], stock), { total: 0, full: 0, free: 0, blocked: 0 });
});

test("legenda: fiecare clasă cu locațiile ei ocupate (și cele fără marfă acum), apoi cele fără clasă", () => {
  const { legend, unclassified } = classLegend(locations, classes);
  assert.deepEqual(legend.map(({ storageClass, count }) => [storageClass.id, count]), [["cold", 1], ["chem", 1]]);
  assert.equal(unclassified, 2);
  assert.deepEqual(classLegend([located("A-01-1", { products: 1, storageClass: "cold" })], classes).legend.map((entry) => entry.count), [1, 0]);
});

test("activitatea: culegerile pe raft și pe rând, căldura față de cel mai folosit, cele mai folosite rânduri", () => {
  const { racks, rows } = pickActivity({ "A-01-1": 6, "A-02-2": 2, "B-01-1": 4, "Z-99-1": 50 }, byCode); // Z nu e pe plan
  assert.deepEqual([...racks], [["rack-A", 8], ["rack-B", 4]]);
  assert.deepEqual([...rows], [["A", 8], ["B", 4]]);
  assert.deepEqual([...activityHeat(racks, ["rack-A", "rack-B", "rack-C"])], [["rack-A", 1], ["rack-B", 0.5], ["rack-C", 0]]);
  assert.deepEqual([...activityHeat(new Map(), ["rack-A"])], [["rack-A", 0]], "fără culegeri: totul rece");
  assert.deepEqual(busiestRows(new Map([["A", 3], ["B", 9], ["C", 1], ["D", 5]]), 2), [["B", 9], ["D", 5]]);
});

test("în afara planului: locațiile cu marfă sau blocate care nu sunt pe configurație și rafturile din afara ei, o dată", () => {
  const stock = sceneStock(locations, classes);
  assert.deepEqual(offPlan(stock, byCode, ["Z-99-1", "Y-01-1"]), ["Z-99-1", "Y-01-1"]);
});
