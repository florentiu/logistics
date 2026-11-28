// Starea editorului Configurației (web/src/warehouse/layout-editor.ts): documentul cu istoricul lui (anularea și
// refacerea), elementele alese și ce s-a copiat. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { normalizeLayout } from "../../web/src/warehouse/layout.ts";
import { move, remove } from "../../web/src/warehouse/layout-edit.ts";
import { HISTORY, editorReducer, initialEditor, pickedOf } from "../../web/src/warehouse/layout-editor.ts";

const rack = (row, z) => ({
  id: `rack-${row}`, row, type: "pallet", x: 3_000, z, rotation: 0, depth: 1_000, height: 3_500, numbering: "forward",
  bays: [{ width: 1_800 }], levels: [{ elevation: 150 }], skip: [],
});
const layout = normalizeLayout({
  version: 1, building: { length: 30_000, width: 20_000, height: 8_000 },
  racks: [rack("A", 4_000), rack("B", 9_000)],
  zones: [{ id: "zone-1", kind: "staging", x: 20_000, z: 1_000, length: 6_000, width: 4_000 }],
});

const commit = (state, next, select) => editorReducer(state, { type: "commit", layout: next, select });

test("o schimbare intră în istoric: se anulează, se reface, iar una nouă uită ce era de refăcut", () => {
  const start = initialEditor(layout);
  const moved = commit(start, move(layout, ["rack-A"], 500, 0));
  assert.equal(moved.layout.racks[0].x, 3_500);
  const undone = editorReducer(moved, { type: "undo" });
  assert.equal(undone.layout, layout);
  assert.equal(editorReducer(undone, { type: "redo" }).layout, moved.layout);
  const other = commit(undone, move(layout, ["rack-B"], 0, 500));
  assert.deepEqual(other.future, [], "după o schimbare nouă nu mai e nimic de refăcut");
  assert.equal(editorReducer(start, { type: "undo" }), start, "nimic de anulat");
  assert.equal(commit(start, layout), start, "același document: nicio schimbare");
});

test("istoricul ține cele mai noi " + HISTORY + " de schimbări", () => {
  let state = initialEditor(layout);
  for (let i = 0; i < HISTORY + 5; i++) state = commit(state, move(state.layout, ["rack-A"], 100, 0));
  assert.equal(state.past.length, HISTORY);
  for (let i = 0; i < HISTORY; i++) state = editorReducer(state, { type: "undo" });
  assert.equal(state.layout.racks[0].x, 3_000 + 5 * 100, "primele schimbări nu se mai pot anula");
});

test("alegerea: un clic alege un element, Shift + clic adaugă sau scoate; ce nu mai e în document iese din alegere", () => {
  let state = editorReducer(initialEditor(layout), { type: "pick", id: "rack-A", additive: false });
  state = editorReducer(state, { type: "pick", id: "zone-1", additive: true });
  assert.deepEqual(pickedOf(state).map(({ kind, item }) => [kind, item.id]), [["rack", "rack-A"], ["zone", "zone-1"]]);
  state = editorReducer(state, { type: "pick", id: "rack-A", additive: true });
  assert.deepEqual(state.selection, ["zone-1"]);
  assert.deepEqual(editorReducer(state, { type: "pick", id: null, additive: false }).selection, []);

  const both = editorReducer(state, { type: "select", ids: ["rack-B", "zone-1"] });
  const gone = commit(both, remove(both.layout, ["rack-B"]));
  assert.deepEqual(gone.selection, ["zone-1"]);
  assert.deepEqual(commit(both, remove(both.layout, ["rack-B"]), []).selection, [], "cu o alegere nouă dată");
});

test("copierea și lipirea: copiile au rânduri noi, sunt alese și se pot anula", () => {
  let state = editorReducer(initialEditor(layout), { type: "select", ids: ["rack-A"] });
  state = editorReducer(state, { type: "copy" });
  assert.deepEqual(state.clipboard.map(({ kind, item }) => [kind, item.row]), [["rack", "A"]]);
  const pasted = editorReducer(state, { type: "paste", at: { x: 15_000, z: 14_000 } });
  assert.equal(pasted.layout.racks.length, 3);
  const [copy] = pickedOf(pasted);
  assert.deepEqual([copy.kind, copy.item.row], ["rack", "C"]);
  assert.equal(editorReducer(pasted, { type: "undo" }).layout, layout);
  // copierea ține ce era atunci: o mutare a raftului după copiere nu schimbă copia
  const later = commit(state, move(state.layout, ["rack-A"], 0, 300));
  assert.equal(later.clipboard[0].item.z, 4_000);
  assert.equal(editorReducer(editorReducer(initialEditor(layout), { type: "copy" }), { type: "paste", at: null }).past.length, 0, "nimic copiat: nimic lipit");
});
