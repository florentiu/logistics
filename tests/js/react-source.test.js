import { deepEqual } from 'node:assert/strict';
import { readdirSync } from 'node:fs';
import { test } from 'node:test';

test('sursele aplicației React nu conțin fișiere JavaScript', () => {
  const sources = readdirSync(new URL('../../web/src/', import.meta.url), { recursive: true });
  deepEqual(sources.filter((path) => /\.(js|jsx|cjs|mjs)$/.test(path)).sort(), []);
});
