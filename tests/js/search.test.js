import assert from 'node:assert/strict';
import { test } from 'node:test';
import { z } from '../../web/node_modules/zod/index.js';
import { appPath, day, flag, integer, pageNumber, text } from '../../web/src/ui/search.ts';

test('ce nu e bun în adresă e ca lipsă, nu o eroare', () => {
  assert.equal(text.parse('abc'), 'abc');
  assert.equal(text.parse(''), undefined);
  assert.equal(text.parse(5), undefined);

  assert.equal(day.parse('2026-02-28'), '2026-02-28');
  assert.equal(day.parse('2026-02-30'), undefined); // nu există: azi
  assert.equal(day.parse('28.02.2026'), undefined);

  assert.equal(pageNumber.parse(2), 2);
  assert.equal(pageNumber.parse(1), undefined); // prima pagină e ca lipsă
  assert.equal(pageNumber.parse(2.5), undefined);
  assert.equal(pageNumber.parse('2'), undefined);

  assert.equal(integer.parse(50), 50);
  assert.equal(integer.parse('50'), undefined);
  assert.equal(flag.parse(true), true);
  assert.equal(flag.parse(false), undefined);
});

test('după login se merge doar la o cale din aplicație, nu la altă adresă', () => {
  assert.equal(appPath.parse('/history?date=2026-02-28'), '/history?date=2026-02-28');
  assert.equal(appPath.parse('//alt-site.ro'), undefined);
  assert.equal(appPath.parse('/\\alt-site.ro'), undefined);
  assert.equal(appPath.parse('https://alt-site.ro'), undefined);
});

test('filtrele unei rute: fiecare câmp greșit e ca lipsă, cheile necunoscute se lasă deoparte', () => {
  const search = z.object({ date: day, q: text, page: pageNumber });
  assert.deepEqual(search.parse({ date: '2026-13-01', q: 'ABC', page: 0, other: 1 }), { date: undefined, q: 'ABC', page: undefined });
  assert.deepEqual(search.parse({}), {}); // ce lipsește din adresă lipsește și din filtre
});
