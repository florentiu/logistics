import * as THREE from "three";
import { bake, owned } from "../core/kit.js";
import { floorLabel } from "../core/text.js";
import { COLORS, ZONE_STYLES } from "../core/palette.js";
import { MM } from "../../../warehouse/layout.js";

// Ce e pe jos: terenul din jurul halei (umbrele și caroiajul de 1 m) și zonele marcate pe podea
// (recepție, expediere, culoare, căi principale, stații de încărcare), fiecare cu numele ei.

// Concrete 042 A de la ambientCG, CC0 1.0 — https://ambientcg.com/a/Concrete042A
const CONCRETE_TILE = 4; // m, aceeași scară a texturii pentru orice hală
const CONCRETE_MAPS = [
  ["map", new URL("../textures/concrete-color.webp", import.meta.url).href, THREE.SRGBColorSpace],
  ["normalMap", new URL("../textures/concrete-normal.webp", import.meta.url).href, THREE.NoColorSpace],
  ["roughnessMap", new URL("../textures/concrete-roughness.webp", import.meta.url).href, THREE.NoColorSpace],
];

/** Finisajul turnat al plăcii; se încarcă la activarea texturilor și rămâne în scena curentă. */
export function createConcreteFinish(anisotropy) {
  const material = new THREE.MeshStandardMaterial({
    color: 0xa9a7a3,
    roughness: 0.86,
    normalScale: new THREE.Vector2(0.24, 0.24),
  });
  const loader = new THREE.TextureLoader();
  let disposed = false;
  const textures = CONCRETE_MAPS.map(([slot, url, colorSpace]) => {
    const texture = loader.load(url, (loaded) => {
      if (disposed) return;
      if (slot === "map") material.color.set(0xffffff);
      material[slot] = loaded;
      material.needsUpdate = true;
    });
    texture.colorSpace = colorSpace;
    texture.wrapS = texture.wrapT = THREE.RepeatWrapping;
    texture.anisotropy = anisotropy;
    return texture;
  });

  return {
    forBuilding({ length, width }) {
      for (const texture of textures) texture.repeat.set(length * MM / CONCRETE_TILE, width * MM / CONCRETE_TILE);
      return material;
    },
    dispose() {
      disposed = true;
      for (const texture of textures) texture.dispose();
      material.dispose();
    },
  };
}

const GRID_VERTEX = /* glsl */ `
  #include <fog_pars_vertex>
  varying vec2 vGround;

  void main() {
    vec4 world = modelMatrix * vec4(position, 1.0);
    vGround = world.xz;
    vec4 mvPosition = viewMatrix * world;
    gl_Position = projectionMatrix * mvPosition;
    #include <fog_vertex>
  }
`;

const GRID_FRAGMENT = /* glsl */ `
  uniform float cell; // m: latura unei celule
  uniform vec3 minor;
  uniform vec3 major; // la fiecare 10 celule
  varying vec2 vGround;
  #include <fog_pars_fragment>

  // 1 pe o linie a caroiajului (în celule), 0 de la un pixel încolo; unde celulele ies mai mici de
  // câțiva pixeli (departe), liniile s-ar contopi în dungi, așa că se estompează
  float lineAt(vec2 cells) {
    vec2 pixel = fwidth(cells);
    vec2 away = abs(fract(cells - 0.5) - 0.5) / pixel;
    float line = 1.0 - min(min(away.x, away.y), 1.0);
    return line * (1.0 - smoothstep(0.12, 0.3, max(pixel.x, pixel.y)));
  }

  void main() {
    vec2 cells = vGround / cell;
    float thin = lineAt(cells);
    float thick = lineAt(cells / 10.0);
    gl_FragColor = vec4(mix(minor, major, thick), max(thin, thick));
    #include <tonemapping_fragment>
    #include <colorspace_fragment>
    #include <fog_fragment>
  }
`;

/**
 * Caroiajul terenului, desenat pe placa video din coordonatele lumii: linii netezite de un pixel,
 * mai închise la fiecare 10 celule, estompate în depărtare și în ceață.
 */
function gridMaterial(cell) {
  return new THREE.ShaderMaterial({
    uniforms: THREE.UniformsUtils.merge([THREE.UniformsLib.fog, {
      cell: { value: cell },
      minor: { value: new THREE.Color(COLORS.gridMinor) },
      major: { value: new THREE.Color(COLORS.gridMajor) },
    }]),
    vertexShader: GRID_VERTEX,
    fragmentShader: GRID_FRAGMENT,
    transparent: true,
    depthWrite: false,
    fog: true,
  });
}

/** Terenul: un plan care primește doar umbre și caroiajul, cât să cuprindă hala de câteva ori. */
export function createGround(bounds) {
  const group = new THREE.Group();
  const cx = (bounds.minX + bounds.maxX) / 2;
  const cz = (bounds.minZ + bounds.maxZ) / 2;
  const reach = Math.max(bounds.maxX - bounds.minX, bounds.maxZ - bounds.minZ);

  const size = Math.ceil((reach * 4) / 10) * 10;
  const shadows = owned(new THREE.Mesh(new THREE.PlaneGeometry(size * 1.6, size * 1.6), new THREE.ShadowMaterial({ opacity: 0.075 })));
  shadows.rotation.x = -Math.PI / 2;
  shadows.position.set(cx, 0, cz);
  shadows.receiveShadow = true;

  const grid = owned(new THREE.Mesh(new THREE.PlaneGeometry(size, size), gridMaterial(reach > 120 ? 5 : 1)));
  grid.rotation.x = -Math.PI / 2;
  grid.position.set(cx, 0.002, cz);

  group.add(shadows, grid);
  return group;
}

/** Un dreptunghi culcat pe podea (m): x, z = mijlocul, w pe x, d pe z. */
function stripe(kit, group, x, z, w, d, color, y) {
  const mark = new THREE.Mesh(kit.floorPlane(w, d), kit.flat(color));
  mark.position.set(x, y, z);
  group.add(mark);
}

/** Zonele de pe podea și numele lor. */
export function createZones(kit, zones) {
  const fills = new THREE.Group();
  const marks = new THREE.Group();
  const labels = new THREE.Group();
  labels.userData.live = true;

  for (const zone of zones) {
    const style = ZONE_STYLES[zone.kind] ?? ZONE_STYLES.custom;
    const w = zone.length * MM;
    const d = zone.width * MM;
    const cx = zone.x * MM + w / 2;
    const cz = zone.z * MM + d / 2;
    const along = w >= d; // culoarele au marginile pe laturile lungi

    if (style.fill !== null) stripe(kit, fills, cx, cz, w, d, style.fill, 0.006);
    if (style.edge !== null) {
      const thick = style.edges === "long" ? (style.dashed ? 0.1 : 0.07) : 0.08;
      const sides = style.edges === "long"
        ? (along ? ["north", "south"] : ["west", "east"])
        : ["north", "south", "west", "east"];
      for (const side of sides) {
        if (side === "north") stripe(kit, marks, cx, cz - d / 2, w, thick, style.edge, 0.009);
        if (side === "south") stripe(kit, marks, cx, cz + d / 2, w, thick, style.edge, 0.009);
        if (side === "west") stripe(kit, marks, cx - w / 2, cz, thick, d, style.edge, 0.009);
        if (side === "east") stripe(kit, marks, cx + w / 2, cz, thick, d, style.edge, 0.009);
      }
      if (style.dashed) {
        // linia întreruptă din mijlocul căii: 0,8 m plin, 0,8 m liber
        const length = along ? w : d;
        for (let t = -length / 2 + 0.4; t <= length / 2 - 0.4; t += 1.6) {
          if (along) stripe(kit, marks, cx + t, cz, 0.8, 0.06, style.edge, 0.008);
          else stripe(kit, marks, cx, cz + t, 0.06, 0.8, style.edge, 0.008);
        }
      }
    }

    if (zone.name) {
      const [background, color] = style.sign;
      labels.add(floorLabel(kit, zone.name, {
        x: zone.label ? zone.label.x * MM : cx,
        z: zone.label ? zone.label.z * MM : cz,
        height: Math.min(1.1, Math.max(0.6, Math.min(w, d) * 0.4)),
        maxWidth: zone.label ? Infinity : w * 0.9,
        background,
        color,
      }));
    }
  }

  const group = new THREE.Group();
  group.add(bake(fills), bake(marks), labels);
  const painted = fills.children.map((mesh) => ({
    mesh,
    overview: mesh.material,
    translucent: kit.flat(mesh.material.color.getHex(), { transparent: true, opacity: 0.22 }),
  }));
  return {
    group,
    labels,
    setTranslucent(on) {
      for (const { mesh, overview, translucent } of painted) mesh.material = on ? translucent : overview;
    },
  };
}
