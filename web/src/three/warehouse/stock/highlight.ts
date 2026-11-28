import * as THREE from 'three'
import { loadPieces, type Slot } from '../../../warehouse/layout.ts'
import { filled } from './stock.ts'
import { redraw } from '../../redraw.ts'

// Marfa unei locații scoasă în evidență: un strat colorat, puțin mai mare decât cutiile (cu paleții
// lor), și (dacă se cere) conturul lor. La hover, un albastru deschis, cu contur; la locația aleasă,
// doar un albastru care pulsează de PULSES ori când e aleasă, apoi stă (scena nu se mai desenează
// pentru el). Pe o locație goală nu e marfă: acolo rămâne conturul locației (view.ts).

const unit = new THREE.BoxGeometry(1, 1, 1)
const unitEdges = new THREE.EdgesGeometry(unit, 15)
const PAD = 0.05 // m peste cutie, pe fiecare latură
const PULSE = 1.6 // s
const PULSES = 2 // de câte ori pulsează o locație aleasă, până stă
const _matrix = new THREE.Matrix4()
const _place = new THREE.Matrix4()
const _piece = new THREE.Matrix4()
const _up = new THREE.Vector3(0, 1, 0)
const _v = new THREE.Vector3()

/**
 * Cutiile dintr-o locație, cum se văd în stoc (după ocupare, cu paleții lor), în sistemul locației (m; y = mijlocul
 * cutiei, de la grindă în sus).
 */
export function goodsBoxes(slot: Pick<Slot, 'type' | 'width' | 'depth' | 'clearance'>, fill: number | null = null) {
  return filled(loadPieces(slot), fill).map((piece) => {
    const top = piece.y + piece.h
    return { x: piece.x, y: top / 2, z: piece.z, w: Math.max(piece.w, piece.pallet?.w ?? 0), h: top, d: Math.max(piece.d, piece.pallet?.d ?? 0) }
  })
}

const _inverse = new THREE.Matrix4()
const _ray = new THREE.Ray()
const _box = new THREE.Box3()
const _hit = new THREE.Vector3()

/**
 * Unde lovește raza (în lume) marfa locației, cum se vede în stoc (după ocupare), în m de la
 * originea razei; null dacă n-o atinge. Locația e doar rotită și mutată, deci distanța e aceeași.
 */
export function goodsOnRay(slot: Slot, fill: number | null, ray: THREE.Ray) {
  _inverse.makeRotationAxis(_up, slot.angle).setPosition(slot.x, slot.y, slot.z).invert()
  _ray.copy(ray).applyMatrix4(_inverse)
  let nearest: number | null = null
  for (const { x, y, z, w, h, d } of goodsBoxes(slot, fill)) {
    _box.min.set(x - w / 2, y - h / 2, z - d / 2)
    _box.max.set(x + w / 2, y + h / 2, z + d / 2)
    if (!_ray.intersectBox(_box, _hit)) continue
    const distance = _hit.distanceTo(_ray.origin)
    if (nearest === null || distance < nearest) nearest = distance
  }
  return nearest
}

/**
 * Culoarea, cât de acoperitor e stratul, cât pulsează (0: deloc), dacă are contur și dacă acesta se vede prin
 * rafturi (xray).
 */
export type HighlightStyle = { color: number; opacity?: number; pulse?: number; edges?: boolean; xray?: boolean }

export function createGoodsHighlight({ color, opacity = 0.3, pulse = 0, edges = true, xray = false }: HighlightStyle) {
  const group = new THREE.Group()
  group.visible = false
  const shellMaterial = new THREE.MeshBasicMaterial({ color, transparent: true, opacity, depthWrite: false })
  const lineMaterial = new THREE.LineBasicMaterial({ color, depthTest: !xray })
  let shell: THREE.InstancedMesh | null = null
  let lines: THREE.LineSegments | null = null
  let time = 0
  // cât de acoperitor e stratul la momentul dat al pulsului (fără puls: cât a fost cerut)
  const glowAt = (t: number) => opacity + pulse * (0.5 + 0.5 * Math.sin((t / PULSE) * Math.PI * 2))
  shellMaterial.opacity = glowAt(0)
  let shown: string | null = null // codul locației și ocuparea, ca să nu se refacă la fiecare mișcare a mouse-ului

  function clear() {
    shell?.removeFromParent()
    shell?.dispose()
    lines?.removeFromParent()
    lines?.geometry.dispose()
    shell = null
    lines = null
  }

  return {
    group,
    /** Marfa locației (cu ocuparea ei: 1 = plină; null: plină). */
    show(slot: Slot, fill: number | null = null) {
      const key = `${slot.code}:${fill}`
      if (!group.visible || shown !== key) {
        time = 0 // aleasă acum: pulsează de la început
        shellMaterial.opacity = glowAt(0)
      }
      group.visible = true
      if (shown === key) return
      shown = key
      clear()
      const boxes = goodsBoxes(slot, fill)
      _place.makeRotationAxis(_up, slot.angle).setPosition(slot.x, slot.y, slot.z)
      const matrices = boxes.map((b) =>
        _matrix
          .multiplyMatrices(_place, _piece.makeTranslation(b.x, b.y, b.z))
          .multiply(new THREE.Matrix4().makeScale(b.w + PAD * 2, b.h + PAD, b.d + PAD * 2))
          .clone(),
      )

      const layer = new THREE.InstancedMesh(unit, shellMaterial, boxes.length)
      matrices.forEach((m, i) => layer.setMatrixAt(i, m))
      layer.renderOrder = 9
      layer.computeBoundingSphere()
      group.add(layer)
      shell = layer
      if (!edges) return

      const source = unitEdges.attributes.position
      const positions = new Float32Array(matrices.length * source.count * 3)
      let offset = 0
      for (const m of matrices) {
        for (let i = 0; i < source.count; i++) {
          _v.fromBufferAttribute(source, i).applyMatrix4(m)
          positions[offset++] = _v.x
          positions[offset++] = _v.y
          positions[offset++] = _v.z
        }
      }
      const geometry = new THREE.BufferGeometry()
      geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3))
      lines = new THREE.LineSegments(geometry, lineMaterial)
      lines.renderOrder = 10
      group.add(lines)
    },
    hide() {
      group.visible = false
    },
    get visible() {
      return group.visible
    },
    /** Pulsul (la fiecare cadru), cât ține; se oprește unde a pornit. */
    update(dt: number) {
      if (!pulse || !group.visible || time >= PULSES * PULSE) return
      time = Math.min(PULSES * PULSE, time + dt)
      shellMaterial.opacity = glowAt(time)
      redraw(group)
    },
    dispose() {
      clear()
      group.removeFromParent()
      shellMaterial.dispose()
      lineMaterial.dispose()
    },
  }
}
