import * as THREE from "three";

// Camera pentru un vehicul sau un container, de-a lungul axei x: încadrat tot, privit din direcția
// dată, cu zoomul și rotirea ținute în jurul lui (nu sub sol).

/**
 * Încadrează obiectul (de la `rear` la `front` pe x, centrat pe z, de la sol la `height`) privit
 * din direcția dată (un vector unitar).
 */
export function frame(camera, controls, { front, rear, width, height }, direction) {
  const length = front - rear;
  const target = new THREE.Vector3((front + rear) / 2, height / 2, 0);
  const radius = Math.hypot(length / 2, width / 2, height / 2);
  const vFov = THREE.MathUtils.degToRad(camera.fov);
  const hFov = 2 * Math.atan(Math.tan(vFov / 2) * camera.aspect);
  const distance = (radius / Math.sin(Math.min(vFov, hFov) / 2)) * 0.92;
  controls.target.copy(target);
  camera.position.copy(target).addScaledVector(direction, distance);
  controls.minDistance = Math.max(1.5, radius * 0.6);
  controls.maxDistance = distance * 2.5;
  controls.maxPolarAngle = Math.PI / 2 - 0.05;
  controls.update();
}

/** Apropie (factor sub 1) sau depărtează camera, în limitele controalelor. */
export function zoom(camera, controls, factor) {
  const offset = camera.position.clone().sub(controls.target);
  const distance = THREE.MathUtils.clamp(offset.length() * factor, controls.minDistance, controls.maxDistance);
  camera.position.copy(controls.target).add(offset.setLength(distance));
  controls.update();
}
