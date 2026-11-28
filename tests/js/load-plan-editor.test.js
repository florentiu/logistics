// Editorul unei simulări de încărcare (web/src/load-plans/load-plan-editor.ts): marfa și spațiul, așezarea automată,
// mutările de mână cu „Anulează”, ce se salvează și când. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import {
  arranged,
  dragged,
  editorReducer,
  goodsFromChoice,
  goodsStates,
  initialState,
  planToSave,
  rotated,
  summaryOf,
} from "../../web/src/load-plans/load-plan-editor.ts";

const twenty = { key: "20dv", name: "20' DV", kind: "container", body: "dry", length: 5_867, width: 2_330, height: 2_350, door: { width: 2_286, height: 2_261 }, payload: 28_180 };
const eur = (fields = {}) => ({ id: "m1", kind: "pallet", name: "Palet EUR", length: 1_200, width: 800, height: 1_000, weight: 450, stackable: false, quantity: 11, product: null, ...fields });
const plan = (fields = {}) => ({ id: 7, name: "Import", space: twenty, goods: [eur()], placements: [], version: 3, savedAt: "2026-11-28T10:00:00+02:00", savedBy: "Ana", ...fields });
const run = (state, ...actions) => actions.reduce(editorReducer, state);

test("la deschidere: așezarea salvată; fără ea, cea automată, de salvat", () => {
  const fresh = initialState(plan());
  assert.equal(fresh.layout.placed.length, 11, "11 paleți EUR într-un 20' (culoarele pe lat și pe lung)");
  assert.equal(fresh.revision, 1, "abia așezată: se salvează");

  const saved = initialState(plan({ placements: [{ goods: "m1", x: 0, y: 0, z: 0, turned: true }] }));
  assert.equal(saved.revision, 0);
  assert.equal(saved.layout.placed.length, 1);
  assert.deepEqual([saved.layout.placed[0].l, saved.layout.placed[0].w], [800, 1_200], "rotită");
  assert.equal(saved.layout.rejected.length, 10, "restul, afară");
});

test("marfa scrisă se așază din nou abia după pauza în tastare; bifa, adăugarea și scoaterea, pe loc", () => {
  let state = initialState(plan({ placements: [{ goods: "m1", x: 0, y: 0, z: 0 }] }));
  state = run(state, { type: "goods", id: "m1", field: "quantity", value: 2 });
  assert.equal(state.arrangeDue, true);
  assert.equal(state.layout.placed.length, 1, "până la pauză, așezarea de dinainte");
  assert.equal(state.revision, 0, "nimic de salvat încă");
  state = run(state, { type: "arrange" });
  assert.deepEqual([state.arrangeDue, state.layout.placed.length, state.revision], [false, 2, 1]);

  // o latură a spațiului scrisă: scena și cifrele rămân în spațiul de dinainte până la pauză
  const before = state.layout.space;
  state = run(state, { type: "space", field: "length", value: 6_000 });
  assert.equal(state.layout.space, before);
  state = run(state, { type: "arrange" });
  assert.equal(state.layout.space.length, 6_000);
  state = run(state, { type: "space", field: "doorWidth", value: 2_000 });
  assert.deepEqual(state.draft.space.door, { width: 2_000, height: 2_261 });
  state = run(state, { type: "arrange" });

  state = run(state, { type: "add", goods: goodsFromChoice("box", state.draft.goods) });
  assert.equal(state.draft.goods.at(-1).id, "m2");
  assert.equal(state.revision, 4);
  assert.equal(goodsStates(state).get("m2").ready, false, "cutia nouă: de completat");
  state = run(state, { type: "remove", id: "m2" }, { type: "stackable", id: "m1", stackable: true });
  assert.equal(state.revision, 6);
  assert.equal(state.draft.goods[0].stackable, true);
});

test("marfa nouă: paletul ales cu laturile lui, cutia de completat, produsul din fișă cu paletul plin", () => {
  assert.deepEqual(goodsFromChoice("pallet:1200:1000", [eur()]), {
    id: "m2", kind: "pallet", name: "Palet industrial", length: 1_200, width: 1_000, height: null, weight: null, stackable: false, quantity: null, product: null,
  });
  assert.equal(goodsFromChoice("pallet", []).name, "Palet");
  assert.deepEqual(goodsFromChoice("box", [eur({ id: "m2" })]), {
    id: "m3", kind: "box", name: "Cutie", length: null, width: null, height: null, weight: null, stackable: true, quantity: null, product: null,
  });
});

test("în spațiu și afară, pe fiecare marfă, cu motivul", () => {
  const state = initialState(plan({ goods: [eur({ quantity: 14 })] }));
  assert.deepEqual(goodsStates(state).get("m1"), { ready: true, inside: 11, outside: 3, reasons: ["nu mai încape"] });
});

test("mutarea de mână: lipită de pereți și vecini, roșie unde nu poate sta, cu „Anulează”", () => {
  // doi paleți unul lângă altul, pe lățime, mutați spre mijlocul lungimii (centrul de greutate)
  let state = initialState(plan({ goods: [eur({ quantity: 2, stackable: true })] }));
  const [a, b] = state.layout.placed;
  assert.deepEqual([a.x, a.z, b.x, b.z], [2_334, 0, 2_334, 800]);

  // trasă aproape de capăt: se lipește de el
  const near = dragged(state, 1, { x: 20, z: 800 });
  assert.deepEqual([near.blocked, near.problem, near.box.x, near.box.y], [null, null, 0, 0]);
  // lăsată peste vecin: stă pe el (amândoi se stivuiesc)
  const onto = dragged(state, 1, { x: 2_320, z: 30 });
  assert.deepEqual([onto.problem, onto.box.x, onto.box.z, onto.box.y], [null, 2_334, 0, 1_000]);
  assert.equal(dragged(state, 1, { x: 9_000, z: 0 }).problem, "iese din spațiu");

  state = run(state, { type: "move", index: 1, box: onto.box });
  assert.deepEqual([state.selected, state.history.length, state.revision], [1, 1, 2]);
  assert.equal(dragged(state, 0, { x: 3_000, z: 0 }).blocked, "Are marfă deasupra: mută întâi ce e peste ea.");

  state = run(state, { type: "undo" });
  assert.deepEqual([state.selected, state.history.length, state.revision], [null, 0, 3]);
  assert.equal(state.layout.placed[1].y, 0);
});

test("rotirea, în jurul mijlocului; refuzată unde nu încape sau cu marfă deasupra", () => {
  const state = initialState(plan({ goods: [eur({ quantity: 1 })], placements: [{ goods: "m1", x: 1_000, y: 0, z: 500 }] }));
  const turned = rotated(state, 0);
  assert.equal(turned.problem, null);
  assert.deepEqual([turned.box.x, turned.box.z, turned.box.l, turned.box.w], [1_200, 300, 800, 1_200], "în jurul mijlocului");
  // lipit de perete (așezarea automată): rotit, ar ieși prin el
  assert.equal(rotated(initialState(plan({ goods: [eur({ quantity: 1 })] })), 0).problem, "iese din spațiu");

  const tight = initialState(plan({ space: { ...twenty, width: 1_000 }, goods: [eur({ quantity: 1 })] }));
  assert.equal(rotated(tight, 0).problem, "iese din spațiu");
});

test("„Așază automat” se poate anula, ca o mutare", () => {
  let state = initialState(plan({ goods: [eur({ quantity: 2 })] }));
  const before = state.layout.placed;
  state = run(state, { type: "move", index: 0, box: dragged(state, 0, { x: 3_000, z: 0 }).box }, { type: "arrange", undoable: true });
  assert.equal(state.history.length, 2);
  state = run(state, { type: "undo" }, { type: "undo" });
  assert.deepEqual(state.layout.placed, before);
});

test("se salvează doar o simulare completă: numele, măsurile spațiului și ale mărfii", () => {
  const state = initialState(plan());
  const saved = planToSave(state);
  assert.equal(saved.name, "Import");
  assert.equal(saved.placements.length, 11);
  assert.ok(saved.placements.every((placement) => placement.goods === "m1"));

  assert.equal(planToSave(run(state, { type: "name", name: "  " })), null);
  assert.equal(planToSave(run(state, { type: "space", field: "length", value: null })), null);
  assert.equal(planToSave(run(state, { type: "goods", id: "m1", field: "weight", value: null })), null);
});

test("rezumatul: bucățile puse, volumul, greutatea, podeaua și echilibrul", () => {
  const summary = summaryOf(initialState(plan({ goods: [eur({ quantity: 2 })] })));
  assert.deepEqual([summary.placed, summary.total, summary.kg], [2, 2, 900]);
  assert.ok(Math.abs(summary.volume - (2 * 1_200 * 800 * 1_000) / (5_867 * 2_330 * 2_350)) < 1e-9);
  assert.equal(summary.balance.along.level, "ok", "o încărcătură parțială, mutată spre mijloc");
  assert.ok(summary.floor > 0 && summary.floor <= 5_867);
});

test("arranged: fără spațiu complet, toată marfa rămâne afară, fără motiv", () => {
  const draft = { ...initialState(plan()).draft, space: { ...twenty, height: null } };
  const layout = arranged(draft);
  assert.equal(layout.placed.length, 0);
  assert.equal(layout.rejected.length, 11);
  assert.ok(layout.rejected.every((entry) => entry.reason === null));
});
