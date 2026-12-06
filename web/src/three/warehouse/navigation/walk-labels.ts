import * as THREE from 'three'
import { createTextBatch } from '../core/text.ts'
import type { Slot } from '../../../warehouse/layout.ts'

// Etichetele de plimbare: codul fiecărei locații din jurul omului (până la RADIUS metri), lipit pe
// grinda ei, pe fața raftului, cu fața spre culoar, cum sunt etichetele adevărate de pe grinzi
// (fixe: nu se întorc după om; din spatele raftului nu se văd). Locațiile se caută pe celule de
// RADIUS m (slotIndex), doar în jurul omului, deci oricât de mare e depozitul; pe ecran sunt cel mult
// MAX. Ramele sunt o singură piesă cu instanțe, iar codurile, un lot de texte refolosite
// (core/text.ts): două apeluri de desenare cu totul.

const RADIUS = 9 // m
const MAX = 90
const WIDTH = 0.34 // m
const HEIGHT = 0.12

/** Rama etichetei: albă, cu chenar închis la culoare; una singură, pentru toate etichetele. */
function frameTexture() {
  const canvas = document.createElement('canvas')
  canvas.width = 256
  canvas.height = 90
  const ctx = canvas.getContext('2d')
  if (ctx) {
    ctx.fillStyle = '#ffffff'
    ctx.fillRect(0, 0, 256, 90)
    ctx.strokeStyle = '#0f172a'
    ctx.lineWidth = 6
    ctx.strokeRect(3, 3, 250, 84)
  }
  const texture = new THREE.CanvasTexture(canvas)
  texture.colorSpace = THREE.SRGBColorSpace
  texture.anisotropy = 4
  return texture
}

/**
 * Unde stă eticheta unei locații: pe fața raftului, pe grinda locației (puțin sub ea), în m. La
 * stivuirea la sol nu sunt grinzi: etichetele paleților unul peste altul stau jos, una peste alta,
 * lângă linia locului (altfel ar pluti în aer deasupra unui loc gol).
 */
export function labelPoint(slot: Pick<Slot, 'x' | 'y' | 'z' | 'angle' | 'depth' | 'type' | 'level'>) {
  const out = slot.depth / 2 + 0.01 // fața raftului e spre -z în sistemul lui; chiar în fața grinzii
  return {
    x: slot.x - Math.sin(slot.angle) * out,
    y: slot.type === 'floor' ? 0.12 + (slot.level - 1) * 0.15 : Math.max(0.12, slot.y - 0.07),
    z: slot.z - Math.cos(slot.angle) * out,
  }
}

/** Locațiile cele mai apropiate de (x, z), cel mult `max`, până la `radius` metri. */
export function nearbySlots(slots: Slot[], x: number, z: number, { radius = RADIUS, max = MAX }: { radius?: number; max?: number } = {}) {
  const near: { slot: Slot; d: number }[] = []
  for (const slot of slots) {
    const p = labelPoint(slot)
    const d = Math.hypot(p.x - x, p.z - z)
    if (d <= radius) near.push({ slot, d })
  }
  return near
    .sort((a, b) => a.d - b.d)
    .slice(0, max)
    .map((entry) => entry.slot)
}

/** Locațiile pe celule de RADIUS m, după locul etichetei: se caută doar printre cele din jurul unui punct. */
export function slotIndex(slots: Slot[]) {
  const cells = new Map<string, Slot[]>()
  const keyOf = (i: number, j: number) => `${i}:${j}`
  for (const slot of slots) {
    const { x, z } = labelPoint(slot)
    const key = keyOf(Math.floor(x / RADIUS), Math.floor(z / RADIUS))
    let cell = cells.get(key)
    if (!cell) cells.set(key, (cell = []))
    cell.push(slot)
  }
  return {
    /** Locațiile din celulele atinse de cercul de rază `radius` m în jurul lui (x, z) (și câteva din afara lui). */
    around(x: number, z: number, radius = RADIUS) {
      const found: Slot[] = []
      for (let i = Math.floor((x - radius) / RADIUS); i <= Math.floor((x + radius) / RADIUS); i++) {
        for (let j = Math.floor((z - radius) / RADIUS); j <= Math.floor((z + radius) / RADIUS); j++) found.push(...(cells.get(keyOf(i, j)) ?? []))
      }
      return found
    },
  }
}

const _place = new THREE.Matrix4()
const LIFT = new THREE.Matrix4().makeTranslation(0, 0, 0.001) // codul, chiar în fața plăcii

export function createWalkLabels() {
  const group = new THREE.Group()
  group.name = 'walk-labels'
  const plate = new THREE.PlaneGeometry(WIDTH, HEIGHT) // aceeași pentru toate
  const texture = frameTexture()
  const frame = new THREE.MeshBasicMaterial({ map: texture })
  const plates = new THREE.InstancedMesh(plate, frame, MAX)
  plates.count = 0
  const texts = createTextBatch()
  group.add(plates, texts.object)
  let index: { slots: Slot[]; around: ReturnType<typeof slotIndex>['around'] } | null = null
  let last: { x: number; z: number } | null = null

  /** Fără etichete (plimbarea s-a oprit, altă configurație). */
  function clear() {
    plates.count = 0
    texts.show([])
    last = null
  }

  return {
    group,
    /**
     * Arată etichetele din jurul omului (x, z în m), printre locațiile date; se recalculează doar când omul s-a mutat
     * destul. `visible`: stratul etichetelor e pornit.
     */
    update(slots: Slot[], x: number, z: number, visible = true) {
      group.visible = visible
      if (!visible) return
      if (index?.slots !== slots) {
        index = { slots, around: slotIndex(slots).around }
        last = null
      }
      if (last && Math.hypot(last.x - x, last.z - z) < 0.4) return
      last = { x, z }
      const near = nearbySlots(index.around(x, z), x, z)
      near.forEach((slot, i) => {
        const p = labelPoint(slot)
        // fața plăcii (+z) spre culoar: fața raftului e spre -z în sistemul lui, rotit cu angle
        plates.setMatrixAt(i, _place.makeRotationY(slot.angle + Math.PI).setPosition(p.x, p.y, p.z))
      })
      plates.count = near.length
      plates.instanceMatrix.needsUpdate = true
      plates.computeBoundingSphere()
      texts.show(
        near.map((slot, i) => {
          const matrix = plates.getMatrixAt(i, new THREE.Matrix4()).multiply(LIFT)
          return { key: slot.code, text: slot.code, matrix, size: HEIGHT * 0.5, color: '#0f172a', font: 'mono' as const, maxWidth: WIDTH * 0.88 }
        }),
      )
    },
    clear,
    dispose() {
      clear()
      texts.dispose()
      plates.dispose()
      plate.dispose()
      texture.dispose()
      frame.dispose()
      group.removeFromParent()
    },
  }
}
