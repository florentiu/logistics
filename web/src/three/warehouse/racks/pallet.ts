import * as THREE from 'three'
import { COLORS } from '../core/palette.ts'
import type { Kit } from '../core/kit.ts'
import { MM, rackLength, type LayoutRack } from '../../../warehouse/layout.ts'
import { frameXs, rowSign } from './parts.ts'

// Raftul de paletizare: cadrele (doi stâlpi albaștri cu contravântuiri) între coloane, grinzile
// portocalii pe față și pe spate la fiecare nivel, polițele și plăcuța rândului deasupra capătului
// cu coloana 01.

const UPRIGHT = 0.09
const INSET = 0.05 // stâlpii și grinzile, de la marginea adâncimii

/** Structura, în sistemul raftului. */
export function palletStructure(kit: Kit, rack: LayoutRack) {
  const L = rackLength(rack) * MM
  const D = rack.depth * MM
  const H = rack.height * MM
  const elevations = rack.levels.map((level) => level.elevation * MM)

  const blue = kit.material(COLORS.rackBlue, { roughness: 0.78, metalness: 0.12, surface: 'rackBlue' })
  const orange = kit.material(COLORS.rackOrange, { roughness: 0.75, metalness: 0.08, surface: 'rackOrange' })
  const deck = kit.material(COLORS.rackDeck, { roughness: 0.9, surface: 'paint' })

  const structure = new THREE.Group()
  const halfD = D / 2 - INSET

  // cadrele: la începutul raftului și după fiecare coloană
  const braces = [...elevations.slice(1), H - 0.1]
  for (const x of frameXs(rack)) {
    for (const z of [-halfD, halfD]) {
      const upright = kit.mesh(kit.box(UPRIGHT, H, UPRIGHT), blue, { castShadow: false })
      upright.position.set(x, H / 2, z)
      structure.add(upright)
    }
    for (const y of braces) {
      const brace = new THREE.Mesh(kit.box(0.05, 0.05, D - 0.1), blue)
      brace.position.set(x, y, 0)
      structure.add(brace)
    }
  }

  // la fiecare nivel: grinda din față și cea din spate, polița dintre ele
  for (const y of elevations) {
    for (const z of [-halfD, halfD]) {
      const beam = kit.mesh(kit.box(L, 0.1, 0.07), orange, { castShadow: false })
      beam.position.set(0, y - 0.05, z)
      structure.add(beam)
    }
    const shelf = new THREE.Mesh(kit.box(Math.max(0.1, L - 0.12), 0.03, Math.max(0.1, D - 0.16)), deck)
    shelf.position.set(0, y - 0.015, 0)
    shelf.receiveShadow = true
    structure.add(shelf)
  }

  return structure
}

/** Plăcuța rândului, deasupra capătului cu coloana 01. */
export const palletSign = (kit: Kit, rack: LayoutRack) => rowSign(kit, rack, rack.height * MM - 0.27)
