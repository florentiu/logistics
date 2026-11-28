// Suprafețele realiste ale scenei 3D (stratul „Texturi”, web/src/three/warehouse/core): din ce e făcută fiecare
// piesă, hărțile ei (fișiere din repo, CC0), cum se așază în metri pe piese și cine le încarcă și le eliberează.
// Piesele depozitului (hala, rafturile, stocul) sunt încă surse de portat: warehouse-pieces.test.js.
// node --test (npm test).

import { test } from "node:test";
import assert from "node:assert/strict";
import { readFileSync, readdirSync } from "node:fs";
import * as THREE from "../../web/node_modules/three/build/three.module.js"; // același three.js ca modulele din web/
import { SurfaceMaterial, projectedUv } from "../../web/src/three/warehouse/core/surface-material.ts";
import { SURFACES, createSurfaces } from "../../web/src/three/warehouse/core/surfaces.ts";
import { diffuserTexture, shippingLabelTexture, tireMarksTexture } from "../../web/src/three/warehouse/core/drawn-textures.ts";
import { createKit } from "../../web/src/three/warehouse/core/kit.ts";
import { GLOW_WHITE } from "../../web/src/three/warehouse/core/palette.ts";

const TEXTURES = new URL("../../web/src/three/warehouse/textures/", import.meta.url);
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
