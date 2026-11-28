// Locațiile (web/src/warehouse/locations.ts): cum se descrie un rând pe hartă și cum se împart etichetele pe pagini.
// node --test (npm test).

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { labelPages, labelsTitle, rowSummary } from '../../web/src/warehouse/locations.ts';

const row = (type, typeTitle, columns, levels) => ({
  name: 'A',
  type,
  typeTitle,
  columns: Array.from({ length: columns }, (_, index) => index + 1),
  levels: Array.from({ length: levels }, (_, index) => ({ level: levels - index, cells: [] })),
});

test('un rând: felul (fără paleți, cel obișnuit), coloanele (la stivuirea la sol, locurile) și nivelurile', () => {
  assert.equal(rowSummary(row('shelf', 'Polițe', 3, 3)), 'Polițe · 3 coloane · 3 niveluri');
  assert.equal(rowSummary(row('floor', 'Stivuire la sol', 4, 2)), 'Stivuire la sol · 4 locuri · 2 niveluri');
  assert.equal(rowSummary(row('floor', 'Stivuire la sol', 1, 1)), 'Stivuire la sol · un loc · un nivel');
  assert.equal(rowSummary(row('pallet', 'Paleți', 1, 1)), 'O coloană · un nivel');
  assert.equal(rowSummary(row(null, null, 20, 4)), '20 de coloane · 4 niveluri'); // fără configurație publicată
});

test('etichetele pe pagini: 24 pe o foaie A4, câte una pe rolă', () => {
  const labels = Array.from({ length: 25 }, (_, index) => ({ code: `A-${index}` }));
  assert.deepEqual(labelPages(labels, 'a4').map((page) => page.length), [24, 1]);
  assert.deepEqual(labelPages(labels.slice(0, 2), 'roll').map((page) => page.map((label) => label.code)), [['A-0'], ['A-1']]);
  assert.deepEqual(labelPages([], 'a4'), []);
});

test('câte sunt: etichete sau plăcuțe de rând', () => {
  assert.equal(labelsTitle(1, 'a4'), 'o etichetă');
  assert.equal(labelsTitle(24, 'roll'), '24 de etichete');
  assert.equal(labelsTitle(1, 'rows'), 'o plăcuță de rând');
  assert.equal(labelsTitle(2, 'rows'), '2 plăcuțe de rând');
});
