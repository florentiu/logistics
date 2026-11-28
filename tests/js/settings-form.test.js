import assert from 'node:assert/strict';
import { test } from 'node:test';
import { errorPaths, formPath, settingsSchema } from '../../web/src/settings/settings-form.ts';

const carrier = (fields = {}) => ({
  id: 'curier',
  name: 'Curier',
  perParcel: 16,
  integration: 'manual',
  color: 2,
  options: { location: '', courierId: null, serviceId: 1 },
  apiKey: '',
  ...fields,
});

const settings = (fields = {}) => ({
  cutoff: '16:00',
  planningEnd: '19:00',
  depot: 'București',
  rotation: 'fefo',
  bigParcels: 8,
  bigM3: 0.6,
  maxRouteKm: 800,
  maxDetourKm: 15,
  maxDetourBigKm: 60,
  costPerKm: 2.5,
  carriers: [carrier()],
  company: { name: 'Firma SRL', cui: '', street: '', number: '', postalCode: '' },
  smallByZone: { banat: 'curier' },
  ...fields,
});

/** Erorile schemei: calea din formular → mesajul. */
function errors(value) {
  const result = settingsSchema.safeParse(value);
  return result.success ? {} : Object.fromEntries(result.error.issues.map((issue) => [issue.path.join('.'), issue.message]));
}

test('setările primite de la server trec', () => {
  assert.deepEqual(errors(settings()), {});
});

test('un prag golit (null) sau negativ e refuzat cu mesajul serverului, nu luat drept 0', () => {
  assert.deepEqual(errors(settings({ bigParcels: null, costPerKm: -1 })), {
    bigParcels: 'Trebuie să fie un număr pozitiv.',
    costPerKm: 'Trebuie să fie un număr pozitiv.',
  });
});

test('orele, firma și CUI-ul au regulile de câmp ale serverului', () => {
  assert.deepEqual(errors(settings({ cutoff: '25:00', company: { name: '  ', cui: '12a', street: 'x'.repeat(101), number: '', postalCode: '' } })), {
    cutoff: 'Ora nu e validă.',
    'company.name': 'Completează denumirea firmei.',
    'company.cui': 'CUI-ul are doar cifre (fără RO).',
    'company.street': 'Cel mult 100 de caractere.',
  });
  assert.deepEqual(errors(settings({ company: { name: 'Firma', cui: 'RO 1234567', street: '', number: '', postalCode: '' } })), {}); // serverul scoate „RO”
});

test('opțiunile Innoship se cer doar la Innoship, și odată cu celelalte erori ale transportatorului', () => {
  assert.deepEqual(errors(settings({ carriers: [carrier({ name: '' })] })), { 'carriers.0.name': 'Completează numele transportatorului.' });
  assert.deepEqual(errors(settings({ carriers: [carrier({ name: '', integration: 'innoship', options: { location: ' ', courierId: 0, serviceId: 1.5 } })] })), {
    'carriers.0.name': 'Completează numele transportatorului.',
    'carriers.0.options.location': 'Completează locația din contul Innoship.',
    'carriers.0.options.courierId': 'Trebuie să fie un număr întreg pozitiv.',
    'carriers.0.options.serviceId': 'Trebuie să fie un număr întreg pozitiv.',
  });
});

test('ce leagă câmpuri între ele rămâne la server: ora de confirmare înaintea orei limită trece', () => {
  assert.deepEqual(errors(settings({ cutoff: '18:00', planningEnd: '17:00' })), {});
});

test('cheile de eroare ale API-ului devin căi din formular, iar erorile formularului se citesc în ordine', () => {
  assert.equal(formPath('carriers[1].options.location'), 'carriers.1.options.location');
  assert.equal(formPath('smallByZone[crisana-maramures]'), 'smallByZone.crisana-maramures');
  assert.equal(formPath('company.name'), 'company.name');

  const field = (message) => ({ type: 'server', message });
  const carriers = [undefined, { name: field('x'), options: { location: field('y') } }];
  carriers.root = field('z');
  assert.deepEqual(errorPaths({ root: { server: field('Verifică valorile marcate.') }, cutoff: field('a'), carriers, smallByZone: { banat: field('b') } }), [
    'cutoff',
    'carriers.1.name',
    'carriers.1.options.location',
    'carriers.root',
    'smallByZone.banat',
  ]);
});
