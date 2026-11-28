import type * as THREE from 'three'
import type { Kit } from '../core/kit.ts'
import type { LayoutRack } from '../../../warehouse/layout.ts'
import { createCantileverRack } from './cantilever.ts'
import { createFloorRack } from './floor.ts'
import { createPalletRack } from './pallet.ts'
import { createShelfRack } from './shelf.ts'

// Un raft al depozitului, desenat după felul lui (rack.type, vezi rack-types.js): paletizare,
// polițe, stivuire la sol sau consolă. Fiecare desen e în modulul lui; piesele sunt unite (bake):
// câteva apeluri de desenare pe raft, oricât de lung. Un fel necunoscut (din altă versiune) se
// desenează ca paletizare, ca locațiile lui să se vadă.

const MODELS: Record<string, (kit: Kit, rack: LayoutRack) => THREE.Group> = {
  pallet: createPalletRack,
  shelf: createShelfRack,
  floor: createFloorRack,
  cantilever: createCantileverRack,
}

/**
 * @param {ReturnType<import("../core/kit.js").createKit>} kit
 * @param {import("../../../warehouse/layout.js").Rack} rack
 * @returns {import("three").Group} raftul, așezat pe hală; userData.labels = plăcuța (se poate ascunde)
 */
export function createRack(kit: Kit, rack: LayoutRack): THREE.Group {
  return (MODELS[rack.type] ?? createPalletRack)(kit, rack)
}
