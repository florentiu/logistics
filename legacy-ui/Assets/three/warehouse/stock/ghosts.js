import * as THREE from "three";

// Piese „în fundal”: aceleași obiecte, cu materiale-fantomă (aproape transparente, fără umbre), ca
// să nu încurce vederea a ceea ce e ales. Rafturile își împart materialele (kit.js), deci fantoma se
// face o dată pe material și se reface când materialul s-a schimbat (texturile pornite sau oprite);
// restore() pune materialele la loc, dispose() eliberează fantomele.

/**
 * @param {{ opacity?: number }} [options] cât se mai văd fețele (0…1); transparente, nu au nici contur
 */
export function createGhosts({ opacity = 0.09 } = {}) {
  const ghosts = new Map(); // material → fantoma lui
  const faded = new Set(); // obiectele estompate acum

  function ghostOf(material) {
    let ghost = ghosts.get(material);
    if (ghost?.userData.version === material.version) return ghost;
    if (ghost) ghost.copy(material);
    else ghosts.set(material, (ghost = material.clone()));
    // ce se amestecă deja cu ce e sub el (vopseaua de pe podea, core/kit.js) rămâne în ordinea lui
    ghost.transparent = material.blending === THREE.NormalBlending;
    ghost.opacity = (material.opacity ?? 1) * opacity;
    ghost.depthWrite = false;
    ghost.userData.version = material.version;
    return ghost;
  }

  return {
    /** Estompează tot ce e în grupurile date (ce era deja estompat rămâne). */
    fade(groups) {
      for (const group of groups) {
        group.traverse((object) => {
          if (!object.isMesh || faded.has(object)) return;
          faded.add(object);
          if (object.material.isTroikaTextMaterial) {
            // textul (core/text.js) are opacitatea lui; materialul lui nu se clonează (s-ar deriva de două ori)
            object.userData.solid = { fillOpacity: object.fillOpacity };
            object.fillOpacity = opacity;
            return;
          }
          object.userData.solid = { material: object.material, castShadow: object.castShadow };
          object.material = Array.isArray(object.material) ? object.material.map(ghostOf) : ghostOf(object.material);
          object.castShadow = false; // fără umbre: nu mai e în cale
        });
      }
    },
    /** Totul înapoi, cum era. */
    restore() {
      for (const object of faded) {
        const { material, castShadow, fillOpacity } = object.userData.solid;
        if (fillOpacity !== undefined) object.fillOpacity = fillOpacity;
        else Object.assign(object, { material, castShadow });
        delete object.userData.solid;
      }
      faded.clear();
    },
    get count() {
      return faded.size;
    },
    dispose() {
      this.restore();
      for (const ghost of ghosts.values()) ghost.dispose();
      ghosts.clear();
    },
  };
}
