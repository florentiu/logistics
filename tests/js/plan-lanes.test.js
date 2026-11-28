import assert from 'node:assert/strict';
import { test } from 'node:test';
import { firstGroup, laneOf, lanesOf, placeOf, tripIndex } from '../../web/src/planning/lanes.ts';

const settings = { cutoff: '16:00', planningEnd: '19:00', maxRouteKm: 800, carriers: [{ id: 'platforma', name: 'Platformă', color: 1 }, { id: 'curier', name: 'Curier', color: 2 }] };
const lanes = lanesOf(settings);

test('coloanele planului: Neplanificate, flota, apoi transportatorii din Setări, fiecare cu culoarea temei', () => {
  assert.deepEqual(lanes.map(({ id, color, carrier }) => [id, color, carrier]), [
    ['neplanificat', 'neplanificat', false],
    ['flota', 'flota', false],
    ['platforma', 'carrier-1', true],
    ['curier', 'carrier-2', true],
  ]);
  assert.deepEqual(laneOf(lanes, 'sters'), { id: 'sters', label: 'sters', one: 'sters', color: 'neplanificat', carrier: false }); // un transportator șters între timp
});

test('locul unei comenzi e în forma unei mutări: mașina, la flotă; altfel coloana', () => {
  assert.equal(placeOf({ method: 'flota', vehicleId: 'v2' }), 'vehicle:v2');
  assert.equal(placeOf({ method: 'curier', vehicleId: null }), 'curier');
  const plan = { vehicles: [{ id: 'v1' }, { id: 'v2' }] };
  assert.equal(tripIndex(plan, 'v2'), 1);
  assert.equal(tripIndex(plan, 'v9'), 0);
});

test('pe ecran îngust se arată întâi ce cere o decizie', () => {
  const totals = (counts) => Object.fromEntries(Object.entries(counts).map(([lane, count]) => [lane, { count, kg: 0, m3: 0, parcels: 0, cost: 0 }]));
  assert.equal(firstGroup({ totals: totals({ neplanificat: 2, flota: 5 }), vehicles: [{ overM3: true }] }, lanes), 'neplanificat');
  assert.equal(firstGroup({ totals: totals({ neplanificat: 0, flota: 5 }), vehicles: [{ overM3: true }] }, lanes), 'flota');
  assert.equal(firstGroup({ totals: totals({ neplanificat: 0, flota: 0, curier: 3 }), vehicles: [] }, lanes), 'curier');
  assert.equal(firstGroup({ totals: totals({}), vehicles: [] }, lanes), 'neplanificat');
});
