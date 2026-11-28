import * as THREE from 'three'
import type { OrbitControls } from 'three/addons/controls/OrbitControls.js'

// Camera pentru un vehicul sau un container, de-a lungul axei x: încadrat tot, privit din direcția dată, cu
// zoomul și rotirea ținute în jurul lui (nu sub sol).

/** Ce se încadrează: de la `rear` la `front` pe x, centrat pe z, de la sol la `height` (m). */
export type Framed = { front: number; rear: number; width: number; height: number }

/** Încadrează obiectul privit din direcția dată (un vector unitar). */
export function frame(camera: THREE.PerspectiveCamera, controls: OrbitControls, { front, rear, width, height }: Framed, direction: THREE.Vector3) {
  const length = front - rear
  const target = new THREE.Vector3((front + rear) / 2, height / 2, 0)
  const radius = Math.hypot(length / 2, width / 2, height / 2)
  const vFov = THREE.MathUtils.degToRad(camera.fov)
  const hFov = 2 * Math.atan(Math.tan(vFov / 2) * camera.aspect)
  const distance = (radius / Math.sin(Math.min(vFov, hFov) / 2)) * 0.92
  controls.target.copy(target)
  camera.position.copy(target).addScaledVector(direction, distance)
  controls.minDistance = Math.max(1.5, radius * 0.6)
  controls.maxDistance = distance * 2.5
  controls.maxPolarAngle = Math.PI / 2 - 0.05
  controls.update()
}

/** Apropie (factor sub 1) sau depărtează camera, în limitele controalelor. */
export function zoom(camera: THREE.PerspectiveCamera, controls: OrbitControls, factor: number) {
  const offset = camera.position.clone().sub(controls.target)
  const distance = THREE.MathUtils.clamp(offset.length() * factor, controls.minDistance, controls.maxDistance)
  camera.position.copy(controls.target).add(offset.setLength(distance))
  controls.update()
}
