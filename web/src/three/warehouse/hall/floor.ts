import * as THREE from 'three'
import { FLOOR, bake, blendOver, owned, type Kit } from '../core/kit.ts'
import { floorLabel } from '../core/text.ts'
import { COLORS, GROUND_LINEAR, ZONE_STYLES } from '../core/palette.ts'
import { MM, type Bounds, type LayoutZone } from '../../../warehouse/layout.ts'

// Ce e pe jos: terenul din jurul halei (plin, cu umbrele; în configurație, caroiajul de 1 m) și
// zonele marcate pe podea (recepție, expediere, culoare, căi principale, stații de încărcare), fiecare cu
// numele ei. Toate se desenează în straturi, de jos în sus (FLOOR, core/kit.ts), nu după cei câțiva
// milimetri dintre ele.

const GROUND_VERTEX = /* glsl */ `
  varying vec2 vGround;

  void main() {
    vec4 world = modelMatrix * vec4(position, 1.0);
    vGround = world.xz;
    gl_Position = projectionMatrix * viewMatrix * world;
  }
`

const GROUND_FRAGMENT = /* glsl */ `
  uniform vec3 ground; // culoarea terenului (liniară: palette.ts), sau, cu GRID, fundalul
  uniform float cell; // m: latura unei celule a caroiajului
  uniform vec3 minor;
  uniform vec3 major; // la fiecare 10 celule
  uniform vec2 center; // m: mijlocul terenului
  uniform float reach; // m: de la mijloc până la margine
  varying vec2 vGround;

  // 1 pe o linie a caroiajului (în celule), 0 de la un pixel încolo; unde celulele ies mai mici de
  // câțiva pixeli (departe), liniile s-ar contopi în dungi, așa că se estompează
  float lineAt(vec2 cells) {
    vec2 pixel = fwidth(cells);
    vec2 away = abs(fract(cells - 0.5) - 0.5) / pixel;
    float line = 1.0 - min(min(away.x, away.y), 1.0);
    return line * (1.0 - smoothstep(0.12, 0.3, max(pixel.x, pixel.y)));
  }

  void main() {
    // spre margine, terenul se pierde în cer: nu se vede unde se termină (fără ceață peste hală)
    float edge = 1.0 - smoothstep(0.6, 1.0, length(vGround - center) / reach);
    #ifdef GRID
      vec2 cells = vGround / cell;
      float thick = lineAt(cells / 10.0);
      gl_FragColor = vec4(mix(minor, major, thick), max(lineAt(cells), thick) * edge);
    #else
      gl_FragColor = vec4(ground, edge);
    #endif
    #include <tonemapping_fragment>
    #include <colorspace_fragment>
  }
`

/**
 * Terenul, desenat pe placa video din coordonatele lumii: plin, în culoarea lui (COLORS.ground, puțin
 * mai închis decât cerul, ca să se vadă unde e jos), sau, cu grid, doar caroiajul de linii netezite
 * de un pixel, mai închise la fiecare 10 celule, estompate în depărtare. Spre margine se pierde în
 * fundal.
 */
function groundMaterial({ grid, cell, center, reach }: { grid: boolean; cell: number; center: THREE.Vector2; reach: number }) {
  return new THREE.ShaderMaterial({
    defines: grid ? { GRID: '' } : {},
    uniforms: {
      ground: { value: new THREE.Color().setRGB(...GROUND_LINEAR) },
      cell: { value: cell },
      minor: { value: new THREE.Color(COLORS.gridMinor) },
      major: { value: new THREE.Color(COLORS.gridMajor) },
      center: { value: center },
      reach: { value: reach },
    },
    vertexShader: GROUND_VERTEX,
    fragmentShader: GROUND_FRAGMENT,
    depthWrite: false,
  })
}

/**
 * Un plan al terenului, în stratul dat de pe jos (FLOOR.ground, FLOOR.shadow), sub placa halei: tras
 * înapoi (polygonOffset), ca placa să-l acopere oricât de departe ar fi camera, și amestecat cu ce e
 * sub el (blendOver: umbrele, marginea care se pierde în cer).
 */
function underFloor(geometry: THREE.BufferGeometry, material: THREE.Material, layer: number, center: THREE.Vector2) {
  material.polygonOffset = true
  material.polygonOffsetFactor = 1
  material.polygonOffsetUnits = 4
  const plane = owned(new THREE.Mesh(geometry, blendOver(material)))
  plane.rotation.x = -Math.PI / 2
  plane.position.set(center.x, 0, center.y)
  plane.renderOrder = layer
  return plane
}

/**
 * Terenul, cât să cuprindă hala de câteva ori: plin, în culoarea lui (sau, cu grid, în configurație,
 * unde se așază lucrurile pe hală, caroiajul), cu umbrele pe el. Fără textură: e doar locul halei.
 */
export function createGround(bounds: Bounds, { grid = false }: { grid?: boolean } = {}) {
  const group = new THREE.Group()
  const center = new THREE.Vector2((bounds.minX + bounds.maxX) / 2, (bounds.minZ + bounds.maxZ) / 2)
  const reach = Math.max(bounds.maxX - bounds.minX, bounds.maxZ - bounds.minZ)
  const size = Math.ceil((reach * 6) / 10) * 10
  const plane = new THREE.PlaneGeometry(size, size)

  const surface = groundMaterial({ grid, cell: reach > 120 ? 5 : 1, center, reach: size / 2 })
  const shadows = underFloor(plane.clone(), new THREE.ShadowMaterial({ opacity: 0.075 }), FLOOR.shadow, center)
  shadows.receiveShadow = true
  shadows.userData.edges = false // marginea lui, la orizont, nu e o muchie de contur (render/edges.ts)
  group.add(underFloor(plane, surface, FLOOR.ground, center), shadows)
  return group
}

/** Un dreptunghi vopsit pe podea (m), în stratul dat: x, z = mijlocul, w pe x, d pe z. */
function stripe(kit: Kit, group: THREE.Group, x: number, z: number, w: number, d: number, color: number, layer: number) {
  const mark = new THREE.Mesh(kit.floorPlane(w, d), kit.floorPaint(color))
  mark.position.set(x, 0.006, z)
  mark.renderOrder = layer
  group.add(mark)
}

/** Zonele unde circulă stivuitoarele: cu texturile, au urme de roți pe lungimea lor. */
const TRAFFIC = new Set(['aisle', 'highway'])

/** Cum arată o zonă (ZONE_STYLES): umplutura, marginile, linia din mijloc și plăcuța cu numele. */
type ZoneStyle = { fill: number | null; edge: number | null; edges: 'all' | 'long' | 'none'; dashed?: boolean; sign: readonly [string, string] }

/** Stilul zonei după felul ei (unul necunoscut, din altă versiune: cel al unei zone oarecare). */
const styleOf = (kind: string): ZoneStyle => (Object.hasOwn(ZONE_STYLES, kind) ? ZONE_STYLES[kind as keyof typeof ZONE_STYLES] : ZONE_STYLES.custom)

/**
 * Zonele de pe podea și numele lor. Cu texturile (setTextured), umplutura devine aproape
 * transparentă (se vede betonul) și pe culoare apar urmele de roți.
 */
export function createZones(kit: Kit, zones: LayoutZone[]) {
  const fills = new THREE.Group()
  const marks = new THREE.Group()
  const labels = new THREE.Group()
  labels.userData.live = true
  // urmele: nu se unesc (bake), ca fiecare să-și păstreze direcția (textura curge pe x-ul ei)
  const wear = new THREE.Group()
  wear.visible = false
  const rubber = kit.material(COLORS.floor, { surface: 'tireMarks', onFloor: true, roughness: 0.95, metalness: 0 })

  for (const zone of zones) {
    const style = styleOf(zone.kind)
    const w = zone.length * MM
    const d = zone.width * MM
    const cx = zone.x * MM + w / 2
    const cz = zone.z * MM + d / 2
    const along = w >= d // culoarele au marginile pe laturile lungi

    if (style.fill !== null) stripe(kit, fills, cx, cz, w, d, style.fill, FLOOR.fill)
    if (TRAFFIC.has(zone.kind)) {
      const tracks = new THREE.Mesh(kit.floorPlane(Math.max(w, d), Math.min(w, d)), rubber)
      tracks.position.set(cx, 0.006, cz)
      tracks.rotation.y = along ? 0 : Math.PI / 2
      tracks.renderOrder = FLOOR.wear
      tracks.receiveShadow = true
      wear.add(tracks)
    }
    if (style.edge !== null) {
      const thick = style.edges === 'long' ? (style.dashed ? 0.1 : 0.07) : 0.08
      const sides = style.edges === 'long' ? (along ? ['north', 'south'] : ['west', 'east']) : ['north', 'south', 'west', 'east']
      for (const side of sides) {
        if (side === 'north') stripe(kit, marks, cx, cz - d / 2, w, thick, style.edge, FLOOR.mark)
        if (side === 'south') stripe(kit, marks, cx, cz + d / 2, w, thick, style.edge, FLOOR.mark)
        if (side === 'west') stripe(kit, marks, cx - w / 2, cz, thick, d, style.edge, FLOOR.mark)
        if (side === 'east') stripe(kit, marks, cx + w / 2, cz, thick, d, style.edge, FLOOR.mark)
      }
      if (style.dashed) {
        // linia întreruptă din mijlocul căii: 0,8 m plin, 0,8 m liber
        const length = along ? w : d
        for (let t = -length / 2 + 0.4; t <= length / 2 - 0.4; t += 1.6) {
          if (along) stripe(kit, marks, cx + t, cz, 0.8, 0.06, style.edge, FLOOR.mark)
          else stripe(kit, marks, cx, cz + t, 0.06, 0.8, style.edge, FLOOR.mark)
        }
      }
    }

    if (zone.name) {
      const [background, color] = style.sign
      labels.add(
        floorLabel(kit, zone.name, {
          x: zone.label ? zone.label.x * MM : cx,
          z: zone.label ? zone.label.z * MM : cz,
          height: Math.min(1.1, Math.max(0.6, Math.min(w, d) * 0.4)),
          maxWidth: zone.label ? Infinity : w * 0.9,
          background,
          color,
        }),
      )
    }
  }

  const group = new THREE.Group()
  group.add(bake(fills), wear, bake(marks), labels)
  const painted = (fills.children as THREE.Mesh<THREE.BufferGeometry, THREE.MeshBasicMaterial>[]).map((mesh) => ({
    mesh,
    overview: mesh.material,
    translucent: kit.floorPaint(mesh.material.color.getHex(), { opacity: 0.22 }),
  }))
  return {
    group,
    labels,
    setTextured(on: boolean) {
      for (const { mesh, overview, translucent } of painted) mesh.material = on ? translucent : overview
      wear.visible = on
    },
  }
}
