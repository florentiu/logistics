import * as THREE from "three";
import { cartonLook, palletParts } from "../warehouse/stock/stock.js";
import { PALLET } from "../../warehouse/layout.js";

// Marfa așezată într-o simulare, desenată ca stocul din depozit (warehouse/stock/stock.js): cutii
// kraft cu bandă adezivă și etichete albe, pe paletul EUR (scândurile și calupurile) când marfa e pe
// palet. Marfa de pe un palet se vede ca un bloc de cutii (doar desenul: CARTON), cutiile fără palet
// ca o singură cutie. Fiecare marfă are culoarea ei: în nuanța cartonului, pe banda de deasupra și
// pe dunga etichetelor.
// Totul e desenat cu instanțe (InstancedMesh): câteva apeluri de desenare, oricâte bucăți ar fi.
//
// Bucățile vin în mm, în axele din app/packing.js; scena e în m, cu podeaua spațiului la y = 0 și
// interiorul pe x ∈ [-L/2, L/2] (capătul spre +x), z ∈ [-W/2, W/2]. `hits` are câte o cutie
// nevăzută pe bucată (instanța i = bucata i), pentru alegerea cu mouse-ul.

const MM = 0.001;
const CARTON = { l: 0.4, w: 0.3, h: 0.3 }; // cutiile în care se vede împărțită marfa de pe un palet (m)
const GAP = 0.004; // între cutii
const TINT = 0.4; // cât din culoarea mărfii intră în carton (restul e kraftul lui): marfa se deosebește, cartonul rămâne carton
const unit = new THREE.BoxGeometry(1, 1, 1);
const _matrix = new THREE.Matrix4();
const _color = new THREE.Color();
const _tint = new THREE.Color();
const WHITE = new THREE.Color(0xffffff);

/**
 * Piesele unei bucăți, în m, în scenă: cutiile (mijlocul și laturile; outer: fețele spre ±z care se
 * văd, pentru etichete; top: e în rândul de sus, pentru bandă) și paletul de sub ele (sau null).
 */
export function piecesOf(box, { L, W }) {
  const [l, w, h] = [box.l * MM, box.w * MM, box.h * MM];
  const cx = L / 2 - (box.x * MM + l / 2);
  const cz = -W / 2 + (box.z * MM + w / 2);
  const y0 = box.y * MM;
  const pallet = box.item.kind === "pallet" && h > PALLET.h ? { x: cx, z: cz, y: y0, l, w } : null;
  const base = pallet ? PALLET.h : 0;
  const load = h - base;
  const [nx, nz, ny] = pallet
    ? [Math.max(1, Math.round(l / CARTON.l)), Math.max(1, Math.round(w / CARTON.w)), Math.max(1, Math.round(load / CARTON.h))]
    : [1, 1, 1];
  const [cl, cw, ch] = [l / nx, w / nz, load / ny];
  const cartons = [];
  for (let i = 0; i < nx; i++) {
    for (let k = 0; k < nz; k++) {
      for (let j = 0; j < ny; j++) {
        cartons.push({
          x: cx - l / 2 + cl * (i + 0.5),
          y: y0 + base + ch * (j + 0.5),
          z: cz - w / 2 + cw * (k + 0.5),
          l: cl - GAP,
          h: ch - GAP,
          w: cw - GAP,
          outer: [k === 0 ? -1 : null, k === nz - 1 ? 1 : null].filter(Boolean),
          top: j === ny - 1,
        });
      }
    }
  }
  return { cartons, pallet };
}

/** @param {ReturnType<import("../warehouse/core/surfaces.js").createSurfaces> | null} surfaces */
export function createGoods(surfaces) {
  const group = new THREE.Group();
  const look = cartonLook(false, surfaces);
  const hidden = new THREE.MeshBasicMaterial({ visible: false });
  let meshes = null;

  function instanced(material, count, shadows = true) {
    const mesh = new THREE.InstancedMesh(unit, material, Math.max(1, count));
    mesh.count = count;
    mesh.castShadow = shadows;
    mesh.receiveShadow = shadows;
    group.add(mesh);
    return mesh;
  }

  function clear() {
    for (const mesh of Object.values(meshes ?? {})) {
      mesh.removeFromParent();
      mesh.dispose();
    }
    meshes = null;
  }

  /**
   * Desenează bucățile ({ x, y, z, l, w, h, item } în mm) în spațiul de L × W m, fiecare cu culoarea
   * mărfii ei. Cu aceleași numere de piese (o bucată mutată), refolosește instanțele.
   */
  function set(boxes, colorOf, size) {
    const all = boxes.map((box) => ({ box, ...piecesOf(box, size), color: colorOf(box.item) }));
    const cartons = all.flatMap(({ cartons: list, color }) => list.map((carton) => ({ ...carton, color })));
    const pallets = all.filter(({ pallet }) => pallet).map(({ pallet }) => ({ pallet, ...palletParts(pallet.x, pallet.z, { w: pallet.l, d: pallet.w }) }));
    const counts = {
      hits: boxes.length,
      body: cartons.length,
      tape: cartons.filter((c) => c.top).length,
      labels: cartons.reduce((n, c) => n + c.outer.length, 0),
      boards: pallets.reduce((n, p) => n + p.boards.length, 0),
      blocks: pallets.reduce((n, p) => n + p.blocks.length, 0),
    };
    if (!meshes || Object.keys(counts).some((key) => meshes[key].count !== counts[key])) {
      clear();
      meshes = {
        hits: instanced(hidden, counts.hits, false),
        body: instanced(look.body, counts.body),
        tape: instanced(look.stripe, counts.tape, false),
        labels: instanced(look.label, counts.labels, false),
        stripes: instanced(look.stripe, counts.labels, false),
        boards: instanced(look.board, counts.boards),
        blocks: instanced(look.block, counts.blocks),
      };
    }

    all.forEach(({ box }, i) => {
      const [l, w, h] = [box.l * MM, box.w * MM, box.h * MM];
      meshes.hits.setMatrixAt(i, _matrix.makeScale(l, h, w).setPosition(size.L / 2 - (box.x * MM + l / 2), (box.y * MM) + h / 2, -size.W / 2 + (box.z * MM + w / 2)));
    });
    let t = 0;
    let e = 0;
    cartons.forEach((c, i) => {
      meshes.body.setMatrixAt(i, _matrix.makeScale(c.l, c.h, c.w).setPosition(c.x, c.y, c.z));
      _color.set(c.color);
      meshes.body.setColorAt(i, _tint.copy(WHITE).lerp(_color, TINT));
      if (c.top) {
        // banda de deasupra, în culoarea mărfii, de-a lungul cutiei
        meshes.tape.setMatrixAt(t, _matrix.makeScale(c.l + 0.006, 0.006, Math.min(0.1, c.w * 0.3)).setPosition(c.x, c.y + c.h / 2 + 0.003, c.z));
        meshes.tape.setColorAt(t++, _color);
      }
      // eticheta (cu dunga deasupra, în culoarea mărfii) pe fețele spre ±z care se văd
      const labelW = Math.min(0.24, c.l * 0.6);
      const labelH = Math.min(0.16, c.h * 0.5);
      const stripeH = labelH * 0.3;
      for (const side of c.outer) {
        const z = c.z + side * (c.w / 2 + 0.003);
        meshes.labels.setMatrixAt(e, _matrix.makeScale(labelW, labelH, 0.004).setPosition(c.x, c.y + c.h * 0.15, z));
        meshes.stripes.setMatrixAt(e, _matrix.makeScale(labelW, stripeH, 0.006).setPosition(c.x, c.y + c.h * 0.15 + labelH / 2 - stripeH / 2, z));
        meshes.stripes.setColorAt(e++, _color);
      }
    });
    let b = 0;
    let k = 0;
    for (const { pallet, boards, blocks } of pallets) {
      for (const [x, y, z, w, h, d] of boards) meshes.boards.setMatrixAt(b++, _matrix.makeScale(w, h, d).setPosition(x, pallet.y + y, z));
      for (const [x, y, z, w, h, d] of blocks) meshes.blocks.setMatrixAt(k++, _matrix.makeScale(w, h, d).setPosition(x, pallet.y + y, z));
    }
    for (const mesh of Object.values(meshes)) {
      mesh.instanceMatrix.needsUpdate = true;
      if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true;
      mesh.computeBoundingSphere();
    }
  }

  return {
    group,
    set,
    /** Cutiile nevăzute ale bucăților, pentru Raycaster (instanceId = bucata). */
    get hits() {
      return meshes?.hits ?? null;
    },
    dispose() {
      clear();
      hidden.dispose();
      for (const material of Object.values(look)) {
        surfaces?.detach(material);
        material.dispose();
      }
    },
  };
}
