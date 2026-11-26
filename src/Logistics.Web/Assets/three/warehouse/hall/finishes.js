import * as THREE from "three";
import { COLORS, GLOW_WHITE } from "../core/palette.js";
import { setMap, textureSwitch } from "../core/texture-switch.js";

// Box Profile Metal Sheet, Poly Haven (CC0): https://polyhaven.com/a/box_profile_metal_sheet
const PROFILE_NORMAL = new URL("../textures/wall-panel-normal.webp", import.meta.url).href;
const PROFILE_AO = new URL("../textures/ceiling-ao.webp", import.meta.url).href;
// Painted Metal 004 și Metal 050 B, ambientCG (CC0).
const PAINT_NORMAL = new URL("../textures/column-normal.webp", import.meta.url).href;
const ALUMINIUM_NORMAL = new URL("../textures/lamp-housing-normal.webp", import.meta.url).href;

export const PROFILE_TILE = 2; // m pe latură, conform materialului

/**
 * Dispersorul rămâne luminos, cu striații fine de-a lungul corpului LED. Lentila e GLOW_WHITE ori
 * textura, iar tone mapping-ul strânge albul: striațiile de aici ies pe ecran cam 242–250.
 */
function createDiffuserTexture() {
  const rows = 64;
  const data = new Uint8Array(rows * 4);
  for (let y = 0; y < rows; y++) {
    const shade = 218 + Math.round(35 * Math.cos((y + 0.5) * Math.PI / 4));
    data.set([shade, shade + 1, shade + 2, 255], y * 4);
  }
  const texture = new THREE.DataTexture(data, 1, rows);
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.generateMipmaps = true;
  texture.minFilter = THREE.LinearMipmapLinearFilter;
  texture.magFilter = THREE.LinearFilter;
  texture.needsUpdate = true;
  return texture;
}

/** Materiale refolosite la refacerea scenei, cu texturile încărcate la cerere. */
export function createHallFinishes(anisotropy) {
  const outlined = { polygonOffset: true, polygonOffsetFactor: 1, polygonOffsetUnits: 1 };
  const materials = {
    wall: new THREE.MeshStandardMaterial({ color: COLORS.wallPanel, roughness: 0.68, metalness: 0.08, normalScale: new THREE.Vector2(0.55, 0.55) }),
    ceiling: new THREE.MeshStandardMaterial({ color: COLORS.roofPanel, roughness: 0.95, metalness: 0.06, normalScale: new THREE.Vector2(0.8, 0.8), aoMapIntensity: 0.7, ...outlined }),
    column: new THREE.MeshStandardMaterial({ color: COLORS.hallSteel, roughness: 0.85, metalness: 0.06, normalScale: new THREE.Vector2(0.5, 0.5), ...outlined }),
    lampBody: new THREE.MeshStandardMaterial({ color: COLORS.lampBody, roughness: 0.85, metalness: 0.06, normalScale: new THREE.Vector2(0.65, 0.65), ...outlined }),
    lampLens: new THREE.MeshBasicMaterial({ color: new THREE.Color().setScalar(GLOW_WHITE) }),
  };

  const loader = new THREE.TextureLoader();
  const columns = textureSwitch(loader, PAINT_NORMAL, anisotropy, "normalMap", [materials.column]);
  const interior = [
    textureSwitch(loader, PROFILE_NORMAL, anisotropy, "normalMap", [materials.wall, materials.ceiling]),
    textureSwitch(loader, PROFILE_AO, anisotropy, "aoMap", [materials.ceiling]),
    textureSwitch(loader, ALUMINIUM_NORMAL, anisotropy, "normalMap", [materials.lampBody]),
  ];
  let diffuser = null;

  return {
    materials,
    setTextured(on, indoors) {
      columns.set(on);
      const inside = on && indoors;
      for (const finish of interior) finish.set(inside);
      materials.lampBody.color.setHex(inside ? 0x929ba6 : COLORS.lampBody);
      if (inside) diffuser ??= createDiffuserTexture();
      setMap(materials.lampLens, "map", inside ? diffuser : null);
    },
    dispose() {
      columns.dispose();
      for (const finish of interior) finish.dispose();
      setMap(materials.lampLens, "map", null);
      diffuser?.dispose();
      for (const material of Object.values(materials)) material.dispose();
    },
  };
}

/** Proiecție UV în metri: pereți și stâlpi pe verticală, tavan pe planul x/z. */
export function mapBoxUv(geometry, tile) {
  const { position, normal, uv } = geometry.attributes;
  for (let i = 0; i < position.count; i++) {
    const z = position.getZ(i);
    const across = normal.getX(i) !== 0 ? z : position.getX(i);
    const up = normal.getY(i) !== 0 ? z : position.getY(i);
    uv.setXY(i, across / tile, up / tile);
  }
  uv.needsUpdate = true;
}
