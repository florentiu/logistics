import * as THREE from "three";

export function setMap(material, slot, map) {
  if (material[slot] === map) return;
  material[slot] = map;
  material.needsUpdate = true;
}

/** O textură încărcată la cerere și partajată între materialele scenei. */
export function textureSwitch(loader, url, anisotropy, slot, materials, onApply) {
  let texture = null;
  let loaded = false;
  let enabled = false;

  function update() {
    const map = enabled && loaded ? texture : null;
    for (const material of materials) setMap(material, slot, map);
    onApply?.(map);
  }

  function set(on) {
    enabled = on;
    if (on && !texture) {
      texture = loader.load(url, (map) => {
        if (map !== texture) return;
        loaded = true;
        update();
      });
      texture.colorSpace = slot === "map" ? THREE.SRGBColorSpace : THREE.NoColorSpace;
      texture.wrapS = texture.wrapT = THREE.RepeatWrapping;
      texture.anisotropy = anisotropy;
    }
    update();
  }

  return {
    set,
    dispose() {
      set(false);
      texture?.dispose();
      texture = null;
    },
  };
}
