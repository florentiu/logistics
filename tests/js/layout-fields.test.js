// Panoul de proprietăți al editorului Configurației (web/src/warehouse/layout-fields.ts): ce scrie omul într-un câmp
// devine un document nou (măsurile în metri, documentul în mm), iar o valoare de nefolosit nu schimbă nimic.
// node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { normalizeLayout } from "../../web/src/warehouse/layout.ts";
import { fieldChange, toggleCell } from "../../web/src/warehouse/layout-fields.ts";

const layout = normalizeLayout({
  version: 1, building: { length: 30_000, width: 20_000, height: 8_000 },
  racks: [{
    id: "rack-A", row: "A", type: "pallet", x: 3_000, z: 4_000, rotation: 0, depth: 1_000, height: 3_500, numbering: "reverse",
    bays: [{ width: 1_800 }, { width: 1_800 }], levels: [{ elevation: 150, storageClass: "frig" }, { elevation: 1_650, maxLoad: 600 }], skip: [],
  }, {
    id: "rack-B", row: "B", type: "pallet", x: 3_000, z: 6_000, rotation: 180, depth: 1_000, height: 3_500, numbering: "forward",
    bays: [{ width: 1_800 }], levels: [{ elevation: 150 }], skip: [],
  }],
  zones: [{ id: "zone-1", kind: "staging", name: "Pregătire", x: 20_000, z: 1_000, length: 6_000, width: 4_000 }],
  docks: [{ id: "dock-1", number: 1, wall: "E", offset: 5_000, width: 3_500, name: "RAMPA 01" }],
  equipment: [{ id: "conveyor-1", kind: "conveyor", x: 10_000, z: 10_000, rotation: 0, length: 10_000 }],
  storageClasses: [{ id: "frig", name: "Frig", color: "#0284c7" }],
});
const rack = (id) => ({ kind: "rack", item: layout.racks.find((r) => r.id === id) });

test("hala: metrii scriși (și cu virgulă) devin mm; un câmp gol sau un text nu schimbă nimic", () => {
  assert.equal(fieldChange(layout, [], { field: "building.length", value: "32,5" }).building.length, 32_500);
  assert.equal(fieldChange(layout, [], { field: "minAisle", value: "3" }).minAisle, 3_000);
  assert.equal(fieldChange(layout, [], { field: "building.width", value: "" }), null);
  assert.equal(fieldChange(layout, [], { field: "building.width", value: "lat" }), null);
});

test("clasele de marfă: începuturile de cod despărțite prin virgulă sau spațiu, codurile câte unul pe rând", () => {
  const prefixes = fieldChange(layout, [], { field: "class.prefixes", value: "EL-, TV- ;PH-", owner: "frig" });
  assert.deepEqual(prefixes.storageClasses[0].prefixes, ["EL-", "TV-", "PH-"]);
  const products = fieldChange(layout, [], { field: "class.products", value: "SKU 1\n\nSKU-2 \n", owner: "frig" });
  assert.deepEqual(products.storageClasses[0].products, ["SKU 1", "SKU-2"]);
  assert.equal(fieldChange(layout, [], { field: "class.name", value: "Rece", owner: "frig" }).storageClasses[0].name, "Rece");
});

test("mai multe rafturi alese: clasa lor deodată; „—” nu schimbă nimic", () => {
  const both = fieldChange(layout, [rack("rack-A"), rack("rack-B")], { field: "bulkClass", value: "frig" });
  assert.deepEqual(both.racks.map((r) => r.storageClass), ["frig", "frig"]);
  assert.deepEqual(fieldChange(both, [rack("rack-A")], { field: "bulkClass", value: "" }).racks.map((r) => r.storageClass), [null, "frig"]);
  assert.equal(fieldChange(layout, [rack("rack-A"), rack("rack-B")], { field: "bulkClass", value: "*" }), null);
});

test("raftul: rândul cu litere mari, nivelurile își păstrează clasa și sarcina, stâlpii cresc după ele", () => {
  assert.equal(fieldChange(layout, [rack("rack-A")], { field: "row", value: " c1 " }).racks[0].row, "C1");
  const levels = fieldChange(layout, [rack("rack-A")], { field: "levels", value: "3" }).racks[0];
  assert.deepEqual(levels.levels, [{ elevation: 150, storageClass: "frig" }, { elevation: 1_650, maxLoad: 600 }, { elevation: 3_150 }]);
  assert.ok(levels.height > 3_150, "stâlpii trec de ultimul nivel");
  assert.deepEqual(fieldChange(layout, [rack("rack-A")], { field: "bayWidth", value: "2,7" }).racks[0].bays, [{ width: 2_700 }, { width: 2_700 }]);
  assert.deepEqual(fieldChange(layout, [rack("rack-A")], { field: "bay.1", value: "1" }).racks[0].bays, [{ width: 1_800 }, { width: 1_000 }]);
  // nivelul fără clasă sau sarcină proprie e „ca rândul”: câmpul gol le scoate
  const plain = fieldChange(layout, [rack("rack-A")], { field: "levelClass.0", value: "" }).racks[0].levels[0];
  assert.deepEqual(plain, { elevation: 150 });
  assert.deepEqual(fieldChange(layout, [rack("rack-A")], { field: "levelLoad.1", value: "" }).racks[0].levels[1], { elevation: 1_650 });
  assert.equal(fieldChange(layout, [rack("rack-A")], { field: "maxLoad", value: "" }).racks[0].maxLoad, null);
  assert.equal(fieldChange(layout, [rack("rack-A")], { field: "maxLoad", value: "1,5" }), null, "kilogramele sunt întregi");
  // coloana 01 la capătul de vest, pentru fața spre nord: numerotarea înainte
  assert.equal(fieldChange(layout, [rack("rack-A")], { field: "column01", value: "start" }).racks[0].numbering, "forward");
});

test("zona, rampa și echipamentul: textele cum sunt scrise, numele gol al rampei e ca lipsă", () => {
  assert.equal(fieldChange(layout, [{ kind: "zone", item: layout.zones[0] }], { field: "length", value: "8" }).zones[0].length, 8_000);
  const dock = { kind: "dock", item: layout.docks[0] };
  assert.equal(fieldChange(layout, [dock], { field: "name", value: "" }).docks[0].name, null);
  assert.equal(fieldChange(layout, [dock], { field: "number", value: "4" }).docks[0].number, 4);
  const conveyor = { kind: "equipment", item: layout.equipment[0] };
  assert.equal(fieldChange(layout, [conveyor], { field: "length", value: "12" }).equipment[0].length, 12_000);
  assert.equal(fieldChange(layout, [conveyor], { field: "rotation", value: "90" }).equipment[0].rotation, 90);
  assert.equal(fieldChange(layout, [conveyor], { field: "necunoscut", value: "1" }), null);
});

test("o celulă apăsată nu mai e locație; apăsată din nou, e iar", () => {
  const off = toggleCell(layout, "rack-A", { column: 2, level: 1 });
  assert.deepEqual(off.racks[0].skip, [{ column: 2, level: 1 }]);
  assert.deepEqual(toggleCell(off, "rack-A", { column: 2, level: 1 }).racks[0].skip, []);
});
