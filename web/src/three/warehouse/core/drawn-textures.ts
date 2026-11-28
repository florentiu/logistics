import * as THREE from 'three'

// Texturile desenate în cod (nu fotografii): dispersorul lămpilor, eticheta de expediere de pe cutii și urmele de
// roți de pe culoare. Sunt la fel la fiecare desenare (fără întâmplare) și le face, la cerere, surfaces.ts, care le
// și eliberează.

type Rgb = readonly [number, number, number]

/** O textură RGBA cu mipmap-uri, din pixelii dați (rândul 0 e jos, ca v = 0). */
function dataTexture(data: Uint8Array, width: number, height: number) {
  const texture = new THREE.DataTexture(data, width, height)
  texture.colorSpace = THREE.SRGBColorSpace
  texture.generateMipmaps = true
  texture.minFilter = THREE.LinearMipmapLinearFilter
  texture.magFilter = THREE.LinearFilter
  texture.needsUpdate = true
  return texture
}

/**
 * Dispersorul lămpii LED: rămâne luminos, cu striații fine de-a lungul corpului. Lentila e GLOW_WHITE ori textura,
 * iar tone mapping-ul strânge albul: striațiile ies pe ecran cam 242–250.
 */
export function diffuserTexture() {
  const rows = 64
  const data = new Uint8Array(rows * 4)
  for (let y = 0; y < rows; y++) {
    const shade = 218 + Math.round(35 * Math.cos(((y + 0.5) * Math.PI) / 4))
    data.set([shade, shade + 1, shade + 2, 255], y * 4)
  }
  return dataTexture(data, 1, rows)
}

/** Numere „la întâmplare”, dar aceleași de fiecare dată (mulberry32). */
function sequence(seed: number) {
  return () => {
    seed = (seed + 0x6d2b79f5) | 0
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed)
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296
  }
}

const PAPER: Rgb = [250, 249, 244]
const INK: Rgb = [28, 28, 30]
const PRINT: Rgb = [112, 112, 116] // rândurile de text, de departe: gri

/**
 * Eticheta de expediere (hârtie termică), pe toată fața etichetei de pe cutie: sus, sub dunga în culoarea clasei (o
 * acoperă pe primele 3/11), rânduri de text; jos, codul de bare cu cifrele lui. Nu scrie nimic adevărat: de aproape
 * e o etichetă, nu o adresă.
 */
export function shippingLabelTexture() {
  const width = 192
  const height = 128
  const data = new Uint8Array(width * height * 4)
  const random = sequence(0x1abe1)
  const fill = (x0: number, y0: number, x1: number, y1: number, [r, g, b]: Rgb) => {
    for (let y = Math.max(0, Math.round(y0)); y < Math.min(height, Math.round(y1)); y++) {
      for (let x = Math.max(0, Math.round(x0)); x < Math.min(width, Math.round(x1)); x++) data.set([r, g, b, 255], (y * width + x) * 4)
    }
  }
  // de sus în jos (top = 0), ca pe hârtie; în textură rândul 0 e jos
  const band = (fromTop: number, toTop: number): [number, number] => [height * (1 - toTop), height * (1 - fromTop)]

  fill(0, 0, width, height, PAPER)

  // trei rânduri de text: cuvinte de lungimi diferite, aliniate la stânga
  const lines: [number, [number, number]][] = [
    [0, [0.33, 0.39]],
    [1, [0.43, 0.49]],
    [2, [0.53, 0.59]],
  ]
  for (const [line, [top, bottom]] of lines) {
    const [y0, y1] = band(top, bottom)
    let x = width * 0.07
    const end = width * (line === 0 ? 0.78 : 0.62)
    while (x < end) {
      const word = width * (0.04 + random() * 0.09)
      fill(x, y0, Math.min(end, x + word), y1, PRINT)
      x += word + width * 0.025
    }
  }

  // codul de bare: bare și goluri de 1–4 module, cu marginile libere
  const [barBottom, barTop] = band(0.64, 0.9)
  let x = width * 0.07
  let ink = true
  while (x < width * 0.93) {
    const module = 1 + Math.floor(random() * 4)
    if (ink) fill(x, barBottom, Math.min(width * 0.93, x + module), barTop, INK)
    x += module
    ink = !ink
  }
  const [digitsBottom, digitsTop] = band(0.92, 0.97)
  fill(width * 0.2, digitsBottom, width * 0.8, digitsTop, PRINT)

  return dataTexture(data, width, height)
}

const RUBBER: Rgb = [36, 34, 32]

/**
 * Urmele de roți ale stivuitoarelor pe un culoar folosit, dar îngrijit: dâre de cauciuc slabe și întrerupte, de-a
 * lungul texturii (u), cu marginile moi, în transparență (alfa) peste beton. Se repetă fără margini pe ambele axe
 * (undele au perioade întregi).
 */
export function tireMarksTexture() {
  const size = 256
  const random = sequence(0x71e5)
  const darkness = new Float32Array(size * size)
  for (let track = 0; track < 9; track++) {
    const center = random() * size
    const half = 4 + random() * 4 // px: jumătate din lățimea roții
    const strength = 0.12 + random() * 0.16
    const phase = random() * Math.PI * 2
    const waves = 1 + Math.floor(random() * 3)
    const drift = (random() - 0.5) * 8 // px: dâra șerpuiește puțin
    for (let x = 0; x < size; x++) {
      const t = (x / size) * Math.PI * 2
      const along = 0.5 + 0.5 * Math.sin(waves * t + phase) // întreruptă
      const middle = center + drift * Math.sin(t + phase)
      for (let dy = -Math.ceil(half) - 2; dy <= Math.ceil(half) + 2; dy++) {
        const y = (((Math.round(middle) + dy) % size) + size) % size
        const edge = Math.min(1, Math.max(0, 1 - (Math.abs(dy) - half) / 2))
        darkness[y * size + x] = Math.min(0.5, darkness[y * size + x]! + strength * along * edge)
      }
    }
  }
  const data = new Uint8Array(size * size * 4)
  for (let i = 0; i < darkness.length; i++) data.set([...RUBBER, Math.round(darkness[i]! * 255)], i * 4)
  return dataTexture(data, size, size)
}
