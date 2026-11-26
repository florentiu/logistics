import * as THREE from "three";
import { FullScreenQuad, Pass } from "three/addons/postprocessing/Pass.js";

// Contururile CAD, desenate pe placa video, pe toată imaginea: o linie unde se termină un obiect
// (adâncimea sare față de cât arată suprafața) și unde se întâlnesc două fețe cu altă orientare
// (colțul unei cutii). Grosimea e aceeași peste tot, oricât de multe piese ar fi; procesorul nu mai
// calculează nicio muchie. Ce e transparent (rafturile estompate, harta de căldură, evidențierile)
// nu primește contur. Cât de tare e conturul o spune materialul (userData.edges, 0…1, implicit 1):
// structura halei, de exemplu, are linii mai șterse, ca să rămână în fundal.

const vertexShader = /* glsl */ `
  varying vec2 vUv;

  void main() {
    vUv = uv;
    gl_Position = projectionMatrix * modelViewMatrix * vec4(position, 1.0);
  }
`;

const fragmentShader = /* glsl */ `
  #include <packing>

  uniform sampler2D tDiffuse; // scena desenată
  uniform sampler2D tNormal; // normalele a ce e opac (în sistemul camerei); în a, tăria conturului
  uniform sampler2D tDepth; // adâncimea lor
  uniform vec2 pixel; // distanța până la vecin (un pixel, doi pe ecranele dense), în coordonate de textură
  uniform float cameraNear;
  uniform float cameraFar;
  uniform vec3 color;
  uniform float strength;
  uniform vec2 fade; // m: de unde se estompează liniile și unde dispar (ca ceața)

  varying vec2 vUv;

  float distanceAt(vec2 uv) {
    return -perspectiveDepthToViewZ(texture2D(tDepth, uv).x, cameraNear, cameraFar);
  }

  vec3 normalAt(vec2 uv) {
    return texture2D(tNormal, uv).xyz * 2.0 - 1.0;
  }

  // Pe o axă: marginea obiectului (vecinii, împreună, sunt mult mai departe decât arată suprafața:
  // linia stă pe obiect, nu pe ce e în spatele lui) și muchia (vecinul de după e pe aceeași
  // suprafață, dar pe o față cu altă orientare).
  float edgeAlong(vec2 axis, float z, vec3 n) {
    float before = distanceAt(vUv - axis);
    float after = distanceAt(vUv + axis);
    float outline = smoothstep(0.01, 0.03, (before + after - 2.0 * z) / z);
    float sameSurface = 1.0 - step(0.01, abs(after - z) / z);
    float crease = sameSurface * smoothstep(0.03, 0.12, 1.0 - dot(n, normalAt(vUv + axis)));
    return max(outline, crease);
  }

  void main() {
    vec4 scene = texture2D(tDiffuse, vUv);
    float z = distanceAt(vUv);
    vec3 n = normalAt(vUv);
    float edge = max(edgeAlong(vec2(pixel.x, 0.0), z, n), edgeAlong(vec2(0.0, pixel.y), z, n));
    edge *= strength * texture2D(tNormal, vUv).a * (1.0 - smoothstep(fade.x, fade.y, z));
    gl_FragColor = vec4(mix(scene.rgb, color, edge), scene.a);
  }
`;

const _clearColor = new THREE.Color();

/**
 * Normalele și adâncimea a ce e opac, în target: scena desenată încă o dată, fiecare piesă cu
 * materialul de normale al tăriei ei de contur; fără linii, fără ce e transparent, fără ce se mișcă
 * pe placa video (userData.edges = false: normalele de aici n-ar ști unde e), fără fundal și fără să
 * refacă umbrele.
 */
function renderNormals(renderer, scene, camera, target, normalsFor) {
  const swapped = [];
  scene.traverseVisible((object) => {
    if (!(object.isMesh || object.isLine || object.isPoints)) return;
    const materials = [object.material].flat();
    if (!materials.every((m) => m.visible)) return; // nu se desenează oricum (țintele pentru clic)
    if (!object.isMesh || object.userData.edges === false || materials.some((m) => m.transparent)) {
      object.visible = false;
      swapped.push([object, null]);
      return;
    }
    swapped.push([object, object.material]);
    object.material = normalsFor(materials[0].userData.edges ?? 1);
  });

  const background = scene.background;
  const shadows = renderer.shadowMap.autoUpdate;
  const clearAlpha = renderer.getClearAlpha();
  renderer.getClearColor(_clearColor);
  scene.background = null;
  renderer.shadowMap.autoUpdate = false;
  renderer.setClearColor(0x8080ff, 1); // fundalul: o normală spre cameră
  renderer.setRenderTarget(target);
  renderer.render(scene, camera);

  renderer.setClearColor(_clearColor, clearAlpha);
  renderer.shadowMap.autoUpdate = shadows;
  scene.background = background;
  for (const [object, material] of swapped) {
    if (material) object.material = material;
    else object.visible = true;
  }
}

export class Edges extends Pass {
  /**
   * @param {{ color: number, strength?: number }} style culoarea liniilor și cât acoperă (0…1)
   */
  constructor(scene, camera, { color, strength = 1 }) {
    super();
    this.scene = scene;
    this.camera = camera;
    this.normals = new THREE.WebGLRenderTarget(1, 1, {
      minFilter: THREE.NearestFilter,
      magFilter: THREE.NearestFilter,
      depthTexture: new THREE.DepthTexture(1, 1),
    });
    this.normalMaterials = new Map(); // tăria conturului → materialul de normale
    this.material = new THREE.ShaderMaterial({
      uniforms: {
        tDiffuse: { value: null },
        tNormal: { value: this.normals.texture },
        tDepth: { value: this.normals.depthTexture },
        pixel: { value: new THREE.Vector2() },
        cameraNear: { value: 0.1 },
        cameraFar: { value: 1000 },
        color: { value: new THREE.Color(color) },
        strength: { value: strength },
        fade: { value: new THREE.Vector2(1e6, 1e6 + 1) },
      },
      vertexShader,
      fragmentShader,
      depthTest: false,
      depthWrite: false,
    });
    this.quad = new FullScreenQuad(this.material);
  }

  /** Normalele, cu tăria conturului în alfa (opacity; fără amestec, ca three.js să nu-l facă 1). */
  normalsFor(edges) {
    let material = this.normalMaterials.get(edges);
    if (!material) {
      material = new THREE.MeshNormalMaterial({ side: THREE.DoubleSide, opacity: edges, blending: THREE.NoBlending });
      this.normalMaterials.set(edges, material);
    }
    return material;
  }

  setSize(width, height) {
    this.normals.setSize(width, height);
  }

  render(renderer, writeBuffer, readBuffer) {
    renderNormals(renderer, this.scene, this.camera, this.normals, (edges) => this.normalsFor(edges));

    const uniforms = this.material.uniforms;
    const reach = Math.max(1, Math.round(renderer.getPixelRatio()));
    uniforms.pixel.value.set(reach / this.normals.width, reach / this.normals.height);
    uniforms.tDiffuse.value = readBuffer.texture;
    uniforms.cameraNear.value = this.camera.near;
    uniforms.cameraFar.value = this.camera.far;
    const fog = this.scene.fog;
    if (fog) uniforms.fade.value.set(fog.near, fog.far);

    renderer.setRenderTarget(this.renderToScreen ? null : writeBuffer);
    this.quad.render(renderer);
  }

  dispose() {
    this.normals.depthTexture.dispose();
    this.normals.dispose();
    for (const material of this.normalMaterials.values()) material.dispose();
    this.material.dispose();
    this.quad.dispose();
  }
}
