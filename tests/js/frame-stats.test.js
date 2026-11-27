// Contorul de cadre al scenelor 3D (Assets/three/frame-stats.js): ce arată Locații 3D cu ?perf=1.
// Timpii vin în test, nu de la ceas. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { createFrameStats } from "../../src/Logistics.Web/Assets/three/frame-stats.js";

/** Cadre la `step` ms unul de altul, după `from`, fiecare cu `cpu` ms de procesor și desenul dat. */
function frames(stats, { from, step, count, cpu, drawn }) {
  for (let i = 1; i <= count; i++) stats.record(from + i * step, cpu, drawn);
  return from + count * step;
}

test("contorul de cadre: pe câte o secundă, cadrele pe secundă, cât durează unul și cât lucrează procesorul", () => {
  const stats = createFrameStats();
  assert.equal(stats.summary, null, "nimic până nu trece prima secundă");

  stats.record(1_000, 3, { calls: 10, triangles: 100 }); // de aici se măsoară
  let at = frames(stats, { from: 1_000, step: 40, count: 24, cpu: 4, drawn: { calls: 12, triangles: 3_456 } });
  assert.equal(stats.summary, null, "960 ms: încă nu e o secundă");
  at = frames(stats, { from: at, step: 40, count: 1, cpu: 4, drawn: { calls: 12, triangles: 3_456 } });
  assert.deepEqual(stats.summary, { fps: 25, frameMs: 40, cpuMs: 4, calls: 12, triangles: 3_456 });

  // secunda următoare se măsoară separat: 10 cadre de câte 100 ms, procesorul 2 ms
  const first = stats.summary;
  frames(stats, { from: at, step: 100, count: 10, cpu: 2, drawn: { calls: 8, triangles: 900 } });
  assert.notEqual(stats.summary, first);
  assert.deepEqual(stats.summary, { fps: 10, frameMs: 100, cpuMs: 2, calls: 8, triangles: 900 });

  // după o pauză (desenul oprit), cifrele vechi dispar, iar pauza nu intră în socoteală
  stats.reset();
  assert.equal(stats.summary, null);
  stats.record(60_000, 1, { calls: 8, triangles: 900 });
  frames(stats, { from: 60_000, step: 50, count: 20, cpu: 1, drawn: { calls: 8, triangles: 900 } });
  assert.equal(stats.summary.fps, 20);
});
