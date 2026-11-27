import * as THREE from "three";
import { RoomEnvironment } from "three/addons/environments/RoomEnvironment.js";

// Mediul pe care îl reflectă suprafețele, pentru stratul „Texturi”: o încăpere generată de three.js
// (RoomEnvironment: pereți gri și surse de lumină pe tavan, ca o hală), filtrată o dată (PMREM), la
// prima pornire a stratului. Vopseaua lucioasă, aluminiul și tabla striată o reflectă, iar ea e și
// lumina difuză a scenei, în locul cerului (HemisphereLight). Fără fișiere descărcate.

/** @param {THREE.WebGLRenderer} renderer */
export function createEnvironment(renderer) {
  let texture = null;

  return {
    /** Harta mediului (se face la primul apel). */
    get texture() {
      if (!texture) {
        const pmrem = new THREE.PMREMGenerator(renderer);
        const room = new RoomEnvironment();
        texture = pmrem.fromScene(room, 0.04).texture;
        room.dispose();
        pmrem.dispose();
      }
      return texture;
    },
    dispose() {
      texture?.dispose();
      texture = null;
    },
  };
}
