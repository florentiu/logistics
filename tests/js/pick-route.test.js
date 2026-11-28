// Traseul de culegere al stivuitorului (web/src/warehouse/pick-route.ts): pe unde merge printre rafturi, în ce
// ordine trece pe la locațiile unei liste, cât durează și unde e la fiecare moment; ordinea rândurilor trimisă
// serverului. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { layoutSlots, normalizeLayout } from "../../web/src/warehouse/layout.ts";
import { FORKLIFT, buildTimeline, floorGrid, lineOrder, planRoute, poseAt, stopTime } from "../../web/src/warehouse/pick-route.ts";

/** Hala de 30 × 20 m, cu rafturile date (ca în WarehouseLayoutTest din C#). */
const hall = (...racks) => ({ version: 1, building: { length: 30_000, width: 20_000, height: 8_000 }, racks, zones: [], docks: [], equipment: [], storageClasses: [] });

/** 3 coloane de 1,8 m × 2 niveluri, adânc de 1 m, colțul la (3 m, 4 m), fața spre nord. */
const rack = (row, extra = {}) => ({
  id: `rack-${row}`, row, type: "pallet", x: 3_000, z: 4_000, rotation: 0, depth: 1_000, height: 3_500, numbering: "reverse",
  bays: [1800, 1800, 1800].map((width) => ({ width })), levels: [{ elevation: 150 }, { elevation: 1650 }], storageClass: null, skip: [], ...extra,
});

/** Două rânduri spate în spate (A spre nord, B spre sud), C peste culoar și zona de expediere în est. */
const pickingHall = () => normalizeLayout({
  ...hall(rack("A"), rack("B", { z: 5_000, rotation: 180, numbering: "forward" }), rack("C", { z: 9_000 })),
  zones: [{ id: "exp", kind: "dispatch", name: "EXPEDIERE", x: 20_000, z: 1_000, length: 6_000, width: 5_000 }],
});

test("traseul de culegere: ocolește rafturile, trece o dată pe la fiecare locație, cel scurt nu e mai lung", () => {
  const layout = pickingHall();
  const { slots } = layoutSlots(layout);
  const lines = [
    { index: 0, location: "C-01-1" }, { index: 1, location: "A-03-2" }, { index: 2, location: "B-02-1" },
    { index: 3, location: "A-01-1" }, { index: 4, location: null }, { index: 5, location: "X-99-1" }, { index: 6, location: "A-01-1" },
  ];
  const route = planRoute(layout, slots, lines);
  assert.deepEqual(route.stops.map((stop) => stop.code), ["C-01-1", "A-03-2", "B-02-1", "A-01-1"]);
  assert.deepEqual(route.stops[3].lines.map((line) => line.index), [3, 6]); // aceeași locație: o oprire
  assert.deepEqual(route.skipped.map((s) => [s.line.index, s.reason]), [[4, "missing"], [5, "off-plan"]]);
  assert.equal(route.start.name, "EXPEDIERE");

  const { list, short } = route.plans;
  assert.deepEqual(list.order, [0, 1, 2, 3]);
  assert.ok(short.distance <= list.distance + 1e-9, `scurt ${short.distance.toFixed(1)} m, lista ${list.distance.toFixed(1)} m`);
  assert.ok(short.distance < list.distance - 5, "lista sare peste culoar de două ori; traseul scurt, nu");
  assert.deepEqual([...short.order].sort(), [0, 1, 2, 3]);

  // drumurile: libere (nu trec prin rafturi), legate cap la cap, de la expediere și înapoi
  const grid = floorGrid(layout);
  for (const plan of [list, short]) {
    assert.equal(plan.legs.length, 5);
    assert.equal(plan.legs[0].from, -1);
    assert.equal(plan.legs.at(-1).to, -1);
    for (const leg of plan.legs) {
      for (let i = 1; i < leg.points.length; i++) {
        const [a, b] = [leg.points[i - 1], leg.points[i]];
        for (let t = 0; t <= 1; t += 0.02) assert.ok(grid.free(a.x + (b.x - a.x) * t, a.z + (b.z - a.z) * t), "drumul trece printr-un raft");
      }
      if (leg.to >= 0) assert.deepEqual(leg.points.at(-1), route.stops[leg.to].point);
    }
    const handling = route.stops.reduce((sum, stop) => sum + stopTime(stop), 0);
    assert.ok(Math.abs(plan.time - (plan.distance / FORKLIFT.speed + handling)) < 1e-9);
  }
  // de pe fața lui A (nord) pe fața lui B (sud) se ocolește capătul rândului, nu se trece prin el
  const a = route.stops[1].point;
  const b = route.stops[2].point;
  const leg = list.legs[2];
  assert.ok(leg.length > Math.hypot(a.x - b.x, a.z - b.z) + 1);
});

test("traseul în timp: pleacă de la expediere, ridică furcile la nivel, se întoarce cu marfa", () => {
  const layout = pickingHall();
  const { slots } = layoutSlots(layout);
  const route = planRoute(layout, slots, [{ index: 0, location: "A-02-2" }, { index: 1, location: "C-03-1" }]);
  const plan = route.plans.short;
  const timeline = buildTimeline(route, plan);
  assert.ok(Math.abs(timeline.duration - plan.time) < 1e-9, "aceeași durată ca estimarea");

  const begin = poseAt(timeline, 0);
  assert.ok(Math.hypot(begin.x - route.start.x, begin.z - route.start.z) < 1e-6);
  assert.equal(begin.phase, "drive");
  assert.equal(begin.loaded, false);

  // la A-02-2 (nivelul 2, la 1,65 m): furcile sus cât ia marfa, cu fața la raft
  const stop = timeline.steps.find((step) => step.kind === "stop" && step.stop.code === "A-02-2");
  const handling = stop.start + stop.phases.turn + stop.phases.lift + 1;
  const up = poseAt(timeline, handling);
  assert.equal(up.phase, "handle");
  assert.ok(Math.abs(up.fork - 1.75) < 1e-9);
  assert.equal(up.stop.code, "A-02-2");
  const slot = up.stop.slot;
  assert.ok(Math.abs(Math.cos(up.heading) - Math.sin(slot.angle)) < 1e-9 && Math.abs(-Math.sin(up.heading) - Math.cos(slot.angle)) < 1e-9, "furcile spre raft");

  const end = poseAt(timeline, timeline.duration + 5);
  assert.equal(end.phase, "done");
  assert.equal(end.done, 2);
  assert.equal(end.loaded, true);
  assert.ok(Math.hypot(end.x - route.start.x, end.z - route.start.z) < 1e-6, "înapoi la expediere");
});

test("ordinea trimisă serverului: rândurile fiecărei opriri, în ordinea planului, apoi cele din afara traseului", () => {
  const layout = pickingHall();
  const { slots } = layoutSlots(layout);
  const lines = [
    { index: 0, location: "C-01-1" }, { index: 1, location: null }, { index: 2, location: "A-01-1" },
    { index: 3, location: "B-02-1" }, { index: 4, location: "A-01-1" },
  ];
  const route = planRoute(layout, slots, lines);
  assert.deepEqual(lineOrder(lines, route, route.plans.list), [0, 2, 4, 3, 1], "ordinea listei: aceeași, cu lipsa la sfârșit");
  const short = lineOrder(lines, route, route.plans.short);
  assert.deepEqual([...short].sort(), [0, 1, 2, 3, 4], "fiecare rând o dată");
  assert.equal(short.at(-1), 1, "rândul fără stoc, la sfârșit");
  assert.equal(short.indexOf(4), short.indexOf(2) + 1, "rândurile aceleiași locații, împreună");
});
