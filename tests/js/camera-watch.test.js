// Desenarea la cerere a scenelor 3D (web/src/three/viewport.ts, cu onDemand): un cadru se desenează doar când s-a
// mișcat camera (camera-watch.ts) sau s-a schimbat desenul. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import * as THREE from "../../web/node_modules/three/build/three.module.js"; // același three.js ca modulele din web/
import { createCameraWatch } from "../../web/src/three/camera-watch.ts";

test("camera: un cadru nou doar dacă s-a mișcat de la ultimul desen (oricât de puțin, dar să se vadă) sau s-a schimbat desenul", () => {
  const camera = new THREE.PerspectiveCamera(36, 1.6, 0.1, 500);
  const canvas = { width: 1280, height: 800 };
  const watch = createCameraWatch(camera, canvas);
  assert.equal(watch.changed(), true, "primul cadru se desenează");
  watch.drawn();
  assert.equal(watch.changed(), false, "pe loc: nimic");

  camera.position.x += 1e-9; // inerția mouse-ului, la capăt: mult sub un pixel
  assert.equal(watch.changed(), false);
  camera.position.x += 0.01;
  assert.equal(watch.changed(), true, "1 cm: se vede");
  watch.drawn();
  camera.rotation.y += 0.001;
  assert.equal(watch.changed(), true, "întoarsă puțin");
  watch.drawn();

  camera.fov = 30; // mărită în plimbare
  camera.updateProjectionMatrix();
  assert.equal(watch.changed(), true);
  watch.drawn();
  canvas.width = 1000; // fereastra redimensionată: desenul e gol, se desenează din nou
  assert.equal(watch.changed(), true);
  watch.drawn();
  assert.equal(watch.changed(), false);
});
