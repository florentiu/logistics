import assert from 'node:assert/strict';
import { test } from 'node:test';
import { addSchema, isContainerCode, sourcesRequestOf, sourcesSchema } from '../../web/src/containers/container-schemas.ts';

/** Erorile unei scheme: calea din formular → mesajul. */
function errors(schema, value) {
  const result = schema.safeParse(value);
  return result.success ? {} : Object.fromEntries(result.error.issues.map((issue) => [issue.path.join('.'), issue.message]));
}

test('codul se scrie cum vrea omul și pleacă fără separatoare, cu litere mari, verificat cu cifra de control', () => {
  assert.deepEqual(addSchema.parse({ number: ' mrsu 685942-7 ' }), { number: 'MRSU6859427' });
  assert.deepEqual(addSchema.parse({ number: 'CSQU3054383' }), { number: 'CSQU3054383' });
  assert.deepEqual(errors(addSchema, { number: 'MRSU6859428' }), { number: 'MRSU6859428: cifra de control nu se potrivește. Verifică codul.' });
  assert.deepEqual(errors(addSchema, { number: ' ABC123 ' }), { number: '„ABC123” nu e un cod de container: 4 litere și 7 cifre, de pildă MSKU1234565.' });
  assert.equal(isContainerCode('MRSU6859427'), true);
  assert.equal(isContainerCode('mrsu6859427'), false); // în adresă, codul e deja scris cum îl ține serverul
});

const row = (fields = {}) => ({ source: 'traqo', used: true, position: 1, monthlyLimit: null, key: '', ...fields });

test('la o sursă folosită se cer locul în ordine și o limită lunară între 1 și 100.000 (sau goală)', () => {
  assert.deepEqual(errors(sourcesSchema, { sources: [row({ position: null, monthlyLimit: 0 })] }), {
    'sources.0.position': 'Scrie locul în ordine: 1, 2 …',
    'sources.0.monthlyLimit': 'Limita lunară e între 1 și 100.000, sau goală (fără limită).',
  });
  assert.deepEqual(errors(sourcesSchema, { sources: [row({ used: false, position: null, monthlyLimit: 0 })] }), {}); // nefolosită: nu contează
});

test('se trimit sursele folosite, în ordinea scrisă, și doar cheile scrise acum', () => {
  const values = sourcesSchema.parse({
    sources: [row({ source: 'traqo', position: 2, monthlyLimit: 4, key: ' cheie ' }), row({ source: 'vizion', position: 1 }), row({ source: 'searates', used: false })],
  });
  assert.deepEqual(sourcesRequestOf(values), {
    sources: [
      { source: 'vizion', monthlyLimit: null },
      { source: 'traqo', monthlyLimit: 4 },
    ],
    keys: { traqo: 'cheie' },
  });
});
