import * as THREE from 'three'
import { release } from '../core/kit.ts'
import { sceneText } from '../core/text.ts'
import type { Slot } from '../../../warehouse/layout.ts'

// Etichetele de plimbare: codul fiecărei locații din jurul omului (până la RADIUS metri), lipit pe
// grinda ei, pe fața raftului, cu fața spre culoar, cum sunt etichetele adevărate de pe grinzi
// (fixe: nu se întorc după om; din spatele raftului nu se văd). Se fac doar pentru locațiile
// apropiate și se refolosesc: oricât de mare e depozitul, pe ecran sunt cel mult MAX, iar ce nu
// mai e aproape se eliberează. Rama e aceeași pentru toate; codul e text pe placa video (core/text.ts).

const RADIUS = 9 // m
const MAX = 90
const KEEP = 160 // câte plăcuțe rămân făcute (pentru întoarceri), peste cele de pe ecran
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

export function createWalkLabels() {
  const group = new THREE.Group()
  group.name = 'walk-labels'
  const made = new Map<string, THREE.Group>() // cod → plăcuța
  const plate = new THREE.PlaneGeometry(WIDTH, HEIGHT) // aceeași pentru toate
  const texture = frameTexture()
  const frame = new THREE.MeshBasicMaterial({ map: texture })
  let last: { x: number; z: number } | null = null

  function label(slot: Slot) {
    let tag = made.get(slot.code)
    if (!tag) {
      tag = new THREE.Group()
      const code = sceneText(slot.code, { size: HEIGHT * 0.5, color: '#0f172a', font: 'mono', maxWidth: WIDTH * 0.88 })
      code.position.z = 0.001
      tag.add(new THREE.Mesh(plate, frame), code)
      const p = labelPoint(slot)
      tag.position.set(p.x, p.y, p.z)
      // fața plăcii (+z) spre culoar: fața raftului e spre -z în sistemul lui, rotit cu angle
      tag.rotation.y = slot.angle + Math.PI
      group.add(tag)
      made.set(slot.code, tag)
    }
    return tag
  }

  function forget(code: string) {
    const tag = made.get(code)
    if (!tag) return
    release(tag)
    made.delete(code)
  }

  /** Fără etichete (plimbarea s-a oprit, altă configurație). */
  function clear() {
    for (const code of [...made.keys()]) forget(code)
    last = null
  }

  return {
    group,
    /**
     * Arată etichetele din jurul omului (x, z în m); se recalculează doar când omul s-a mutat
     * destul. `visible`: stratul etichetelor e pornit.
     */
    update(slots: Slot[], x: number, z: number, visible = true) {
      group.visible = visible
      if (!visible) return
      if (last && Math.hypot(last.x - x, last.z - z) < 0.4) return
      last = { x, z }
      const near = nearbySlots(slots, x, z)
      const shown = new Set(near.map((slot) => slot.code))
      for (const slot of near) label(slot).visible = true
      for (const [code, label] of made) label.visible = shown.has(code)
      // cele departe se eliberează (păstrăm câteva, pentru întoarceri)
      if (made.size > KEEP) {
        for (const code of [...made.keys()].filter((code) => !shown.has(code)).slice(0, made.size - KEEP)) forget(code)
      }
    },
    clear,
    get count() {
      return made.size
    },
    dispose() {
      clear()
      plate.dispose()
      texture.dispose()
      frame.dispose()
      group.removeFromParent()
    },
  }
}
