import * as THREE from 'three'
import { FLOOR, SOFT_EDGES, bake, type Kit } from '../core/kit.ts'
import { COLORS } from '../core/palette.ts'
import { COLUMN_INSET, COLUMN_SIZE, MM, buildingColumns, type Layout } from '../../../warehouse/layout.ts'

// Hala: placa de beton și structura metalică vopsită. Stâlpii stau în două șiruri, lângă pereții de nord și de sud, și
// se ascund cu peretele lor; grinzile de margine, fermele și panele țin acoperișul și se ascund cu el (shell.ts).

const PURLIN = 0.14 // latura panei
const EAVE = 0.34 // înălțimea grinzii de margine

/** n valori egal depărtate între a și b, cu capetele incluse. */
function spread(a: number, b: number, n: number) {
  if (n <= 1) return [(a + b) / 2]
  return Array.from({ length: n }, (_, i) => a + ((b - a) * i) / (n - 1))
}

/** Panele și fața de sus a grinzilor de margine (m): puțin peste înălțimea halei. Stâlpii urcă până sub grinzi. */
const purlinHeight = (building: Layout['building']) => building.height * MM + 0.3
const eaveTop = (building: Layout['building']) => purlinHeight(building) + PURLIN / 2

/** O piesă a structurii: oțel vopsit, cu contur discret, fără umbră. */
function steelPiece(kit: Kit) {
  const steel = kit.material(COLORS.hallSteel, { roughness: 0.85, surface: 'paint' })
  return (geometry: THREE.BufferGeometry) => kit.mesh(geometry, steel, { edges: SOFT_EDGES, castShadow: false })
}

/** Centrele stâlpilor (m): cei din reguli, din plan și din plimbare (buildingColumns, ca în server). */
const columnCentres = (building: Layout['building']) =>
  buildingColumns(building).map((c) => ({ x: (c.x + c.length / 2) * MM, z: (c.z + c.width / 2) * MM }))

/** Placa halei. */
export function createHallFloor(kit: Kit, building: Layout['building']) {
  const L = building.length * MM
  const W = building.width * MM
  const slab = new THREE.Mesh(kit.floorPlane(L, W), kit.material(COLORS.floor, { roughness: 0.95, metalness: 0, surface: 'concrete' }))
  slab.position.set(L / 2, 0.004, W / 2)
  slab.receiveShadow = true
  slab.renderOrder = FLOOR.slab // peste teren, sub tot ce e vopsit pe ea
  return slab
}

/** Șirul de stâlpi de lângă peretele de nord sau de sud (câte unul pe fiecare ax), unit într-o singură piesă. */
export function createHallColumns(kit: Kit, building: Layout['building'], wall: 'N' | 'S') {
  const group = new THREE.Group()
  const piece = steelPiece(kit)
  const size = COLUMN_SIZE * MM
  const height = eaveTop(building) - EAVE
  const middle = (building.width * MM) / 2
  for (const { x, z } of columnCentres(building)) {
    if ((z < middle) !== (wall === 'N')) continue
    const column = piece(kit.box(size, height, size))
    column.position.set(x, height / 2, z)
    group.add(column)
  }
  return bake(group)
}

/**
 * Ce ține acoperișul, peste stâlpi: grinzile de margine, câte o fermă pe fiecare ax de stâlpi și panele, unite într-o
 * singură piesă.
 */
export function createRoofFrame(kit: Kit, building: Layout['building']) {
  const group = new THREE.Group()
  const L = building.length * MM
  const W = building.width * MM
  const H = building.height * MM
  const inset = COLUMN_INSET * MM
  const piece = steelPiece(kit)

  const columnsX = [...new Set(columnCentres(building).map((c) => c.x))]
  const purlinsZ = spread(inset, W - inset, Math.ceil((W - 2 * inset) / ((building.purlinSpacing ?? 9100) * MM)) + 1)
  const span = W - 2 * inset
  const columnSize = COLUMN_SIZE * MM

  // Grinzile longitudinale se reazemă pe toată lățimea stâlpilor, inclusiv la colțuri.
  const eave = kit.box(L - 2 * inset + columnSize, EAVE, columnSize)
  for (const z of [inset, W - inset]) {
    const beam = piece(eave)
    beam.position.set(L / 2, eaveTop(building) - EAVE / 2, z)
    group.add(beam)
  }

  const chordHeight = 0.2
  const bottomY = H - 0.55
  const topY = H + 0.15
  const chord = kit.box(0.18, chordHeight, span)
  // Diagonalele formează triunghiuri între tălpi și ajung la aceeași înălțime la ambele capete.
  const panels = 2 * Math.max(1, Math.ceil(span / 7))
  const pitch = span / panels
  const rise = topY - bottomY
  const brace = kit.box(0.08, 0.08, Math.hypot(pitch, rise))
  const angle = Math.atan2(rise, pitch)

  for (const x of columnsX) {
    const bottom = piece(chord)
    bottom.position.set(x, bottomY, W / 2)
    const top = piece(chord)
    top.position.set(x, topY, W / 2)
    group.add(bottom, top)

    for (let panel = 0; panel < panels; panel++) {
      const diagonal = piece(brace)
      diagonal.position.set(x, (bottomY + topY) / 2, inset + (panel + 0.5) * pitch)
      diagonal.rotation.x = panel % 2 === 0 ? -angle : angle
      group.add(diagonal)
    }
  }

  for (const z of purlinsZ.slice(1, -1)) {
    const purlin = piece(kit.box(L, PURLIN, PURLIN))
    purlin.position.set(L / 2, purlinHeight(building), z)
    group.add(purlin)
  }

  return bake(group)
}
