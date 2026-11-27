// Suprafețele realiste ale scenei 3D (stratul „Texturi”): din ce e făcută fiecare piesă, hărțile ei
// (fișiere din repo, CC0), cum se așază în metri pe piese și cine le încarcă și le eliberează.
// node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync, readdirSync } from "node:fs";
import * as THREE from "three";
import { SurfaceMaterial, projectedUv } from "../../src/Logistics.Web/Assets/three/warehouse/core/surface-material.js";
import { SURFACES, createSurfaces } from "../../src/Logistics.Web/Assets/three/warehouse/core/surfaces.js";
import { diffuserTexture, shippingLabelTexture, tireMarksTexture } from "../../src/Logistics.Web/Assets/three/warehouse/core/drawn-textures.js";
import { createKit, release } from "../../src/Logistics.Web/Assets/three/warehouse/core/kit.js";
import { GLOW_WHITE } from "../../src/Logistics.Web/Assets/three/warehouse/core/palette.js";
import { createStockLayer } from "../../src/Logistics.Web/Assets/three/warehouse/stock/stock.js";
import { createGhosts } from "../../src/Logistics.Web/Assets/three/warehouse/stock/ghosts.js";
import { createHallShell } from "../../src/Logistics.Web/Assets/three/warehouse/hall/shell.js";
import { createHallFloor, createHallStructure } from "../../src/Logistics.Web/Assets/three/warehouse/hall/hall.js";
import { createGround } from "../../src/Logistics.Web/Assets/three/warehouse/hall/floor.js";
import { createDock } from "../../src/Logistics.Web/Assets/three/warehouse/hall/dock.js";
import { createRack } from "../../src/Logistics.Web/Assets/three/warehouse/racks/rack.js";
import { createTruck } from "../../src/Logistics.Web/Assets/three/warehouse/equipment/truck.js";
import { equipmentFactory } from "../../src/Logistics.Web/Assets/three/warehouse/equipment/registry.js";
import { layoutSlots, normalizeLayout } from "../../src/Logistics.Web/Assets/warehouse/layout.js";

const TEXTURES = new URL("../../src/Logistics.Web/Assets/three/warehouse/textures/", import.meta.url);
const fileOf = (url) => url.split("/").at(-1);

/** TextureLoader fără rețea: fiecare încărcare se termină când o cere testul (onLoad). */
function mockLoads(t) {
  const loads = [];
  t.mock.method(THREE.TextureLoader.prototype, "load", (url, onLoad) => {
    const texture = new THREE.Texture();
    loads.push({ url, file: fileOf(url), texture, done: () => onLoad(texture) });
    return texture;
  });
  return loads;
}

const hall = (extra = {}) => normalizeLayout({
  version: 1, building: { length: 30_000, width: 20_000, height: 8_000 }, racks: [], zones: [], docks: [], equipment: [], storageClasses: [], ...extra,
});

/** Un raft de felul dat, cu toate câmpurile documentului. */
const rack = (row, type, extra = {}) => ({
  id: `rack-${row}`, row, type, x: 2_000, z: 3_000, rotation: 0, depth: 1_100, height: 6_000, numbering: "forward",
  bays: [{ width: 2_700 }], levels: [{ elevation: 0 }, { elevation: 1_800 }], storageClass: null, skip: [], ...extra,
});

/** Materialele pieselor unui grup, fără dubluri. */
function materialsOf(group) {
  const found = new Set();
  group.traverse((object) => {
    for (const material of [object.material ?? []].flat()) found.add(material);
  });
  return [...found];
}

test("materialul suprafeței așază textura în metri, pe fețele piesei, și rămâne la fel după clonare", () => {
  const standard = THREE.ShaderLib.standard.vertexShader;
  const planar = projectedUv(standard, "planar");
  // coordonatele calculate întâi, apoi toate hărțile din ele (MAP_UV, NORMALMAP_UV… sunt „uv”)
  assert.match(planar, /vec2 surfaceUv[\s\S]*#define uv surfaceUv\s*#include <uv_vertex>\s*#undef uv/);
  assert.doesNotMatch(planar, /SURFACE_GRAIN 1/);
  assert.match(projectedUv(standard, "grain"), /#define SURFACE_GRAIN 1/);
  assert.throws(() => projectedUv("void main() {}", "planar"), /uv_vertex/, "three.js fără bucata uv_vertex: se vede la teste, nu pe ecran");
  assert.throws(() => projectedUv(standard, "spherical"));

  const wood = new SurfaceMaterial({ color: 0xc8aa78 }, { projection: "grain" });
  const shader = { vertexShader: standard, fragmentShader: THREE.ShaderLib.standard.fragmentShader };
  wood.onBeforeCompile(shader);
  assert.match(shader.vertexShader, /SURFACE_GRAIN/);
  // fantomele (ghosts.js) clonează materialele: clona își păstrează așezarea
  const clone = wood.clone();
  assert.ok(clone instanceof SurfaceMaterial);
  assert.equal(clone.projection, "grain");
  assert.equal(clone.color.getHex(), 0xc8aa78);
  // alt program pe placa video decât un material obișnuit și decât cealaltă așezare
  const plain = new THREE.MeshStandardMaterial();
  const flat = new SurfaceMaterial();
  assert.equal(flat.projection, "planar");
  assert.equal(flat.type, plain.type, "e tot un MeshStandardMaterial pentru three.js");
  assert.notEqual(flat.customProgramCacheKey(), plain.customProgramCacheKey());
  assert.notEqual(flat.customProgramCacheKey(), wood.customProgramCacheKey());
});

test("fiecare suprafață are hărțile în repo (WEBP), sursa CC0 și scara în metri; niciun fișier nefolosit", () => {
  const used = new Set();
  for (const [name, surface] of Object.entries(SURFACES)) {
    const files = Object.values(surface.maps ?? {}).filter((source) => typeof source === "string");
    for (const file of files) {
      used.add(`${file}.webp`);
      const bytes = readFileSync(new URL(`${file}.webp`, TEXTURES));
      assert.equal(bytes.toString("ascii", 0, 4), "RIFF", `${name}: ${file}`);
      assert.equal(bytes.toString("ascii", 8, 12), "WEBP", `${name}: ${file}`);
    }
    if (files.length > 0) {
      assert.ok(surface.tile > 0, `${name}: câți metri acoperă textura`);
      assert.equal(surface.license, "CC0", name);
      assert.match(surface.source, /^https:\/\/(ambientcg\.com|polyhaven\.com)\//, name);
    }
    assert.ok(["planar", "grain", "face"].includes(surface.projection), `${name}: ${surface.projection}`);
  }
  assert.deepEqual(readdirSync(TEXTURES).filter((file) => file.endsWith(".webp")).sort(), [...used].sort());
});

test("texturile se încarcă la cerere, o dată pe fișier, și stau pe materiale doar cât e pornit stratul", (t) => {
  const loads = mockLoads(t);
  const changes = [];
  const surfaces = createSurfaces({ anisotropy: 8, onChange: () => changes.push(surfaces.textured) });
  const floor = new SurfaceMaterial({ color: 0xedf2f7, roughness: 0.95, metalness: 0 });
  const rack = new SurfaceMaterial({ color: 0x1d4ed8, roughness: 0.78, metalness: 0.12 });
  surfaces.attach(floor, "concrete");
  surfaces.attach(rack, "paint");
  assert.equal(surfaces.surfaceOf(floor), "concrete");

  try {
    assert.equal(loads.length, 0, "desenul CAD nu descarcă nimic");
    surfaces.setTextured(true);
    // același fișier (orm: ocluzia, rugozitatea, metalul) în mai multe sloturi: o singură încărcare
    assert.deepEqual(loads.map((load) => load.file).sort(), [
      "concrete-color.webp", "concrete-normal.webp", "concrete-orm.webp", "paint-color.webp", "paint-orm.webp",
    ]);
    for (const { texture, file } of loads) {
      assert.equal(texture.wrapS, THREE.RepeatWrapping);
      assert.equal(texture.wrapT, THREE.RepeatWrapping);
      assert.equal(texture.anisotropy, 8);
      assert.equal(texture.colorSpace, file.endsWith("-color.webp") ? THREE.SRGBColorSpace : THREE.NoColorSpace, file);
    }

    // până se încarcă toate hărțile suprafeței, piesa rămâne cum era: fără jumătăți de material
    const byFile = (file) => loads.find((load) => load.file === file);
    byFile("concrete-color.webp").done();
    byFile("concrete-normal.webp").done();
    assert.equal(floor.map, null);
    byFile("concrete-orm.webp").done();
    assert.equal(floor.map, byFile("concrete-color.webp").texture);
    assert.equal(floor.normalMap, byFile("concrete-normal.webp").texture);
    assert.equal(floor.roughnessMap, byFile("concrete-orm.webp").texture);
    assert.equal(floor.aoMap, floor.roughnessMap);
    assert.equal(floor.map.repeat.x, 1 / SURFACES.concrete.tile, "textura acoperă tile metri");
    assert.equal(floor.color.getHex(), 0xffffff, "culoarea betonului e a texturii");
    assert.equal(floor.roughness, SURFACES.concrete.look.roughness);
    assert.equal(rack.map, null);

    byFile("paint-color.webp").done();
    byFile("paint-orm.webp").done();
    assert.equal(rack.color.getHex(), 0x1d4ed8, "vopseaua își păstrează culoarea raftului");
    assert.equal(rack.metalness, 0, "vopseaua nu e metal");
    assert.equal(rack.roughnessMap, byFile("paint-orm.webp").texture);
    assert.equal(rack.metalnessMap, null);
    assert.ok(changes.length >= 2, "scena află când s-au schimbat materialele (fantomele)");

    surfaces.setTextured(false);
    assert.equal(floor.map, null);
    assert.equal(floor.normalMap, null);
    assert.equal(floor.aoMap, null);
    assert.equal(floor.color.getHex(), 0xedf2f7);
    assert.equal(floor.roughness, 0.95);
    assert.equal(rack.roughnessMap, null);
    assert.equal(rack.metalness, 0.12);

    surfaces.setTextured(true);
    assert.equal(loads.length, 5, "texturile rămân încărcate");
    assert.equal(floor.map, byFile("concrete-color.webp").texture);
  } finally {
    let disposed = 0;
    for (const { texture } of loads) texture.addEventListener("dispose", () => disposed++);
    surfaces.dispose();
    assert.equal(disposed, loads.length, "suprafețele își eliberează texturile");
  }
});

test("o textură sosită după oprirea stratului nu se mai pune; un material scos nu mai e atins", (t) => {
  const loads = mockLoads(t);
  const surfaces = createSurfaces();
  const wall = new SurfaceMaterial({ color: 0xe9edf2 });
  const gone = new SurfaceMaterial({ color: 0xe9edf2 });
  surfaces.attach(wall, "wallPanel");
  surfaces.attach(gone, "wallPanel");
  surfaces.detach(gone);

  try {
    surfaces.setTextured(true);
    surfaces.setTextured(false);
    for (const load of loads) load.done();
    assert.equal(wall.normalMap, null);
    surfaces.setTextured(true);
    assert.ok(wall.normalMap);
    assert.equal(gone.normalMap, null);
    assert.equal(surfaces.surfaceOf(gone), null);
  } finally {
    surfaces.dispose();
  }
});

test("texturile desenate în cod: dispersorul lămpii și eticheta de expediere, la fel de fiecare dată", (t) => {
  const loads = mockLoads(t);
  const diffuser = diffuserTexture();
  assert.ok(diffuser.isDataTexture && diffuser.generateMipmaps);
  assert.notEqual(diffuser.image.data[0], diffuser.image.data[4 * 4], "striații de-a lungul lămpii");

  const label = shippingLabelTexture();
  const again = shippingLabelTexture();
  assert.ok(label.isDataTexture && label.generateMipmaps);
  assert.equal(label.colorSpace, THREE.SRGBColorSpace);
  assert.deepEqual(label.image.data, again.image.data, "fără întâmplare: aceeași etichetă");
  const shades = new Set();
  for (let i = 0; i < label.image.data.length; i += 4) shades.add(label.image.data[i] < 80 ? "ink" : label.image.data[i] > 230 ? "paper" : "grey");
  assert.deepEqual([...shades].sort(), ["grey", "ink", "paper"], "hârtie, cod de bare și rânduri de text");

  const tracks = tireMarksTexture();
  const { data, width, height } = tracks.image;
  assert.deepEqual(data, tireMarksTexture().image.data);
  const alpha = (x, y) => data[(y * width + x) * 4 + 3];
  const alphas = Array.from({ length: width * height }, (_, i) => data[i * 4 + 3]);
  assert.ok(Math.max(...alphas) > 60 && Math.max(...alphas) <= 128, "urme discrete: cel mult pe jumătate acoperitoare");
  assert.ok(alphas.filter((a) => a === 0).length > alphas.length / 3, "betonul se vede printre ele");
  // se repetă fără margini: prima și ultima coloană sunt vecine
  let seam = 0;
  for (let y = 0; y < height; y++) seam = Math.max(seam, Math.abs(alpha(0, y) - alpha(width - 1, y)));
  assert.ok(seam < 12, `marginea texturii se vede (${seam})`);

  // desenate, nu descărcate: suprafețele le fac la cerere și le eliberează
  const surfaces = createSurfaces();
  const lens = new THREE.MeshBasicMaterial();
  const sticker = new THREE.MeshStandardMaterial();
  surfaces.attach(lens, "diffuser");
  surfaces.attach(sticker, "label");
  surfaces.setTextured(true);
  assert.equal(loads.length, 0);
  assert.ok(lens.map?.isDataTexture);
  assert.ok(sticker.map?.isDataTexture);
  const drawn = [lens.map, sticker.map];
  let disposed = 0;
  for (const texture of drawn) texture.addEventListener("dispose", () => disposed++);
  surfaces.dispose();
  assert.equal(disposed, 2);
  for (const texture of [diffuser, label, again, tracks]) texture.dispose();
});

test("trusa face materialele suprafețelor, le refolosește și le scoate din evidență la eliberare", (t) => {
  const loads = mockLoads(t);
  const surfaces = createSurfaces();
  const kit = createKit(surfaces);

  try {
    const paint = kit.material(0x1d4ed8, { surface: "paint", roughness: 0.78 });
    assert.ok(paint instanceof SurfaceMaterial);
    assert.equal(paint.projection, "planar");
    assert.equal(kit.material(0x1d4ed8, { surface: "paint", roughness: 0.78 }), paint);
    assert.notEqual(kit.material(0x1d4ed8, { roughness: 0.78 }), paint, "fără suprafață: desen CAD");
    assert.equal(surfaces.surfaceOf(paint), "paint");
    assert.equal(surfaces.surfaceOf(kit.material(0x1d4ed8, { roughness: 0.78 })), null);
    // eticheta are textura pe toată fața ei, nu în metri
    const sticker = kit.material(0xffffff, { surface: "label" });
    assert.ok(sticker.isMeshStandardMaterial && !(sticker instanceof SurfaceMaterial));
    // ce luminează (dispersorul): alb plin, peste ce strânge tone mapping-ul
    const glow = kit.glow(GLOW_WHITE, "diffuser");
    assert.ok(glow.isMeshBasicMaterial);
    assert.equal(glow.color.r, GLOW_WHITE);
    assert.equal(kit.glow(GLOW_WHITE, "diffuser"), glow);
    assert.equal(surfaces.surfaceOf(glow), "diffuser");
  } finally {
    kit.dispose();
  }
  surfaces.setTextured(true);
  assert.equal(loads.length, 0, "materialele trusei eliberate nu mai cer texturi");
  surfaces.dispose();
});

test("fiecare piesă a depozitului e din materialul ei: hala, rampa, rafturile, marfa, echipamentele", () => {
  const surfaces = createSurfaces();
  const kit = createKit(surfaces);
  const surfacesIn = (group) => new Set(materialsOf(group).map((material) => surfaces.surfaceOf(material)).filter(Boolean));
  const layout = hall({
    racks: [
      rack("A", "pallet"),
      rack("B", "shelf", { z: 8_000, depth: 600, height: 2_400, bays: [{ width: 1_000 }], levels: [{ elevation: 300 }, { elevation: 1_200 }] }),
      rack("C", "cantilever", { z: 12_000 }),
    ],
    docks: [{ id: "d1", number: 1, wall: "E", offset: 5_000, width: 3_500 }],
  });
  const groups = [];
  const keep = (group) => (groups.push(group), group);

  try {
    assert.deepEqual(surfacesIn(keep(createHallFloor(kit, layout.building))), new Set(["concrete"]));
    assert.deepEqual(surfacesIn(keep(createHallStructure(kit, layout.building))), new Set(["paint"]));
    assert.deepEqual(surfacesIn(keep(createHallShell(kit, layout))), new Set(["wallPanel", "roofPanel", "plinth", "aluminium", "diffuser"]));
    assert.deepEqual(surfacesIn(keep(createDock(kit, layout.docks[0], layout.building))), new Set(["paint", "treadPlate", "rubber"]));
    const paints = { pallet: ["rackBlue", "rackOrange", "paint"], shelf: ["paint"], cantilever: ["rackBlue", "rackOrange"] };
    for (const rack of layout.racks) assert.deepEqual(surfacesIn(keep(createRack(kit, rack))), new Set(paints[rack.type]), rack.type);

    // afară nu e nicio suprafață: terenul rămâne fundalul, cu umbrele
    assert.deepEqual(surfacesIn(keep(createGround({ minX: 0, minZ: 0, maxX: 30, maxZ: 20 }, { grid: true }))), new Set());

    const truck = createTruck(kit);
    keep(truck.group);
    assert.ok(["rubber", "paint", "plastic", "glass"].every((name) => surfacesIn(truck.group).has(name)));
    const agv = equipmentFactory("agv")(kit, { id: "agv-1", kind: "agv", x: 0, z: 0 });
    keep(agv.group);
    assert.ok(["rubber", "paint", "plastic"].every((name) => surfacesIn(agv.group).has(name)));
    const conveyor = equipmentFactory("conveyor")(kit, { id: "c-1", kind: "conveyor", x: 0, z: 0 });
    keep(conveyor.group);
    assert.ok(["rubber", "paint", "aluminium"].every((name) => surfacesIn(conveyor.group).has(name)));
  } finally {
    for (const group of groups) release(group);
    kit.dispose();
    surfaces.dispose();
  }
});

test("marfa: carton pe cutiile pline și estompate, paleți din lemn și așchii, etichete tipărite", () => {
  const surfaces = createSurfaces();
  const stock = createStockLayer(surfaces);
  const layout = hall({ racks: [rack("A", "pallet")] });
  const slots = layoutSlots(layout).slots.slice(0, 2);
  stock.set(slots.map((slot) => ({ slot })), [], new Set([slots[0].code]));

  try {
    const meshes = [];
    stock.group.traverse((object) => {
      if (object.isInstancedMesh) meshes.push(object);
    });
    const by = (name) => meshes.filter((mesh) => surfaces.surfaceOf(mesh.material) === name);
    const cartons = by("cardboard");
    assert.equal(cartons.length, 2, "cutiile pline și cele estompate");
    assert.equal(cartons[0].material, stock.cartonMaterial);
    assert.ok(cartons[1].material.transparent);
    assert.ok(by("palletWood").every((mesh) => mesh.material.projection === "grain"), "fibra lemnului pe lungimea scândurii");
    assert.equal(by("palletWood").length, 2);
    assert.equal(by("palletBlock").length, 4, "calupurile (de aproape) și paletul ca bloc (de departe), pline și estompate");
    assert.equal(by("label").length, 2);
    assert.equal(by("tape").length, 2);
  } finally {
    stock.dispose();
    surfaces.dispose();
  }
});

test("fantomele urmează materialul când i se schimbă texturile", () => {
  const material = new SurfaceMaterial({ color: 0x1d4ed8 });
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(), material);
  const group = new THREE.Group().add(mesh);
  const ghosts = createGhosts();

  ghosts.fade([group]);
  assert.equal(mesh.material.map, null);
  ghosts.restore();
  material.map = new THREE.Texture();
  material.needsUpdate = true;
  ghosts.fade([group]);
  assert.equal(mesh.material.map, material.map, "fantoma are textura nouă");
  assert.ok(mesh.material.transparent && mesh.material.opacity < 0.2);
  assert.ok(mesh.material instanceof SurfaceMaterial, "și așezarea ei în metri");
  ghosts.dispose();
  assert.equal(mesh.material, material);
  material.map.dispose();
  mesh.geometry.dispose();
});
