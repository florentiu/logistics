import type * as THREE from 'three'
import type { Kit } from '../core/kit.ts'
import type { LayoutRack } from '../../../warehouse/layout.ts'
import { cantileverSign, cantileverStructure } from './cantilever.ts'
import { floorSign, floorStructure } from './floor.ts'
import { palletSign, palletStructure } from './pallet.ts'
import { firstEnd, type SignPlace } from './parts.ts'
import { shelfSign, shelfStructure } from './shelf.ts'

// Felurile de raft ale depozitului (rack.type, vezi warehouse/rack-types.ts): paletizare, polițe, stivuire la sol sau
// consolă. Fiecare desen e în modulul lui: structura (piesele, în sistemul raftului, neunite) și locul plăcuței rândului.
// Un fel necunoscut (din altă versiune) se desenează ca paletizare, ca locațiile lui să se vadă. Pe hală le așază,
// pe toate deodată, racks.ts.

/** Desenul unui fel de raft: structura și locul plăcuței rândului, fiecare în sistemul raftului. */
export type RackModel = {
  structure: (kit: Kit, rack: LayoutRack) => THREE.Group
  sign: (rack: LayoutRack) => SignPlace
}

const MODELS: Record<string, RackModel> = {
  pallet: { structure: palletStructure, sign: palletSign },
  shelf: { structure: shelfStructure, sign: shelfSign },
  floor: { structure: floorStructure, sign: floorSign },
  cantilever: { structure: cantileverStructure, sign: cantileverSign },
}

/** Felul desenat al raftului: al lui sau, dacă nu e cunoscut, paletizarea. */
const drawnType = (rack: LayoutRack) => (Object.hasOwn(MODELS, rack.type) ? rack.type : 'pallet')

/** Desenul raftului, după felul lui. */
export const rackModel = (rack: LayoutRack) => MODELS[drawnType(rack)]!

/**
 * Forma raftului: tot ce citește desenul structurii (felul, adâncimea, înălțimea, coloanele, nivelurile și capătul
 * cu coloana 01). Două rafturi cu aceeași formă au aceeași structură, deci aceeași geometrie.
 */
export function shapeKey(rack: LayoutRack) {
  return JSON.stringify([
    drawnType(rack),
    rack.depth,
    rack.height,
    rack.bays.map((bay) => bay.width),
    rack.levels.map((level) => level.elevation),
    firstEnd(rack),
  ])
}
