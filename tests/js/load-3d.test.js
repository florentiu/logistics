// Încărcarea 3D a unei mașini (web/src/warehouse/load-3d.ts): coletele dubei, așezate în ordinea încărcării, și ce
// scrie sub dubă. node --test (npm test).

import assert from 'node:assert/strict';
import { test } from 'node:test';
import { packedVan, vanSummary } from '../../web/src/warehouse/load-3d.ts';

const scene = (cargo, orders) => ({ vehicle: { id: '1', plate: 'B 01 LOG', type: 'Dubă', cargo, driver: null }, company: 'Acme', orders });

test('coletele intră în ordinea încărcării (ultima oprire întâi) și, din fiecare comandă, întâi cele mari', () => {
  const layout = packedVan(scene({ l: 420, w: 175, h: 180 }, [
    { number: 'CMD-2', stop: 2, parcels: [{ l: 40, w: 30, h: 30 }, { l: 120, w: 80, h: 100 }] },
    { number: 'CMD-1', stop: 1, parcels: [{ l: 60, w: 40, h: 40 }] },
  ]));

  assert.deepEqual(layout.placed.map(({ item }) => [item.order, item.stop, item.l * item.w * item.h]), [
    ['CMD-2', 2, 120 * 80 * 100],
    ['CMD-2', 2, 40 * 30 * 30],
    ['CMD-1', 1, 60 * 40 * 40],
  ]);
  assert.deepEqual([layout.placed[0].x, layout.placed[0].y], [0, 0]); // cel mai mare, primul, la peretele cabinei
  assert.deepEqual(layout.rejected, []);
});

test('sub dubă: câte colete sunt în ea și câte nu încap, ale tuturor sau ale opririi alese', () => {
  // un metru cub: al doilea colet mare nu mai încape, cel mic intră lângă primul
  const layout = packedVan(scene({ l: 100, w: 100, h: 100 }, [
    { number: 'CMD-2', stop: 2, parcels: [{ l: 80, w: 80, h: 80 }, { l: 80, w: 80, h: 80 }] },
    { number: 'CMD-1', stop: 1, parcels: [{ l: 20, w: 20, h: 20 }] },
  ]));

  assert.equal(vanSummary(layout, null), '2 colete în dubă · 1 colet nu încape în așezarea calculată');
  assert.equal(vanSummary(layout, 'CMD-2'), '1 colet în dubă · 1 colet nu încape în așezarea calculată');
  assert.equal(vanSummary(layout, 'CMD-1'), '1 colet în dubă');
});
