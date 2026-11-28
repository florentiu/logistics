import assert from 'node:assert/strict';
import { test } from 'node:test';
import { checkInSchema, resolveSchema } from '../../web/src/inbound/arrival-schemas.ts';
import { awbSchema, shipmentResolveSchema, statusSchema } from '../../web/src/shipping/shipment-schemas.ts';
import { blockSchema, pickSchema, productSchema, putawaySchema, relocateSchema, rowsSchema } from '../../web/src/warehouse/step-schemas.ts';

/** Erorile unei scheme: calea din formular → mesajul. */
function errors(schema, value) {
  const result = schema.safeParse(value);
  return result.success ? {} : Object.fromEntries(result.error.issues.map((issue) => [issue.path.join('.'), issue.message]));
}

test('sosirea: numărul camionului se cere; nota unei rezolvări are 3–200 de caractere', () => {
  assert.deepEqual(errors(checkInSchema, { plate: '  ' }), { plate: 'Scrie numărul de înmatriculare al camionului.' });
  assert.deepEqual(errors(resolveSchema, { note: ' ok ' }), { note: 'Scrie pe scurt cum s-a rezolvat (de exemplu: furnizorul trimite diferența).' });
  assert.deepEqual(errors(resolveSchema, { note: 'x'.repeat(201) }), { note: 'Rezolvarea are cel mult 200 de caractere.' });
  assert.deepEqual(errors(resolveSchema, { note: 'Furnizorul trimite diferența.' }), {});
});

test('expedierea: AWB-ul are 4–40 de litere, cifre sau liniuțe; nota cel mult 200; la lămurire se alege ce s-a întâmplat', () => {
  assert.deepEqual(errors(awbSchema, { awb: 'AB1' }), { awb: 'AWB-ul are 4–40 de litere, cifre sau liniuțe.' });
  assert.deepEqual(errors(awbSchema, { awb: ' 1234-ab ' }), {});
  assert.deepEqual(errors(statusSchema, { note: 'x'.repeat(201) }), { note: 'Nota are cel mult 200 de caractere.' });
  assert.deepEqual(errors(shipmentResolveSchema, { done: null, awb: '' }), { done: 'Alege ce s-a întâmplat.' });
  assert.deepEqual(errors(shipmentResolveSchema, { done: 'yes', awb: '' }), {}); // AWB-ul de după o generare reușită îl cere serverul
});

test('fișa produsului: denumirea, unitatea și măsurile paletului (gol: nu se știe)', () => {
  const sheet = { name: 'Șurub', unit: 'BUC', palletLength: null, palletWidth: null, palletHeight: null, palletWeight: null, perPallet: null, stackable: '', rotation: '' };
  assert.deepEqual(productSchema.parse(sheet), { ...sheet, stackable: null, rotation: null });
  assert.deepEqual(
    errors(productSchema, { ...sheet, name: ' ', unit: 'BUCATI-MULTE', palletLength: 0, palletWidth: 1.5, palletWeight: 0, perPallet: 1_000_001 }),
    {
      name: 'Scrie denumirea produsului.',
      unit: 'Unitatea de măsură are 1–10 caractere (BUC, KG).',
      palletLength: 'Laturile paletului sunt între 1 și 20.000 mm.',
      palletWidth: 'Laturile paletului sunt între 1 și 20.000 mm.',
      palletWeight: 'Paletul plin cântărește între 0,001 și 50.000 kg, cu cel mult 3 zecimale.',
      perPallet: 'Pe un palet intră între 1 și 1.000.000 de bucăți.',
    },
  );
  assert.equal(productSchema.parse({ ...sheet, stackable: 'false' }).stackable, false);
});

test('depozitarea: raftul se cere, cantitatea e pozitivă și cel mult cât e în recepție', () => {
  const schema = putawaySchema({ productName: 'Șurub', quantity: 12, unit: 'BUC' });
  assert.deepEqual(schema.parse({ location: ' a-01-2 ', quantity: 12 }), { location: 'A-01-2', quantity: 12 });
  assert.deepEqual(errors(schema, { location: ' ', quantity: null }), { location: 'Scrie raftul.', quantity: 'Scrie cantitatea.' });
  assert.deepEqual(errors(schema, { location: 'A', quantity: 13 }), { quantity: 'Din Șurub poți depozita cel mult 12 BUC.' });
  assert.deepEqual(errors(schema, { location: 'A', quantity: 0.0005 }), { quantity: 'Cantitatea are cel mult 3 zecimale.' });
});

test('mutarea între rafturi: raftul se cere, cantitatea e pozitivă și cel mult cât e pe raftul de plecare', () => {
  const schema = relocateSchema({ name: 'Șurub', quantity: 6, unit: 'BUC' }, 'A-01-1');
  assert.deepEqual(schema.parse({ to: ' b-04-2 ', quantity: 6 }), { to: 'B-04-2', quantity: 6 });
  assert.deepEqual(errors(schema, { to: ' ', quantity: null }), { to: 'Scrie raftul.', quantity: 'Scrie cantitatea.' });
  assert.deepEqual(errors(schema, { to: 'B', quantity: 7 }), { quantity: 'De pe A-01-1 poți muta cel mult 6 BUC de Șurub.' });
  assert.deepEqual(errors(schema, { to: 'B', quantity: 0 }), { quantity: 'De pe A-01-1 poți muta cel mult 6 BUC de Șurub.' });
  assert.deepEqual(errors(schema, { to: 'B', quantity: 1.0005 }), { quantity: 'Cantitatea are cel mult 3 zecimale.' });
});

test('blocarea unei locații: motivul are 3–120 de caractere', () => {
  assert.deepEqual(errors(blockSchema, { reason: ' ok ' }), { reason: 'Scrie de ce e blocată locația (de exemplu: raft deteriorat).' });
  assert.deepEqual(errors(blockSchema, { reason: 'x'.repeat(121) }), { reason: 'Motivul are cel mult 120 de caractere.' });
  assert.deepEqual(blockSchema.parse({ reason: ' Raft deteriorat ' }), { reason: 'Raft deteriorat' });
});

test('culegerea: de pe fiecare raft, între 0 și cât e de cules (rândurile fără stoc nu au câmp)', () => {
  const pick = {
    lines: [
      { index: 0, location: 'A-01', quantity: 5, unit: 'BUC' },
      { index: 1, location: null, quantity: 2, unit: 'BUC' },
      { index: 2, location: 'B-02', quantity: 1.5, unit: 'KG' },
    ],
  };
  assert.deepEqual(errors(pickSchema(pick), { picked: [5, 0] }), {});
  assert.deepEqual(errors(pickSchema(pick), { picked: [null, 2] }), {
    'picked.0': 'Scrie cât ai cules (0 dacă nimic).',
    'picked.1': 'Se culeg între 0 și 1,5 KG.',
  });
});

test('rândurile de generat: măsurile în metri ies în mm; limitele sunt ale regulilor configurației', () => {
  const rows = {
    type: 'pallet', rows: 6, bays: 10, bayWidth: 1.8, depth: 1.1, levels: 4, firstLevel: 0.15, pitch: 1.5, aisle: 3,
    x: 3, z: 4.5, direction: 'x', column01: 'end', firstRow: ' b ', storageClass: '', backToBack: true, markAisles: true,
  };
  const parsed = rowsSchema.parse(rows);
  assert.deepEqual([parsed.bayWidth, parsed.depth, parsed.firstLevel, parsed.pitch, parsed.aisle, parsed.x, parsed.z], [1_800, 1_100, 150, 1_500, 3_000, 3_000, 4_500]);
  assert.deepEqual([parsed.firstRow, parsed.storageClass], ['B', null]);
  assert.deepEqual(errors(rowsSchema, { ...rows, bays: 0, bayWidth: 12, levels: 2.5, aisle: null, firstRow: 'A1' }), {
    bays: 'Raftul are între 1 și 200 de coloane.',
    bayWidth: 'O coloană are între 0,3 și 10 m.',
    levels: 'Raftul are între 1 și 30 de niveluri.',
    aisle: 'Culoarul are între 0,8 și 10 m.',
    firstRow: 'Primul rând are 1–4 litere (A, AA).',
  });
});
