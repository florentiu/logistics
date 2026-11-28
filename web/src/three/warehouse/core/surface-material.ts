import * as THREE from 'three'

// Materialul unei suprafețe reale (stratul „Texturi”, surfaces.ts): coordonatele texturii se calculează pe placa
// video din poziția vârfului, în metri, pe fața piesei. Așa, aceeași textură are aceeași mărime pe orice piesă (o
// grindă de 2,7 m și un montant de 6 m, o cutie mare și un colet), fără să se întindă, iar piesele unite (bake)
// și cele desenate cu instanțe (stocul) nu au nevoie de coordonate proprii. Pe instanțe, fiecare piesă primește
// altă porțiune a texturii: sute de cutii sau paleți nu arată identic.
//
// Proiecția, după fața piesei (normala ei): fețele de sus și de jos iau x și z, cele verticale iau orizontala lor
// și înălțimea (u de-a lungul feței, v în sus). Cu „grain”, pe piesele desenate cu instanțe, fibra texturii
// (verticala ei, v) merge pe latura lungă a fiecărei fețe: lemnul unei scânduri curge pe lungimea ei, oricum ar fi
// așezată. Toate hărțile (culoarea, relieful, rugozitatea…) iau aceste coordonate, înmulțite cu repetiția
// texturii (1 / câți metri acoperă).
//
// E singurul loc care schimbă un shader al three.js: bucata uv_vertex trebuie să existe (o verifică testele, la o
// versiune nouă de three.js).

/** Cum se așază textura: după fețele piesei, sau cu fibra pe latura lungă (pe instanțe). */
export type Projection = 'planar' | 'grain'

const PROJECTIONS = new Set<string>(['planar', 'grain'])
const UV_CHUNK = '#include <uv_vertex>'

const PROJECT = /* glsl */ `
  vec2 surfaceUv;
  {
    #ifdef USE_INSTANCING
      // piesa e un cub de 1 m scalat: mărimea ei e în matricea instanței
      vec3 size = vec3( length( instanceMatrix[ 0 ].xyz ), length( instanceMatrix[ 1 ].xyz ), length( instanceMatrix[ 2 ].xyz ) );
      // altă porțiune a texturii pe fiecare piesă, după locul ei (aceeași la fiecare desenare)
      vec3 place = instanceMatrix[ 3 ].xyz;
      vec2 shift = fract( sin( vec2( dot( place, vec3( 12.9898, 78.233, 37.719 ) ), dot( place, vec3( 39.346, 11.135, 83.155 ) ) ) ) * 43758.5453 ) * 16.0;
    #else
      vec3 size = vec3( 1.0 );
      vec2 shift = vec2( 0.0 );
    #endif
    vec3 at = position * size;
    vec3 facing = abs( normal );
    vec2 extent;
    if ( facing.y >= facing.x && facing.y >= facing.z ) {
      surfaceUv = at.xz;
      extent = size.xz;
    } else if ( facing.x >= facing.z ) {
      surfaceUv = at.zy;
      extent = size.zy;
    } else {
      surfaceUv = at.xy;
      extent = size.xy;
    }
    #ifdef SURFACE_GRAIN
      if ( extent.x > extent.y ) surfaceUv = surfaceUv.yx;
    #endif
    surfaceUv += shift;
  }
`

/** Shaderul de vârfuri al unui MeshStandardMaterial, cu coordonatele texturii în metri (vezi sus). */
export function projectedUv(vertexShader: string, projection: Projection) {
  if (!PROJECTIONS.has(projection)) throw new Error(`Proiecție necunoscută: ${projection}`)
  if (!vertexShader.includes(UV_CHUNK)) throw new Error(`Shaderul nu are ${UV_CHUNK}: three.js s-a schimbat`)
  const grain = projection === 'grain' ? '#define SURFACE_GRAIN 1\n' : ''
  // „uv” e numele pe care îl dau three.js tuturor hărților de pe primul canal (MAP_UV, NORMALMAP_UV…)
  return vertexShader.replace(UV_CHUNK, `${grain}${PROJECT}\n#define uv surfaceUv\n${UV_CHUNK}\n#undef uv`)
}

export class SurfaceMaterial extends THREE.MeshStandardMaterial {
  projection: Projection

  /** `projection`: cum se așază textura (vezi sus). */
  constructor(parameters?: THREE.MeshStandardMaterialParameters, { projection = 'planar' }: { projection?: Projection } = {}) {
    super(parameters)
    if (!PROJECTIONS.has(projection)) throw new Error(`Proiecție necunoscută: ${projection}`)
    this.projection = projection
  }

  override onBeforeCompile(shader: THREE.WebGLProgramParametersWithUniforms) {
    shader.vertexShader = projectedUv(shader.vertexShader, this.projection)
  }

  override customProgramCacheKey() {
    return `surface:${this.projection}`
  }

  override copy(source: SurfaceMaterial) {
    super.copy(source)
    this.projection = source.projection ?? 'planar'
    return this
  }
}
