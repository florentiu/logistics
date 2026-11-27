// Desenarea la cerere a scenelor 3D: un cadru se desenează doar când s-a mișcat camera
// (Assets/three/camera-watch.js) sau când ceva din scenă s-a schimbat și și-a anunțat scena
// (Assets/three/redraw.js): literele gata, animațiile, simularea, echipamentele. Săgețile căutării și
// pulsul locației alese se mișcă puțin când apar, apoi rămân pe loc. node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import * as THREE from "three";
import { createCameraWatch } from "../../src/Logistics.Web/Assets/three/camera-watch.js";
import { REDRAW, redraw } from "../../src/Logistics.Web/Assets/three/redraw.js";
import { createPointers } from "../../src/Logistics.Web/Assets/three/warehouse/stock/pointers.js";
import { createGoodsHighlight } from "../../src/Logistics.Web/Assets/three/warehouse/stock/highlight.js";
import { sceneText } from "../../src/Logistics.Web/Assets/three/warehouse/core/text.js";
import { createKit } from "../../src/Logistics.Web/Assets/three/warehouse/core/kit.js";
import { createTruck } from "../../src/Logistics.Web/Assets/three/warehouse/equipment/truck.js";
import { equipmentFactory } from "../../src/Logistics.Web/Assets/three/warehouse/equipment/registry.js";
import { layoutSlots, normalizeLayout } from "../../src/Logistics.Web/Assets/warehouse/layout.js";

/** O scenă care numără de câte ori i s-a cerut un cadru nou. */
function watchedScene() {
  const scene = new THREE.Scene();
  const asked = { count: 0 };
  scene.addEventListener(REDRAW, () => asked.count++);
  return { scene, asked };
}

/** Cadre de câte `dt` s (1/8: se adună exact), cât ține `seconds`: câte au cerut desen. */
function framesAsking(update, asked, seconds, dt = 1 / 8) {
  const before = asked.count;
  for (let t = 0; t < seconds - 1e-9; t += dt) update(dt);
  return asked.count - before;
}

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

test("o piesă care se schimbă singură își anunță scena: literele gata, camionul, banda, stivuitorul", () => {
  const { scene, asked } = watchedScene();
  const deep = new THREE.Group();
  scene.add(new THREE.Group().add(deep));
  redraw(deep);
  assert.equal(asked.count, 1, "de oricât de adânc din scenă");
  redraw(new THREE.Group()); // în afara scenei: nimeni de anunțat, fără eroare
  assert.equal(asked.count, 1);

  const label = sceneText("A", { size: 0.2 });
  scene.add(label);
  label.dispatchEvent({ type: "synccomplete" }); // literele pregătite, după primul desen
  assert.equal(asked.count, 2);

  const kit = createKit();
  try {
    const truck = createTruck(kit, { gantry: true });
    // banda din demo: cu senzori, scanner RFID și pod telescopic
    const conveyor = equipmentFactory("conveyor")(kit, { id: "c-1", kind: "conveyor", x: 0, z: 0, sensors: [1_400, 10_800], rfid: { at: 5_850, name: "RFID-01" }, bridge: true });
    const agv = equipmentFactory("agv")(kit, { id: "agv-1", kind: "agv", x: 0, z: 0 });
    const charger = equipmentFactory("charger")(kit, { id: "ch-1", kind: "charger", x: 0, z: 0 });
    scene.add(truck.group, conveyor.group, agv.group, charger.group);
    const changes = [
      () => truck.setDoors(0.5), () => truck.setCutaway(false), () => truck.setGantry({ x: 0.5, z: 0, extend: 0 }), () => truck.roll(0.2),
      () => conveyor.advance(0.3), () => conveyor.setSensor(0, false), () => conveyor.setScanning(true), () => conveyor.setBridge(0.5),
      () => agv.setFork(0.4), () => agv.setBattery(50), () => agv.setBeacon(0xff0000), () => charger.setCharging(true),
    ];
    for (const change of changes) {
      const before = asked.count;
      change();
      assert.equal(asked.count, before + 1, change.toString());
    }
  } finally {
    kit.dispose();
  }
});

test("săgețile căutării urcă și coboară o dată când apar, apoi stau; pulsul locației alese, de două ori", () => {
  const { scene, asked } = watchedScene();
  const camera = new THREE.PerspectiveCamera();
  const pointers = createPointers();
  scene.add(pointers.mesh);
  const update = (dt) => pointers.update(dt, camera);
  assert.equal(framesAsking(update, asked, 1), 0, "fără săgeți: nimic");
  pointers.set([{ x: 1, y: 4, z: 2, room: 2 }]);
  assert.equal(framesAsking(update, asked, 2.6), 21, "o urcare și o coborâre (2,6 s): fiecare cadru, ultimul doar până la capăt");
  assert.equal(framesAsking(update, asked, 5), 0, "apoi stau pe loc");
  pointers.set([{ x: 3, y: 4, z: 2, room: 2 }]); // altă căutare
  assert.ok(framesAsking(update, asked, 1) > 0, "o iau de la capăt");
  pointers.set([]);
  assert.equal(framesAsking(update, asked, 1), 0);
  pointers.dispose();

  const slot = layoutSlots(normalizeLayout({
    version: 1, building: { length: 30_000, width: 20_000, height: 8_000 }, zones: [], docks: [], equipment: [], storageClasses: [],
    racks: [{ id: "rack-A", row: "A", type: "pallet", x: 3_000, z: 4_000, rotation: 0, depth: 1_000, height: 3_500, numbering: "forward", bays: [{ width: 1_800 }], levels: [{ elevation: 150 }], storageClass: null, skip: [] }],
  })).slots[0];
  const glow = createGoodsHighlight({ color: 0x0284c7, opacity: 0.26, pulse: 0.3, edges: false });
  scene.add(glow.group);
  const pulse = (dt) => glow.update(dt);
  glow.show(slot, null);
  const start = glow.group.children[0].material.opacity;
  assert.equal(framesAsking(pulse, asked, 3.2), 26, "două pulsuri (3,2 s)");
  assert.equal(framesAsking(pulse, asked, 5), 0, "apoi stă");
  assert.ok(Math.abs(glow.group.children[0].material.opacity - start) < 1e-9, "cum a început");
  glow.show(slot, null); // aceeași locație, din nou (stocul s-a schimbat): nu mai pulsează
  assert.equal(framesAsking(pulse, asked, 1), 0);
  glow.hide();
  glow.show(slot, null); // aleasă din nou
  assert.ok(framesAsking(pulse, asked, 1) > 0);
  glow.dispose();
});
