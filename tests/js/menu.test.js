import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { allPages, home, pageAt, sections, shortcutOf } from '../../web/src/shell/menu.ts';

test('meniul păstrează secțiunile, ordinea, adresele, iconițele și scurtăturile din main', () => {
  const entries = (pages) => pages.map(({ href, label, icon, key }) => [href, label, icon, key]);
  assert.deepEqual(entries([home]), [['/', 'Panou principal', 'layout-dashboard', 'a']]);
  assert.deepEqual(sections.map(({ title, description, inShellBar }) => [title, description, inShellBar]), [
    ['Sosiri', 'Avize, poartă, rampe, recepție, containere, simulări de încărcare', true],
    ['Depozit', 'Stoc, depozitare, locații', true],
    ['Transport', 'Comenzi, plan, curse, expedieri', true],
    ['Administrare', 'Firma și regulile', false],
  ]);
  assert.deepEqual(sections.map(({ pages }) => entries(pages)), [
    [
      ['/inbound', 'Sosiri', 'truck-delivery', 'o'],
      ['/inbound/docks', 'Rampe', 'door', 'm'],
      ['/inbound/issues', 'Neconformități', 'file-alert', 'n'],
      ['/containers', 'Containere', 'ship', 't'],
      ['/load-plans', 'Simulări încărcare', 'packages', 'j'],
    ],
    [
      ['/warehouse', 'Stoc', 'building-warehouse', 'k'],
      ['/warehouse/putaway', 'Depozitare', 'package-import', 'd'],
      ['/warehouse/picking', 'Culegere', 'list-check', 'g'],
      ['/warehouse/loading', 'Încărcare', 'truck-loading', 'b'],
      ['/warehouse/locations', 'Locații', 'grid-dots', 'l'],
      ['/warehouse/layout', 'Configurație', 'layout-grid', 'h'],
      ['/warehouse/moves', 'Mișcări', 'arrows-exchange', 'u'],
    ],
    [
      ['/orders', 'Comenzi', 'clipboard-list', 'c'],
      ['/planning', 'Planificare', 'calendar-event', 'p'],
      ['/trips', 'Curse', 'route', 'r'],
      ['/shipments', 'Expedieri', 'package', 'e'],
      ['/labels', 'Foi colete', 'tag', 'f'],
      ['/history', 'Istoric', 'history', 'i'],
    ],
    [['/settings', 'Setări', 'settings', 's']],
  ]);
  assert.deepEqual(allPages, [home, ...sections.flatMap(({ pages }) => pages)]);
  assert.equal(new Set(allPages.map(shortcutOf)).size, allPages.length);
  const sprite = readFileSync(new URL('../../web/public/icons/tabler.svg', import.meta.url), 'utf8');
  for (const { icon } of allPages) assert.ok(sprite.includes(`id="${icon}"`), icon);
});

test('subpaginile activează cel mai apropiat tab al secțiunii din main', () => {
  const active = (path) => [pageAt(path)?.section.title, pageAt(path)?.page.href];
  assert.deepEqual(active('/warehouse/locations/counts/3'), ['Depozit', '/warehouse/locations']);
  assert.deepEqual(active('/containers/MRSU6859427'), ['Sosiri', '/containers']);
  assert.deepEqual(active('/inbound/docks/'), ['Sosiri', '/inbound/docks']);
  assert.deepEqual(active('/inbound/receive/7'), ['Sosiri', '/inbound']);
  assert.deepEqual(active('/labels/order/CMD-1'), ['Transport', '/labels']);
  assert.deepEqual(active('/settings'), ['Administrare', '/settings']);
  assert.equal(pageAt('/orders-old'), undefined);
  assert.equal(pageAt('/'), undefined);
});
