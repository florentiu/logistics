// Piese „în fundal”: aceleași obiecte, cu materiale-fantomă (aproape transparente, fără umbre), ca
// să nu încurce vederea a ceea ce e ales. Rafturile își împart materialele (kit.js), deci fantoma se
// face o dată pe material; restore() pune materialele la loc, dispose() eliberează fantomele.

/**
 * @param {{ opacity?: number, lines?: number }} [options] cât se mai văd fețele și liniile (0…1)
 */
export function createGhosts({ opacity = 0.09, lines = 0.12 } = {}) {
  const ghosts = new Map(); // material → fantoma lui
  const faded = new Set(); // obiectele estompate acum

  function ghostOf(material) {
    let ghost = ghosts.get(material);
    if (!ghost) {
      ghost = material.clone();
      ghost.transparent = true;
      ghost.opacity = (material.opacity ?? 1) * (material.isLineBasicMaterial ? lines : opacity);
      ghost.depthWrite = false;
      ghosts.set(material, ghost);
    }
    return ghost;
  }

  return {
    /** Estompează tot ce e în grupurile date (ce era deja estompat rămâne). */
    fade(groups) {
      for (const group of groups) {
        group.traverse((object) => {
          if (!(object.isMesh || object.isLine) || faded.has(object)) return;
          object.userData.solid = { material: object.material, castShadow: object.castShadow };
          object.material = Array.isArray(object.material) ? object.material.map(ghostOf) : ghostOf(object.material);
          object.castShadow = false; // fără umbre: nu mai e în cale
          faded.add(object);
        });
      }
    },
    /** Totul înapoi, cum era. */
    restore() {
      for (const object of faded) {
        object.material = object.userData.solid.material;
        object.castShadow = object.userData.solid.castShadow;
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
