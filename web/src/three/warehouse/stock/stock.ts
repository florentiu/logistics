import * as THREE from 'three'
import { PALLET } from '../../../warehouse/layout.ts'
import { COLORS } from '../core/palette.ts'
import { surfaceMaterial, type SurfaceName, type Surfaces } from '../core/surfaces.ts'

// Marfa ca în depozit: cutii kraft cu bandă adezivă și etichete albe cu dunga în culoarea mărfii, pe paletul EUR
// (scândurile de sus, traversele, calupurile și tălpile). Cu stratul „Texturi” (surfaces.ts): carton ondulat, bandă
// lucioasă, etichete de expediere tipărite, scânduri de molid și calupuri din așchii presate. O folosește marfa
// simulărilor de încărcare (three/cargo/goods.ts); stratul de stoc al rafturilor vine aici odată cu scena
// depozitului.

/** Grosimea scândurilor paletului EUR (m). */
const BOARD = 0.022

/** Golul pentru furci, cât calupul de înalt (m). */
const FORK_GAP = PALLET.h - 3 * BOARD

/** O piesă de palet: mijlocul [x, y, z] și laturile [w, h, d] (m). */
export type PalletPart = [x: number, y: number, z: number, w: number, h: number, d: number]

/**
 * Piesele unui palet EUR (în sistemul locației, cu mijlocul paletului în x, z), după mărimea lui: de sus în jos,
 * cinci scânduri pe adâncime, trei traverse de-a latul, nouă calupuri (trei rânduri de câte trei, cu golurile pentru
 * furci între ele) și trei tălpi. Grosimile sunt ale paletului EUR (22 mm scândurile, 78 mm calupurile: 144 mm cu
 * totul). y e mijlocul piesei.
 */
export function palletParts(x: number, z: number, { w, d }: { w: number; d: number }): { boards: PalletPart[]; blocks: PalletPart[] } {
  const deckW = Math.min(0.145, w * 0.18)
  const blockW = Math.min(0.145, w * 0.18)
  const blockD = Math.min(0.1, d * 0.12)
  const across = [-1, 0, 1].map((k) => x + k * (w / 2 - blockW / 2))
  const along = [-1, 0, 1].map((k) => z + k * (d / 2 - blockD / 2))
  const boards: PalletPart[] = [
    // scândurile de sus, pe adâncime, cu marginile pe muchiile paletului
    ...[0, 1, 2, 3, 4].map((k): PalletPart => [x - w / 2 + deckW / 2 + (k * (w - deckW)) / 4, PALLET.h - BOARD / 2, z, deckW, BOARD, d]),
    // traversele, de-a latul, peste calupuri
    ...along.map((bz): PalletPart => [x, BOARD + FORK_GAP + BOARD / 2, bz, w, BOARD, blockD]),
    // tălpile, pe adâncime, sub calupuri
    ...across.map((bx): PalletPart => [bx, BOARD / 2, z, blockW, BOARD, d]),
  ]
  const blocks = across.flatMap((bx) => along.map((bz): PalletPart => [bx, BOARD + FORK_GAP / 2, bz, blockW, FORK_GAP, blockD]))
  return { boards, blocks }
}

/**
 * Materialele unui set de cutii (pline sau estompate), cu suprafețele lor: corpul, banda, eticheta, dunga ei,
 * scândurile și calupurile paletului. Sunt ale celui care le cere: le eliberează el, cu surfaces.detach, la
 * dispose().
 */
export function cartonLook(dim: boolean, surfaces: Surfaces | null) {
  const look = (color: number, roughness: number, surface: SurfaceName | null = null) => {
    const parameters: THREE.MeshStandardMaterialParameters = {
      color,
      roughness,
      metalness: color === COLORS.boxKraft ? 0.04 : 0,
      transparent: dim,
      opacity: dim ? 0.12 : 1,
      depthWrite: !dim,
    }
    if (!surface) return new THREE.MeshStandardMaterial(parameters)
    const material = surfaceMaterial(surface, parameters)
    surfaces?.attach(material, surface)
    return material
  }
  return {
    body: look(COLORS.boxKraft, 0.88, 'cardboard'),
    tape: look(COLORS.boxTape, 0.9, 'tape'),
    label: look(COLORS.label, 0.8, 'label'),
    stripe: look(0xffffff, 0.55),
    board: look(COLORS.palletBoard, 0.92, 'palletWood'),
    block: look(COLORS.palletBlock, 0.95, 'palletBlock'),
  }
}
