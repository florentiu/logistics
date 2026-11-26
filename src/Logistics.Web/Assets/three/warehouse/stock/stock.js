import * as THREE from "three";
import { release } from "../core/kit.js";
import { COLORS } from "../core/palette.js";
import { PALLET, loadPieces } from "../../../warehouse/layout.js";
import { textureSwitch } from "../core/texture-switch.js";

// Stocul de pe rafturi: pe fiecare locație ocupată, ce încape în ea după felul raftului (loadPieces:
// paleți pe raftul de paletizare și la sol, colete pe poliță, un pachet lung pe consolă), ca cutii
// kraft cu bandă adezivă și etichete albe cu dunga în culoarea clasei de marfă; sub cutiile de pe
// paleți, paletul EUR (scândurile de sus, traversele, calupurile și tălpile); pe locațiile
// blocate, un volum roșu transparent. Totul e desenat cu instanțe (InstancedMesh): câteva apeluri de desenare, oricâte
// locații ar fi. Cu un filtru (căutarea), ce nu se potrivește devine aproape transparent.

// Plain Cardboard (Paper 0021), TextureCan (CC0): https://www.texturecan.com/details/364/
const CARTON_COLOR = new URL("../textures/cardboard-color.webp", import.meta.url).href;
const CARTON_NORMAL = new URL("../textures/cardboard-normal.webp", import.meta.url).href;

const unit = new THREE.BoxGeometry(1, 1, 1);
const unitEdges = new THREE.EdgesGeometry(unit, 15);
const _matrix = new THREE.Matrix4();
const _place = new THREE.Matrix4();
const _piece = new THREE.Matrix4();
const _scale = new THREE.Matrix4();
const _color = new THREE.Color();
const _up = new THREE.Vector3(0, 1, 0);
const _v = new THREE.Vector3();

/** Matricea locației: mijlocul de pe grindă și rotația raftului. */
function placeOf(slot, target) {
  return target.makeRotationAxis(_up, slot.angle).setPosition(slot.x, slot.y, slot.z);
}

/** Matricea unei piese: așezarea, mutarea în sistemul locației și mărimea. */
function compose(place, x, y, z, w, h, d) {
  _piece.makeTranslation(x, y, z);
  _scale.makeScale(w, h, d);
  return _matrix.multiplyMatrices(place, _piece).multiply(_scale);
}

/** Conturul tuturor cutiilor, într-o singură linie (pozițiile calculate aici, nu pe placa video). */
function edgesFor(matrices, material) {
  const source = unitEdges.attributes.position;
  const positions = new Float32Array(matrices.length * source.count * 3);
  let offset = 0;
  for (const matrix of matrices) {
    for (let i = 0; i < source.count; i++) {
      _v.fromBufferAttribute(source, i).applyMatrix4(matrix);
      positions[offset++] = _v.x;
      positions[offset++] = _v.y;
      positions[offset++] = _v.z;
    }
  }
  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute("position", new THREE.BufferAttribute(positions, 3));
  geometry.userData.owned = true;
  return new THREE.LineSegments(geometry, material);
}

/**
 * Cât din locație se vede plin, după ocupare (1 = plină; null: nu se știe, se vede plină): din
 * mai multe piese (colete, paleți la sol), atâtea câte sunt ocupate; dintr-una, mai joasă.
 */
export function filled(pieces, fill) {
  if (fill == null) return pieces;
  const ratio = Math.min(1, Math.max(0, fill));
  if (pieces.length > 1) return pieces.slice(0, Math.max(1, Math.ceil(pieces.length * ratio - 1e-9)));
  return pieces.map((piece) => ({ ...piece, h: piece.h * Math.max(0.15, ratio) }));
}

/**
 * Piesele unui palet EUR (în sistemul locației, cu mijlocul paletului în x, z), după mărimea lui:
 * de sus în jos, cinci scânduri pe adâncime, trei traverse de-a latul, nouă calupuri (trei rânduri
 * de câte trei, cu golurile pentru furci între ele) și trei tălpi. Grosimile sunt ale paletului EUR
 * (22 mm scândurile, 78 mm calupurile: 144 mm cu totul).
 * @returns {{ boards: number[][], blocks: number[][] }} câte [x, y, z, w, h, d] (y: mijlocul)
 */
function palletParts(x, z, { w, d }) {
  const board = 0.022;
  const block = PALLET.h - 3 * board;
  const deckW = Math.min(0.145, w * 0.18);
  const blockW = Math.min(0.145, w * 0.18);
  const blockD = Math.min(0.1, d * 0.12);
  const across = [-1, 0, 1].map((k) => x + k * (w / 2 - blockW / 2));
  const along = [-1, 0, 1].map((k) => z + k * (d / 2 - blockD / 2));
  const boards = [
    // scândurile de sus, pe adâncime, cu marginile pe muchiile paletului
    ...[0, 1, 2, 3, 4].map((k) => [x - w / 2 + deckW / 2 + (k * (w - deckW)) / 4, PALLET.h - board / 2, z, deckW, board, d]),
    // traversele, de-a latul, peste calupuri
    ...along.map((bz) => [x, board + block + board / 2, bz, w, board, blockD]),
    // tălpile, pe adâncime, sub calupuri
    ...across.map((bx) => [bx, board / 2, z, blockW, board, d]),
  ];
  const blocks = across.flatMap((bx) => along.map((bz) => [bx, board + block / 2, bz, blockW, block, blockD]));
  return { boards, blocks };
}

function instanced(material, count, { shadows = true } = {}) {
  const mesh = new THREE.InstancedMesh(unit, material, count);
  mesh.castShadow = shadows && !material.transparent;
  mesh.receiveShadow = shadows;
  return mesh;
}

// Materialele sunt ale stratului (nu se eliberează la fiecare set(), doar la dispose()).
function cartonLook(dim) {
  const look = (color, roughness) => new THREE.MeshStandardMaterial({
    color,
    roughness,
    metalness: color === COLORS.boxKraft ? 0.04 : 0,
    transparent: dim,
    opacity: dim ? 0.12 : 1,
    depthWrite: !dim,
    polygonOffset: true,
    polygonOffsetFactor: 1,
    polygonOffsetUnits: 1,
  });
  return {
    body: look(COLORS.boxKraft, 0.88),
    tape: look(COLORS.boxTape, 0.9),
    label: look(COLORS.label, 0.8),
    stripe: look(0xffffff, 0.55),
    board: look(COLORS.palletBoard, 0.92),
    block: look(COLORS.palletBlock, 0.95),
    edges: new THREE.LineBasicMaterial({ color: COLORS.line, transparent: dim, opacity: dim ? 0.12 : 1 }),
  };
}

export function createStockLayer(anisotropy = 1) {
  const group = new THREE.Group();
  const looks = { normal: cartonLook(false), dim: cartonLook(true) };
  const cartonBodies = [looks.normal.body, looks.dim.body];
  for (const body of cartonBodies) body.normalScale.setScalar(0.3);
  const loader = new THREE.TextureLoader();
  const cartonColor = textureSwitch(loader, CARTON_COLOR, anisotropy, "map", cartonBodies, (map) => {
    for (const body of cartonBodies) body.color.setHex(map ? 0xffffff : COLORS.boxKraft);
  });
  const cartonNormal = textureSwitch(loader, CARTON_NORMAL, anisotropy, "normalMap", cartonBodies);
  const blockedLook = {
    volume: new THREE.MeshBasicMaterial({ color: COLORS.red, transparent: true, opacity: 0.16, depthWrite: false }),
    edges: new THREE.LineBasicMaterial({ color: COLORS.red }),
  };
  let parts = new THREE.Group();
  group.add(parts);

  /** Cutiile unui set (normal sau estompat): corpul, banda, etichetele și dungile colorate. */
  function cartons(items, look) {
    const pieces = items.flatMap(({ slot, color, fill }) => filled(loadPieces(slot), fill).map((piece) => ({ slot, color, piece })));
    if (pieces.length === 0) return;
    const body = instanced(look.body, pieces.length);
    const tape = instanced(look.tape, pieces.length, { shadows: false });
    const labels = instanced(look.label, pieces.length * 2, { shadows: false });
    const stripes = instanced(look.stripe, pieces.length * 2, { shadows: false });
    const outlines = [];

    pieces.forEach(({ slot, color, piece }, i) => {
      const { x, y, z, w, h, d } = piece;
      placeOf(slot, _place);
      body.setMatrixAt(i, compose(_place, x, y + h / 2, z, w, h, d));
      outlines.push(_matrix.clone());
      tape.setMatrixAt(i, compose(_place, x, y + h + 0.005, z, w + 0.008, 0.015, Math.min(0.14, d * 0.3)));
      // eticheta (cu dunga deasupra) în colțul de sus, pe fața și pe spatele cutiei; mai mică la colete
      const labelW = Math.min(0.28, w * 0.45);
      const labelH = Math.min(0.22, h * 0.35);
      const stripeH = (labelH * 3) / 11;
      const top = y + h - Math.min(0.18, h * 0.22);
      const lx = x + w / 2 - Math.min(0.14, w * 0.15) - labelW / 2;
      _color.setHex(color ?? COLORS.unassigned);
      [1, -1].forEach((side, j) => {
        labels.setMatrixAt(i * 2 + j, compose(_place, lx, top - labelH / 2, z + side * (d / 2 + 0.006), labelW, labelH, 0.012));
        stripes.setMatrixAt(i * 2 + j, compose(_place, lx, top - stripeH / 2, z + side * (d / 2 + 0.008), labelW, stripeH, 0.016));
        stripes.setColorAt(i * 2 + j, _color);
      });
    });

    for (const mesh of [body, tape, labels, stripes]) {
      mesh.instanceMatrix.needsUpdate = true;
      mesh.computeBoundingSphere();
      parts.add(mesh);
    }
    stripes.instanceColor.needsUpdate = true;
    parts.add(edgesFor(outlines, look.edges));
    pallets(pieces.filter(({ piece }) => piece.pallet), look);
  }

  /** Paleții de sub cutii: scândurile și calupurile, câte o instanță pe piesă; conturul, doar pe placa de sus. */
  function pallets(pieces, look) {
    if (pieces.length === 0) return;
    const shapes = pieces.map(({ slot, piece }) => ({ slot, piece, ...palletParts(piece.x, piece.z, piece.pallet) }));
    const boards = instanced(look.board, shapes.reduce((n, s) => n + s.boards.length, 0));
    const blocks = instanced(look.block, shapes.reduce((n, s) => n + s.blocks.length, 0));
    const outlines = [];
    let b = 0;
    let k = 0;
    for (const { slot, piece, boards: planks, blocks: feet } of shapes) {
      placeOf(slot, _place);
      for (const [x, y, z, w, h, d] of planks) boards.setMatrixAt(b++, compose(_place, x, y, z, w, h, d));
      for (const [x, y, z, w, h, d] of feet) blocks.setMatrixAt(k++, compose(_place, x, y, z, w, h, d));
      outlines.push(compose(_place, piece.x, PALLET.h - 0.011, piece.z, piece.pallet.w, 0.022, piece.pallet.d).clone());
    }
    for (const mesh of [boards, blocks]) {
      mesh.instanceMatrix.needsUpdate = true;
      mesh.computeBoundingSphere();
      parts.add(mesh);
    }
    parts.add(edgesFor(outlines, look.edges));
  }

  function blockedVolumes(slots) {
    if (slots.length === 0) return;
    const volumes = instanced(blockedLook.volume, slots.length, { shadows: false });
    const outlines = [];
    slots.forEach((slot, i) => {
      placeOf(slot, _place);
      const h = Math.max(0.2, slot.clearance - 0.12);
      volumes.setMatrixAt(i, compose(_place, 0, h / 2 + 0.02, 0, slot.width - 0.16, h, slot.depth + 0.04));
      outlines.push(_matrix.clone());
    });
    volumes.instanceMatrix.needsUpdate = true;
    volumes.computeBoundingSphere();
    parts.add(volumes, edgesFor(outlines, blockedLook.edges));
  }

  return {
    group,
    cartonMaterial: looks.normal.body,
    setTextured(on) {
      cartonColor.set(on);
      cartonNormal.set(on);
    },
    /**
     * @param {{ slot: object, color?: number, fill?: number | null }[]} occupied locațiile cu marfă, culoarea clasei ei și ocuparea (1 = plină)
     * @param {object[]} blocked locațiile blocate
     * @param {Set<string> | null} [filter] codurile care rămân pline; celelalte se estompează
     */
    set(occupied, blocked, filter = null) {
      release(parts);
      parts = new THREE.Group();
      group.add(parts);
      const shown = filter ? occupied.filter(({ slot }) => filter.has(slot.code)) : occupied;
      const faded = filter ? occupied.filter(({ slot }) => !filter.has(slot.code)) : [];
      cartons(shown, looks.normal);
      cartons(faded, looks.dim);
      blockedVolumes(filter ? blocked.filter((slot) => filter.has(slot.code)) : blocked);
    },
    dispose() {
      release(group);
      cartonColor.dispose();
      cartonNormal.dispose();
      for (const look of [looks.normal, looks.dim, blockedLook]) for (const material of Object.values(look)) material.dispose();
    },
  };
}
