import * as THREE from 'three'
import type { Kit } from '../core/kit.ts'
import { COLORS } from '../core/palette.ts'

// Cabina unui camion (generică, fără marcă): corpul, spoilerul, parbrizul, geamurile laterale, grila, farurile și
// bara. În sistemul ei: spatele la x = 0, botul spre +x (2,32 m), jos la y = 0, centrată pe z. O folosesc camionul de
// la rampă și tractorul semiremorcii din simulări (three/cargo).

export function createCab(kit: Kit) {
  const cab = new THREE.Group()
  const add = (mesh: THREE.Mesh, x: number, y: number, z = 0) => {
    mesh.position.set(x, y, z)
    cab.add(mesh)
  }
  const piece = (w: number, h: number, d: number, look: number | THREE.Material, options?: Parameters<Kit['mesh']>[2]) => kit.mesh(kit.box(w, h, d), look, options)
  const glass = kit.material(COLORS.glass, { roughness: 0.15, metalness: 0.2, surface: 'glass' })

  add(piece(2.25, 2.45, 2.66, COLORS.cabBlue, { surface: 'paint' }), 1.15, 1.25)
  add(piece(1.5, 0.45, 2.5, COLORS.cabBlue, { surface: 'paint' }), 0.8, 2.7)
  add(piece(0.06, 0.92, 2.34, glass), 2.29, 1.72)
  for (const z of [-1.34, 1.34]) add(piece(1.15, 0.85, 0.05, glass), 1.45, 1.72, z)
  add(piece(0.08, 0.72, 1.75, COLORS.cabTrim, { surface: 'plastic' }), 2.29, 0.72)
  for (const z of [-0.98, 0.98]) add(piece(0.08, 0.22, 0.38, COLORS.headlight), 2.29, 0.56, z)
  add(piece(0.32, 0.36, 2.74, COLORS.cabTrim, { surface: 'plastic' }), 2.25, 0.16)
  return cab
}
