// Așezarea mărfii în spațiul de încărcare (web/src/load-plans/packing.ts) și echilibrul ei (balance.ts):
// containerul sau remorca din Simulări încărcare și duba din încărcarea 3D a unei mașini (web/src/warehouse/load-3d.ts).
// node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { MIN_SUPPORT, REASONS, onTop, packAll, packBest, problem, restingHeight, snap } from "../../web/src/load-plans/packing.ts";
import { balance, centred, centreOfGravity } from "../../web/src/load-plans/balance.ts";

const ids = (placed) => placed.map(({ item, ...box }) => ({ id: item.id, ...box }));

// --- Duba (cm): așezarea rămâne cea de dinainte de containere ---

test("duba: de la cabină spre uși, întâi pe podea, apoi în sus; ce nu încape rămâne afară", () => {
  const van = { l: 420, w: 175, h: 180 };
  const parcels = [
    { id: "A", l: 120, w: 80, h: 100, kg: 200 },
    { id: "A", l: 120, w: 80, h: 100, kg: 200 },
    { id: "B", l: 60, w: 40, h: 40, kg: 12 },
    { id: "B", l: 60, w: 40, h: 40, kg: 12 },
    { id: "C", l: 80, w: 60, h: 50, kg: 30 },
    { id: "D", l: 500, w: 50, h: 50, kg: 10 },
    { id: "E", l: 100, w: 100, h: 90, kg: 50 },
  ];

  const { placed, rejected } = packAll(van, parcels);

  assert.deepEqual(ids(placed), [
    { id: "A", x: 0, y: 0, z: 0, l: 120, w: 80, h: 100 },
    { id: "A", x: 0, y: 0, z: 80, l: 120, w: 80, h: 100 },
    { id: "B", x: 0, y: 100, z: 0, l: 60, w: 40, h: 40 },
    { id: "B", x: 0, y: 100, z: 40, l: 60, w: 40, h: 40 },
    { id: "C", x: 0, y: 100, z: 80, l: 80, w: 60, h: 50 },
    { id: "E", x: 120, y: 0, z: 0, l: 100, w: 100, h: 90 },
  ]);
  assert.deepEqual(rejected.map(({ item, reason }) => [item.id, reason]), [["D", REASONS.room]]);
});

test("duba: coletul se rotește pe podea când așa încape", () => {
  const { placed } = packAll({ l: 100, w: 200, h: 100 }, [{ id: "lung", l: 180, w: 60, h: 50 }]);

  assert.deepEqual(ids(placed), [{ id: "lung", x: 0, y: 0, z: 0, l: 60, w: 180, h: 50 }]);
});

// --- Containerul (mm): ușa, stivuirea, sarcina utilă ---

/** 40' HC cu măsurile minime ISO și ușa minimă (MSC.1/Circ.1498, fig. 3.5 și 1.2.1.4.5). */
const hc40 = (extra = {}) => ({ l: 11_998, w: 2_330, h: 2_655, door: { w: 2_286, h: 2_566 }, payload: 26_480, ...extra });
const euro = (id, extra = {}) => ({ id, l: 1_200, w: 800, h: 1_000, kg: 500, stackable: true, ...extra });

test("ușa: mai înalt decât ea nu intră, deși ar încăpea în interior", () => {
  const { placed, rejected } = packAll(hc40(), [euro("înalt", { h: 2_600 })]);

  assert.equal(placed.length, 0);
  assert.deepEqual(rejected.map(({ item, reason }) => [item.id, reason]), [["înalt", REASONS.door]]);
});

test("ușa: un articol mai lat decât ea intră pe latura îngustă, deci stă rotit", () => {
  const { placed, rejected } = packAll(hc40(), [
    { id: "lat", l: 1_000, w: 2_300, h: 1_000, kg: 100 },
    { id: "pătrat", l: 2_300, w: 2_300, h: 1_000, kg: 100 },
  ]);

  assert.deepEqual(ids(placed), [{ id: "lat", x: 0, y: 0, z: 0, l: 2_300, w: 1_000, h: 1_000 }]);
  assert.deepEqual(rejected.map(({ item, reason }) => [item.id, reason]), [["pătrat", REASONS.door]]);
});

test("fără ușă (prelata, încărcată pe lateral), se folosește toată lățimea", () => {
  const { placed } = packAll(hc40({ door: null }), [{ id: "lat", l: 1_000, w: 2_300, h: 1_000, kg: 100 }]);

  assert.equal(placed[0].w, 2_300);
});

test("stivuirea: peste un palet care nu se stivuiește nu se pune nimic, iar unul care nu se stivuiește nu urcă pe altul", () => {
  const space = hc40({ l: 1_200, w: 800 }); // loc pentru un singur palet pe podea
  const { placed, rejected } = packAll(space, [
    euro("jos", { stackable: false }),
    euro("sus"),
  ]);
  assert.deepEqual(placed.map(({ item }) => item.id), ["jos"]);
  assert.deepEqual(rejected.map(({ item, reason }) => [item.id, reason]), [["sus", REASONS.room]]);

  const second = packAll(space, [euro("jos"), euro("sus", { stackable: false })]);
  assert.deepEqual(second.placed.map(({ item }) => item.id), ["jos"]);

  const both = packAll(space, [euro("jos"), euro("sus")]);
  assert.deepEqual(both.placed.map(({ item, y }) => [item.id, y]), [["jos", 0], ["sus", 1_000]]);
});

test("sarcina utilă: ce ar trece de ea rămâne afară, dar unul mai ușor după el încă intră", () => {
  const { placed, rejected } = packAll(hc40({ payload: 1_000 }), [
    euro("a", { kg: 600 }),
    euro("b", { kg: 600 }),
    euro("c", { kg: 400 }),
  ]);

  assert.deepEqual(placed.map(({ item }) => item.id), ["a", "c"]);
  assert.deepEqual(rejected.map(({ item, reason }) => [item.id, reason]), [["b", REASONS.payload]]);
});

test("sarcina utilă necunoscută (null): greutatea nu oprește nimic", () => {
  const { placed } = packAll(hc40({ payload: null }), [euro("a", { kg: 50_000 })]);

  assert.equal(placed.length, 1);
});

// --- Așezarea cea mai plină: paleții de pe podea, cât spun fișele ---

const floor = (space, pallet) => {
  const items = Array.from({ length: 60 }, (_, i) => ({ id: i, ...pallet, h: 1_000, kg: 300, stackable: false }));
  const { placed } = packBest(space, items);
  assert.ok(placed.every((box) => problem(space, placed, box) === null), "fiecare poziție respectă regulile");
  assert.deepEqual(new Set(placed.map(({ item }) => item)).size, placed.length, "fiecare marfă primită, o dată");
  return placed.length;
};

test("paleții de pe podea: 11 EUR într-un 20', 23 într-un 40' HC (măsurile minime ISO), 34 EUR și 26 industriali pe o prelată", () => {
  const dv20 = { l: 5_867, w: 2_330, h: 2_350, door: { w: 2_286, h: 2_261 } };
  // prelata de 13,62 × 2,48 m: Schmitz Cargobull S.CS, „34 Euro pallets or 26 ISO pallets”
  const curtainsider = { l: 13_620, w: 2_480, h: 2_650, door: null };
  const eur = { l: 1_200, w: 800 };
  const industrial = { l: 1_200, w: 1_000 };

  assert.equal(floor(dv20, eur), 11);
  assert.equal(floor(hc40(), eur), 23, "un culoar de 14 pe lat (800 mm) și unul de 9 pe lung (1.200 mm)");
  assert.equal(floor(curtainsider, eur), 34);
  assert.equal(floor(curtainsider, industrial), 26);
});

// --- Mutarea de mână: aceleași reguli, pentru o singură poziție ---

test("mutarea: unde cade un palet tras peste alții și ce nu e voie", () => {
  const space = hc40();
  const placed = [
    { x: 0, y: 0, z: 0, l: 1_200, w: 800, h: 1_000, item: euro("a") },
    { x: 0, y: 0, z: 800, l: 1_200, w: 800, h: 1_200, item: euro("b", { stackable: false }) },
  ];
  const at = (x, z, extra = {}) => ({ x, z, l: 1_200, w: 800, h: 1_000, item: euro("nou"), ...extra });

  assert.equal(restingHeight(placed, at(3_000, 0)), 0, "pe podea, unde nu e nimic");
  assert.equal(restingHeight(placed, at(0, 0)), 1_000, "pe paletul a");
  assert.equal(restingHeight(placed, at(0, 400)), 1_200, "peste a și b: pe cel mai înalt");

  const drop = (box) => ({ ...box, y: restingHeight(placed, box) });
  assert.equal(problem(space, placed, drop(at(3_000, 0))), null);
  assert.equal(problem(space, placed, drop(at(0, 0))), null, "peste a, care se stivuiește");
  assert.equal(problem(space, placed, drop(at(0, 800))), "sub el e marfă care nu se stivuiește");
  assert.equal(problem(space, placed, drop(at(0, 0, { item: euro("nou", { stackable: false }) }))), "nu se stivuiește");
  assert.equal(problem(space, placed, drop(at(700, 0))), "nu stă pe destulă marfă", `sub ${MIN_SUPPORT * 100}% din bază`);
  assert.equal(problem(space, placed, { ...at(600, 0), y: 0 }), "se suprapune cu altă marfă");
  assert.equal(problem(space, placed, drop(at(11_000, 0))), "iese din spațiu");
  assert.equal(problem(space, placed, drop(at(3_000, 0, { w: 2_300, l: 800 }))), "nu trece prin ușă");

  const above = drop(at(0, 0));
  assert.deepEqual(onTop([...placed, above], placed[0]), [above], "a nu se mai poate muta: are marfă deasupra");
  assert.deepEqual(onTop([...placed, above], placed[1]), []);
});

test("mutarea: paletul tras aproape de perete sau de vecin se lipește de el", () => {
  const space = hc40();
  const neighbour = { x: 2_000, y: 0, z: 0, l: 1_200, w: 800, h: 1_000, item: euro("vecin") };
  const dragged = (x, z) => ({ x, y: 0, z, l: 1_200, w: 800, h: 1_000, item: euro("tras") });

  assert.deepEqual(snap(space, [neighbour], dragged(30, 1_000), 50), { x: 0, z: 1_000 }, "de peretele din față");
  assert.deepEqual(snap(space, [neighbour], dragged(3_230, 1_510), 50), { x: 3_200, z: 1_530 }, "în spatele vecinului, lângă peretele din dreapta");
  assert.deepEqual(snap(space, [neighbour], dragged(5_000, 1_000), 50), { x: 5_000, z: 1_000 }, "departe de toate: rămâne unde e");
});

// --- Echilibrul (Codul CTU, anexa 7) ---

const row = (x, kg, y = 0) => ({ x, y, z: 0, l: 1_200, w: 2_330, h: 1_000, item: { kg } });

test("centrul de greutate: media pozițiilor, cu greutatea fiecăruia", () => {
  const centre = centreOfGravity([row(0, 300), row(1_200, 100)]);

  assert.deepEqual(centre, { x: 900, y: 500, z: 1_165, kg: 400 });
  assert.equal(centreOfGravity([row(0, 0)]), null, "fără greutăți nu se știe");
});

test("pe lungime, la container: banda de 5% din lungime e bună, până la 10% doar cu spreadere care compensează", () => {
  const space = { l: 10_000, w: 2_330, h: 2_655, kind: "container" };
  const centredAt = (x) => balance(space, [{ x: x - 600, y: 0, z: 0, l: 1_200, w: 2_330, h: 1_000, item: { kg: 1_000 } }]);

  assert.equal(centredAt(5_250).along.level, "ok");
  assert.equal(centredAt(4_700).along.level, "spreader");
  assert.equal(centredAt(5_600).along.level, "off");
  assert.equal(centredAt(5_250).along.offset, 250);
  assert.equal(centredAt(5_250).along.ratio, 0.025);
});

test("pe lungime, la camion: limita e în diagrama vehiculului; pe înălțime, sub jumătatea spațiului", () => {
  const truck = { l: 13_620, w: 2_480, h: 2_650, kind: "truck" };

  const low = balance(truck, [row(0, 1_000)]);
  assert.equal(low.along.level, "diagram");
  assert.equal(low.low, true);

  const high = balance(truck, [row(0, 100), row(0, 1_000, 1_000)]);
  assert.equal(high.low, false, "centrul la 1,41 m, peste 1,325 m");
});

test("o încărcătură parțială se mută spre uși, cât să aibă centrul la mijloc; una plină rămâne", () => {
  const space = { l: 10_000, w: 2_330, h: 2_655, kind: "container" };
  const partial = [row(0, 1_000), row(1_200, 1_000)]; // centrul la 1.200 mm de capăt

  const moved = centred(space, partial);
  assert.deepEqual(moved.map((box) => box.x), [3_800, 5_000]);
  assert.equal(centreOfGravity(moved).x, 5_000);
  assert.equal(balance(space, moved).along.level, "ok");

  const heavyAtTheEnd = [row(0, 100), row(8_800, 5_000)]; // centrul deja spre uși: nu se mută înapoi
  assert.equal(centred(space, heavyAtTheEnd), heavyAtTheEnd);

  // până la 9.600 mm: doar 400 mm liberi la uși
  const full = Array.from({ length: 8 }, (_, i) => row(i * 1_200, 1_000)); // centrul la 4.800: 200 mm spre uși
  assert.deepEqual(centred(space, full).map((box) => box.x).slice(0, 2), [200, 1_400]);
  const heavyFront = full.map((box, i) => (i === 0 ? row(0, 5_000) : box)); // centrul la 3.400: cât e loc
  assert.deepEqual(centred(space, heavyFront).map((box) => box.x).slice(0, 2), [400, 1_600]);
});
