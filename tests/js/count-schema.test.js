import assert from 'node:assert/strict';
import { test } from 'node:test';
import { countedOf, countSchema } from '../../web/src/warehouse/count-schema.ts';

const extra = (fields = {}) => ({ product: '', name: '', unit: '', quantity: null, ...fields });

/** Erorile schemei: calea din formular → mesajul. */
function errors(value) {
  const result = countSchema.safeParse(value);
  return result.success ? {} : Object.fromEntries(result.error.issues.map((issue) => [issue.path.join('.'), issue.message]));
}

test('fiecare produs al raftului cere cât s-a găsit (0 dacă nu e), pozitiv, cu cel mult 3 zecimale', () => {
  assert.deepEqual(errors({ found: [4, 0], extras: [] }), {});
  assert.deepEqual(errors({ found: [null, -1, 1.2345], extras: [] }), {
    'found.0': 'Scrie cantitatea ca număr (0 dacă nu e).',
    'found.1': 'Cantitatea e un număr pozitiv, cu cel mult 3 zecimale.',
    'found.2': 'Cantitatea e un număr pozitiv, cu cel mult 3 zecimale.',
  });
});

test('un rând „Alt produs” lăsat gol nu contează; unul început cere codul și cantitatea', () => {
  assert.deepEqual(errors({ found: [], extras: [extra(), extra({ name: 'Șurub' })] }), {});
  assert.deepEqual(errors({ found: [], extras: [extra({ product: ' P1 ' }), extra({ quantity: 2 })] }), {
    'extras.0.quantity': 'Scrie cantitatea ca număr (0 dacă nu e).',
    'extras.1.product': 'Scrie codul produsului găsit.',
  });
});

test('un produs scris de două ori îl refuză serverul', () => {
  assert.deepEqual(errors({ found: [1], extras: [extra({ product: 'P1', quantity: 1 })] }), {});
});

test('se trimit produsele raftului, apoi rândurile completate, cu codul fără spații la capete', () => {
  const values = countSchema.parse({ found: [4, 0], extras: [extra(), extra({ product: ' p9 ', name: ' Șurub ', quantity: 3 })] });
  assert.deepEqual(countedOf(['P1', 'P2'], values), [
    { product: 'P1', quantity: 4, name: null, unit: null },
    { product: 'P2', quantity: 0, name: null, unit: null },
    { product: 'p9', quantity: 3, name: 'Șurub', unit: null },
  ]);
});
