import * as THREE from 'three'

// Tabla ondulată a containerelor uscate, cu profilul trapezoidal tipic din fișele constructorilor (doar desenul:
// calculele folosesc interiorul): pe laterale, pasul de 278 mm, adâncimea de 36 mm, fața de afară de 72 mm, cea
// dinăuntru de 70 mm și pantele de câte 68 mm; pe capăt și pe uși, ondule mai adânci (45,6 mm), cu fețele de 110 și
// 104 mm și pantele de 18 mm.

/** Profilul ondulelor (m): fața dinăuntru, panta, fața de afară și adâncimea. */
export type Profile = { inner: number; slope: number; outer: number; depth: number }

export const SIDE: Profile = { inner: 0.07, slope: 0.068, outer: 0.072, depth: 0.036 }
export const END: Profile = { inner: 0.104, slope: 0.018, outer: 0.11, depth: 0.0456 }
const SHEET = 0.002 // grosimea tablei

/** Linia profilului pe lungimea dată (m): punctele [x, adâncime], de la fața dinăuntru (0), tăiată exact la capăt. */
export function profileLine(length: number, { inner, slope, outer, depth }: Profile): [number, number][] {
  const pitch = inner + 2 * slope + outer
  const wave: [number, number][] = [
    [0, 0],
    [inner, 0],
    [inner + slope, depth],
    [inner + slope + outer, depth],
    [pitch, 0],
  ]
  const points: [number, number][] = [[0, 0]]
  for (let start = 0; start < length; start += pitch) {
    for (let i = 1; i < wave.length; i++) {
      const [x0, d0] = wave[i - 1]!
      const [x1, d1] = wave[i]!
      if (start + x1 >= length) {
        // ultima undă, tăiată: adâncimea la capăt, pe panta pe care e
        const t = (length - start - x0) / (x1 - x0)
        points.push([length, d0 + (d1 - d0) * t])
        return points
      }
      points.push([start + x1, d1])
    }
  }
  return points
}

/** Un perete ondulat lung de `length` (pe x, de la 0) și înalt de `height` (pe y, de la 0), cu fața dinăuntru pe z = 0 și ondulele spre +z. */
export function corrugatedWall(length: number, height: number, profile: Profile) {
  const line = profileLine(length, profile)
  // în planul formei: x pe lungime, y = -adâncimea (după rotire, adâncimea iese pe +z)
  const shape = new THREE.Shape(line.map(([x, d]) => new THREE.Vector2(x, -d)))
  for (const [x, d] of [...line].reverse()) shape.lineTo(x, -d - SHEET)
  const geometry = new THREE.ExtrudeGeometry(shape, { depth: height, bevelEnabled: false })
  geometry.rotateX(-Math.PI / 2) // extrudarea (z) devine înălțimea (y)
  return geometry
}
