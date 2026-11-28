import * as THREE from 'three'
import { PALLET } from '../../warehouse/layout.ts'
import type { Surfaces } from '../warehouse/core/surfaces.ts'
import { cartonLook, palletParts, type PalletPart } from '../warehouse/stock/stock.ts'

// Marfa așezată într-o simulare, desenată ca stocul din depozit (warehouse/stock/stock.ts): cutii kraft cu bandă
// adezivă și etichete albe, pe paletul EUR (scândurile și calupurile) când marfa e pe palet. Marfa de pe un palet se
// vede ca un bloc de cutii (doar desenul: CARTON), cutiile fără palet ca o singură cutie. Fiecare marfă are culoarea
// ei: în nuanța cartonului, pe banda de deasupra și pe dunga etichetelor. Totul e desenat cu instanțe
// (InstancedMesh): câteva apeluri de desenare, oricâte bucăți ar fi.
//
// Bucățile vin în mm, în axele așezării (load-plans/packing.ts); scena e în m, cu podeaua spațiului la y = 0 și
// interiorul pe x ∈ [-L/2, L/2] (capătul spre +x), z ∈ [-W/2, W/2]. `hits` are câte o cutie nevăzută pe bucată
// (instanța i = bucata i), pentru alegerea cu mouse-ul.

const MM = 0.001
const CARTON = { l: 0.4, w: 0.3, h: 0.3 } // cutiile în care se vede împărțită marfa de pe un palet (m)
const GAP = 0.004 // între cutii
const TINT = 0.4 // cât din culoarea mărfii intră în carton (restul e kraftul lui): marfa se deosebește, cartonul rămâne carton
const unit = new THREE.BoxGeometry(1, 1, 1)
const _matrix = new THREE.Matrix4()
const _color = new THREE.Color()
const _tint = new THREE.Color()
const WHITE = new THREE.Color(0xffffff)

/** O bucată pusă (mm): colțul dinspre capăt, podea și stânga, laturile cum stă și marfa ei (palet sau cutie). */
export type PlacedPiece<I extends { kind: 'pallet' | 'box' }> = { x: number; y: number; z: number; l: number; w: number; h: number; item: I }

/** Interiorul spațiului (m). */
export type Floor = { L: number; W: number }

type Carton = { x: number; y: number; z: number; l: number; h: number; w: number; outer: (1 | -1)[]; top: boolean }
type PalletAt = { x: number; z: number; y: number; l: number; w: number }

/**
 * Piesele unei bucăți, în m, în scenă: cutiile (mijlocul și laturile; outer: fețele spre ±z care se văd, pentru
 * etichete; top: e în rândul de sus, pentru bandă) și paletul de sub ele (sau null).
 */
export function piecesOf(box: PlacedPiece<{ kind: 'pallet' | 'box' }>, { L, W }: Floor): { cartons: Carton[]; pallet: PalletAt | null } {
  const [l, w, h] = [box.l * MM, box.w * MM, box.h * MM]
  const cx = L / 2 - (box.x * MM + l / 2)
  const cz = -W / 2 + (box.z * MM + w / 2)
  const y0 = box.y * MM
  const pallet = box.item.kind === 'pallet' && h > PALLET.h ? { x: cx, z: cz, y: y0, l, w } : null
  const base = pallet ? PALLET.h : 0
  const load = h - base
  const [nx, nz, ny] = pallet
    ? [Math.max(1, Math.round(l / CARTON.l)), Math.max(1, Math.round(w / CARTON.w)), Math.max(1, Math.round(load / CARTON.h))]
    : [1, 1, 1]
  const [cl, cw, ch] = [l / nx, w / nz, load / ny]
  const cartons: Carton[] = []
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
          outer: [...(k === 0 ? [-1 as const] : []), ...(k === nz - 1 ? [1 as const] : [])],
          top: j === ny - 1,
        })
      }
    }
  }
  return { cartons, pallet }
}

type Meshes = Record<'hits' | 'body' | 'tape' | 'labels' | 'stripes' | 'boards' | 'blocks', THREE.InstancedMesh>

export function createGoods<I extends { kind: 'pallet' | 'box' }>(surfaces: Surfaces | null) {
  const group = new THREE.Group()
  const look = cartonLook(false, surfaces)
  const hidden = new THREE.MeshBasicMaterial({ visible: false })
  let meshes: Meshes | null = null

  function instanced(material: THREE.Material, count: number, shadows = true) {
    const mesh = new THREE.InstancedMesh(unit, material, Math.max(1, count))
    mesh.count = count
    mesh.castShadow = shadows
    mesh.receiveShadow = shadows
    group.add(mesh)
    return mesh
  }

  function clear() {
    for (const mesh of Object.values(meshes ?? {})) {
      mesh.removeFromParent()
      mesh.dispose()
    }
    meshes = null
  }

  /**
   * Desenează bucățile în spațiul de L × W m, fiecare cu culoarea mărfii ei. Cu aceleași numere de piese (o bucată
   * mutată), refolosește instanțele.
   */
  function set(boxes: PlacedPiece<I>[], colorOf: (item: I) => THREE.ColorRepresentation, size: Floor) {
    const all = boxes.map((box) => ({ box, ...piecesOf(box, size), color: colorOf(box.item) }))
    const cartons = all.flatMap(({ cartons: list, color }) => list.map((carton) => ({ ...carton, color })))
    const pallets: { pallet: PalletAt; boards: PalletPart[]; blocks: PalletPart[] }[] = all.flatMap(({ pallet }) =>
      pallet ? [{ pallet, ...palletParts(pallet.x, pallet.z, { w: pallet.l, d: pallet.w }) }] : [],
    )
    const counts = {
      hits: boxes.length,
      body: cartons.length,
      tape: cartons.filter((c) => c.top).length,
      labels: cartons.reduce((n, c) => n + c.outer.length, 0),
      stripes: cartons.reduce((n, c) => n + c.outer.length, 0),
      boards: pallets.reduce((n, p) => n + p.boards.length, 0),
      blocks: pallets.reduce((n, p) => n + p.blocks.length, 0),
    }
    if (!meshes || (Object.keys(counts) as (keyof Meshes)[]).some((key) => meshes![key].count !== counts[key])) {
      clear()
      meshes = {
        hits: instanced(hidden, counts.hits, false),
        body: instanced(look.body, counts.body),
        tape: instanced(look.stripe, counts.tape, false),
        labels: instanced(look.label, counts.labels, false),
        stripes: instanced(look.stripe, counts.stripes, false),
        boards: instanced(look.board, counts.boards),
        blocks: instanced(look.block, counts.blocks),
      }
    }
    const drawn = meshes

    all.forEach(({ box }, i) => {
      const [l, w, h] = [box.l * MM, box.w * MM, box.h * MM]
      drawn.hits.setMatrixAt(i, _matrix.makeScale(l, h, w).setPosition(size.L / 2 - (box.x * MM + l / 2), box.y * MM + h / 2, -size.W / 2 + (box.z * MM + w / 2)))
    })
    let t = 0
    let e = 0
    cartons.forEach((c, i) => {
      drawn.body.setMatrixAt(i, _matrix.makeScale(c.l, c.h, c.w).setPosition(c.x, c.y, c.z))
      _color.set(c.color)
      drawn.body.setColorAt(i, _tint.copy(WHITE).lerp(_color, TINT))
      if (c.top) {
        // banda de deasupra, în culoarea mărfii, de-a lungul cutiei
        drawn.tape.setMatrixAt(t, _matrix.makeScale(c.l + 0.006, 0.006, Math.min(0.1, c.w * 0.3)).setPosition(c.x, c.y + c.h / 2 + 0.003, c.z))
        drawn.tape.setColorAt(t++, _color)
      }
      // eticheta (cu dunga deasupra, în culoarea mărfii) pe fețele spre ±z care se văd
      const labelW = Math.min(0.24, c.l * 0.6)
      const labelH = Math.min(0.16, c.h * 0.5)
      const stripeH = labelH * 0.3
      for (const side of c.outer) {
        const z = c.z + side * (c.w / 2 + 0.003)
        drawn.labels.setMatrixAt(e, _matrix.makeScale(labelW, labelH, 0.004).setPosition(c.x, c.y + c.h * 0.15, z))
        drawn.stripes.setMatrixAt(e, _matrix.makeScale(labelW, stripeH, 0.006).setPosition(c.x, c.y + c.h * 0.15 + labelH / 2 - stripeH / 2, z))
        drawn.stripes.setColorAt(e++, _color)
      }
    })
    let b = 0
    let k = 0
    for (const { pallet, boards, blocks } of pallets) {
      for (const [x, y, z, w, h, d] of boards) drawn.boards.setMatrixAt(b++, _matrix.makeScale(w, h, d).setPosition(x, pallet.y + y, z))
      for (const [x, y, z, w, h, d] of blocks) drawn.blocks.setMatrixAt(k++, _matrix.makeScale(w, h, d).setPosition(x, pallet.y + y, z))
    }
    for (const mesh of Object.values(drawn)) {
      mesh.instanceMatrix.needsUpdate = true
      if (mesh.instanceColor) mesh.instanceColor.needsUpdate = true
      mesh.computeBoundingSphere()
    }
  }

  return {
    group,
    set,
    /** Cutiile nevăzute ale bucăților, pentru Raycaster (instanceId = bucata). */
    get hits() {
      return meshes?.hits ?? null
    },
    dispose() {
      clear()
      hidden.dispose()
      for (const material of Object.values(look)) {
        surfaces?.detach(material)
        material.dispose()
      }
    },
  }
}
