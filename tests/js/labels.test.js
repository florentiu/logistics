import assert from 'node:assert/strict';
import { test } from 'node:test';
import { correctionSchema, requestOf, valuesOf } from '../../web/src/labels/correction-form.ts';
import { codeOf, entryOf, filterGroups, firstParcel, neighbourOf, parcelOf, parcelsIn } from '../../web/src/labels/parcel-list.ts';
import { format, pagesOf } from '../../web/src/labels/sheets.ts';

const parcel = (order, n, fields = {}) => ({ n, code: codeOf({ order, n }), dims: '60×40×40 cm', kg: 12.5, edited: false, ...fields });
const groups = [
  {
    id: 'vehicle:v1',
    method: 'flota',
    title: 'B 01 LOG → Cluj',
    orders: [
      { id: 'CMD-1', client: 'Șantierul Nord', city: 'Turda', county: 'CJ', stop: 1, parcels: [parcel('CMD-1', 1), parcel('CMD-1', 2)] },
      { id: 'CMD-2', client: 'Acme', city: 'Cluj-Napoca', county: 'CJ', stop: 2, parcels: [parcel('CMD-2', 1)] },
    ],
  },
  { id: 'curier', method: 'curier', title: 'Curier', orders: [{ id: 'CMD-30', client: 'Beta', city: 'Brașov', county: 'BV', stop: null, parcels: [parcel('CMD-30', 1)] }] },
];

test('codul unui colet e cel de pe foaie, iar din cod se află comanda și al câtelea colet e', () => {
  assert.equal(codeOf({ order: 'CMD-1', n: 3 }), 'CMD-1-03');
  assert.equal(codeOf({ order: 'CMD-1', n: 12 }), 'CMD-1-12');
  assert.deepEqual(parcelOf('CMD-1-03'), { order: 'CMD-1', n: 3 });
  assert.deepEqual(parcelOf('ORD/7-12'), { order: 'ORD/7', n: 12 });
  assert.equal(parcelOf('CMD-1-00'), null);
  assert.equal(parcelOf('CMD1'), null);
  assert.equal(parcelOf('-01'), null);
});

test('căutarea: o comandă după număr, client sau localitate, cu toate coletele; altfel coletele după cod', () => {
  const found = (query) => filterGroups(groups, query).map((group) => [group.id, group.orders.map((order) => [order.id, order.parcels.map((p) => p.n)])]);
  assert.equal(filterGroups(groups, '  '), groups);
  assert.deepEqual(found('santierul'), [['vehicle:v1', [['CMD-1', [1, 2]]]]]); // fără diacritice
  assert.deepEqual(found('BRAȘOV'), [['curier', [['CMD-30', [1]]]]]);
  assert.deepEqual(found('cmd-1-02'), [['vehicle:v1', [['CMD-1', [2]]]]]);
  assert.deepEqual(found('cmd-3'), [['curier', [['CMD-30', [1]]]]]);
  assert.deepEqual(found('nimic'), []);
});

test('coletele în ordinea listei, vecinii celui ales și locul lui în listă', () => {
  const list = parcelsIn(groups);
  assert.deepEqual(list.map(codeOf), ['CMD-1-01', 'CMD-1-02', 'CMD-2-01', 'CMD-30-01']);
  assert.deepEqual(neighbourOf(list, { order: 'CMD-1', n: 2 }, 1), { order: 'CMD-2', n: 1 });
  assert.deepEqual(neighbourOf(list, { order: 'CMD-1', n: 2 }, -1), { order: 'CMD-1', n: 1 });
  assert.equal(neighbourOf(list, { order: 'CMD-1', n: 1 }, -1), null);
  assert.equal(neighbourOf(list, { order: 'CMD-30', n: 1 }, 1), null);
  assert.equal(neighbourOf(list, { order: 'CMD-99', n: 1 }, 1), null); // nu e în listă (sau căutarea l-a ascuns)

  const entry = entryOf(groups, { order: 'CMD-1', n: 2 });
  assert.deepEqual([entry.group.title, entry.order.client, entry.parcel.code], ['B 01 LOG → Cluj', 'Șantierul Nord', 'CMD-1-02']);
  assert.equal(entryOf(groups, { order: 'CMD-1', n: 3 }), null);
});

test('la deschidere: primul colet al cursei cerute, altfel primul din listă', () => {
  assert.deepEqual(firstParcel(groups), { order: 'CMD-1', n: 1 });
  assert.deepEqual(firstParcel([groups[1], groups[0]], 'v1'), { order: 'CMD-1', n: 1 });
  assert.equal(firstParcel(groups, 'v9'), null); // duba nu are cursă azi: nu se alege altceva în locul ei
  assert.equal(firstParcel([]), null);
});

test('foile pe pagini: A6, câte una; A4, câte patru; formatul din adresă e A4 sau, lipsă, A6', () => {
  const sheets = ['a', 'b', 'c', 'd', 'e'];
  assert.deepEqual(pagesOf(sheets, 'a6'), [['a'], ['b'], ['c'], ['d'], ['e']]);
  assert.deepEqual(pagesOf(sheets, 'a4'), [['a', 'b', 'c', 'd'], ['e']]);
  assert.deepEqual(pagesOf([], 'a4'), []);
  assert.equal(format.parse('a4'), 'a4');
  assert.equal(format.parse('a6'), undefined);
  assert.equal(format.parse('A3'), undefined);
});

const field = (key, value, auto = value) => ({ key, level: key.startsWith('content.') || key === 'notes' ? 'colet' : 'comanda', label: key, value, auto });
const fields = [
  field('recipient.name', 'Acme SRL'),
  field('recipient.street', 'Str. Lungă 1'),
  field('recipient.city', 'Turda'),
  field('recipient.county', 'Cluj'),
  field('recipient.postal', ''),
  field('recipient.cui', ''),
  field('date', '2026-11-19'),
  field('transport.label', 'Mașina proprie'),
  field('transport.plate', 'B 01 LOG'),
  field('transport.destination', 'Cluj'),
  field('transport.stop', '1'),
  field('transport.uit', ''),
  field('transport.awb', ''),
  field('content.name', ''),
  field('content.qty', ''),
  field('content.unit', 'buc'),
  field('content.dims', '60×40×40 cm'),
  field('content.kg', '12,5'),
  field('notes', 'Fragil', ''),
];

/** Erorile schemei: cheia câmpului → mesajul. */
function errors(values) {
  const result = correctionSchema.safeParse(values);
  return result.success ? {} : Object.fromEntries(result.error.issues.map((issue) => [issue.path.join('.'), issue.message]));
}

test('formularul are câmpurile foii pe căi („recipient.name”) și trimite înapoi aceleași chei', () => {
  const values = valuesOf(fields);
  assert.equal(values.recipient.name, 'Acme SRL');
  assert.equal(values.date, '2026-11-19');
  assert.equal(values.notes, 'Fragil');
  assert.deepEqual(requestOf(correctionSchema.parse(values)), Object.fromEntries(fields.map((f) => [f.key, f.value])));
});

test('câmpurile se verifică pe loc, cu mesajele serverului (LabelField.Error); gol e voie, în afară de dată', () => {
  const values = valuesOf(fields);
  assert.deepEqual(errors(values), {});
  assert.deepEqual(
    errors({
      ...values,
      date: '',
      transport: { ...values.transport, stop: '2a' },
      content: { ...values.content, qty: '1.000,5', kg: 'doi' },
      notes: 'x'.repeat(151),
    }),
    {
      date: 'Alege o dată.',
      'transport.stop': 'Trebuie să fie un număr întreg.',
      'content.qty': 'Trebuie să fie un număr.',
      'content.kg': 'Trebuie să fie un număr.',
      notes: 'Cel mult 150 de caractere.',
    },
  );
  assert.deepEqual(errors({ ...values, date: '2026-02-30' }), { date: 'Alege o dată.' });
  assert.deepEqual(errors({ ...values, transport: { ...values.transport, stop: ' 03 ' }, content: { ...values.content, qty: '9.5', kg: ',5' } }), {});
});

test('se trimite textul fără spații la capete, cum îl păstrează serverul', () => {
  const values = valuesOf(fields);
  const sent = requestOf(correctionSchema.parse({ ...values, recipient: { ...values.recipient, name: '  Acme  ' } }));
  assert.equal(sent['recipient.name'], 'Acme');
});
