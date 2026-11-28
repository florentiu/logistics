import assert from 'node:assert/strict';
import { test } from 'node:test';
import { batchesOf, receiveSchema } from '../../web/src/inbound/receive-schema.ts';

const lot = (fields = {}) => ({ batch: '', expires: '', quantity: null, ...fields });
const line = (fields = {}) => ({ received: 10, damaged: 0, lots: [lot()], ...fields });

/** Erorile schemei: calea din formular → mesajul. */
function errors(...lines) {
  const result = receiveSchema.safeParse({ lines });
  return result.success ? {} : Object.fromEntries(result.error.issues.map((issue) => [issue.path.join('.'), issue.message]));
}

test('ce s-a anunțat, fără loturi, trece', () => {
  assert.deepEqual(errors(line(), line({ damaged: null })), {});
});

test('„Primit” golit nu e 0: se cere scris; cantitățile sunt pozitive, cu cel mult 3 zecimale', () => {
  assert.deepEqual(errors(line({ received: null }), line({ received: -1, damaged: 1.2345 })), {
    'lines.0.received': 'Scrie cantitățile ca numere.',
    'lines.1.received': 'Cantitățile nu pot fi negative.',
    'lines.1.damaged': 'Cantitățile au cel mult 3 zecimale.',
  });
  assert.deepEqual(errors(line({ received: 2.125 })), {});
});

test('lotul: numărul scurt, data între 2000 și 2100; cantitatea contează doar la mai multe loturi', () => {
  assert.deepEqual(errors(line({ lots: [lot({ batch: 'L'.repeat(41), expires: '1999-12-31' })] })), {
    'lines.0.lots.0.batch': 'Numărul lotului are cel mult 40 de caractere.',
    'lines.0.lots.0.expires': 'Data expirării nu e bună.',
  });
  assert.deepEqual(errors(line({ lots: [lot({ batch: 'A1' })] })), {}); // un singur lot: toată marfa bună
  assert.deepEqual(errors(line({ lots: [lot({ batch: 'A1', quantity: 4 }), lot({ batch: 'A2', quantity: 0 }), lot({ batch: 'A3' })] })), {
    'lines.0.lots.1.quantity': 'Cantitatea unui lot e un număr pozitiv, cu cel mult 3 zecimale.',
    'lines.0.lots.2.quantity': 'Cantitatea unui lot e un număr pozitiv, cu cel mult 3 zecimale.',
  });
});

test('ce leagă câmpurile rămâne la server: deteriorate peste primite, loturi care nu adună marfa bună', () => {
  assert.deepEqual(errors(line({ received: 1, damaged: 5, lots: [lot({ batch: 'A1', quantity: 1 }), lot({ batch: 'A2', quantity: 1 })] })), {});
});

test('se trimit loturile cu număr sau dată, cu numărul cu majuscule; unul singur, fără cantitate', () => {
  assert.deepEqual(batchesOf([lot({ batch: 'a1', quantity: 3 }), lot()]), [{ number: 'A1', expires: null, quantity: null }]);
  assert.deepEqual(batchesOf([lot({ batch: 'a1', quantity: 3 }), lot({ expires: '2027-01-31', quantity: 2 })]), [
    { number: 'A1', expires: null, quantity: 3 },
    { number: '', expires: '2027-01-31', quantity: 2 },
  ]);
  assert.deepEqual(batchesOf([lot()]), []);
});
