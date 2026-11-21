import * as THREE from "three";
import { token } from "../app/format.js";

// O dubă de livrare (generică, fără marcă), construită din forme simple.
// Proporții de dubă lungă de 3,5 t: ~7 m lungime, ~4,3 m între axe, ~2 m lățime, ~2,7 m înălțime.
//
// Sistemul de coordonate e același cu al spațiului de încărcare din load-view:
// x = lungimea (spre cabină = +x), y = în sus (solul la 0), z = lățimea.
// Spațiul de încărcare are podeaua la FLOOR și ocupă x ∈ [-L/2, L/2], z ∈ [-W/2, W/2].

export const FLOOR = 0.62; // înălțimea podelei de la sol (m)

const CAB = 2.45; // de la peretele cabinei până la bot (m)
const WHEEL_R = 0.36;
const BEVEL = 0.04;

const paint = () => new THREE.MeshStandardMaterial({ color: 0xf3f5f8, roughness: 0.35, metalness: 0.15 });
const trim = () => new THREE.MeshStandardMaterial({ color: 0x2b303b, roughness: 0.8 });
const glass = () => new THREE.MeshStandardMaterial({ color: 0x1b2533, roughness: 0.1, metalness: 0.6, side: THREE.DoubleSide });

function shadows(mesh, cast = true) {
  mesh.castShadow = cast;
  mesh.receiveShadow = true;
  return mesh;
}

function box(l, h, w, material, x, y, z = 0) {
  const mesh = new THREE.Mesh(new THREE.BoxGeometry(l, h, w), material);
  mesh.position.set(x, y, z);
  return shadows(mesh);
}

// Text pe o textură (numărul de înmatriculare, numele firmei)
function canvasTexture(width, height, draw) {
  const canvas = document.createElement("canvas");
  canvas.width = width;
  canvas.height = height;
  draw(canvas.getContext("2d"), width, height);
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.anisotropy = 4;
  return texture;
}

function plateMesh(text) {
  const texture = canvasTexture(520, 112, (ctx, w, h) => {
    ctx.fillStyle = "#ffffff";
    ctx.fillRect(0, 0, w, h);
    ctx.fillStyle = "#1d4ed8";
    ctx.fillRect(0, 0, 62, h);
    ctx.fillStyle = "#ffffff";
    ctx.font = "bold 30px system-ui, sans-serif";
    ctx.textAlign = "center";
    ctx.fillText("RO", 31, h - 18);
    ctx.fillStyle = "#111111";
    ctx.font = "bold 74px system-ui, sans-serif";
    ctx.textBaseline = "middle";
    ctx.fillText(text, 62 + (w - 62) / 2, h / 2 + 4);
    ctx.lineWidth = 6;
    ctx.strokeStyle = "#111111";
    ctx.strokeRect(3, 3, w - 6, h - 6);
  });
  return new THREE.Mesh(new THREE.PlaneGeometry(0.52, 0.112), new THREE.MeshStandardMaterial({ map: texture, roughness: 0.6 }));
}

// Numele firmei pe dubă: în culoarea de accent, dacă se vede pe caroseria albă
function brandColor() {
  const color = new THREE.Color(token("accent", "#1d1d1b"));
  const luminance = 0.2126 * color.r + 0.7152 * color.g + 0.0722 * color.b;
  return luminance > 0.6 ? "#1d1d1b" : `#${color.getHexString()}`;
}

function brandMesh(text, width) {
  const texture = canvasTexture(1024, 200, (ctx, w, h) => {
    ctx.clearRect(0, 0, w, h);
    ctx.fillStyle = brandColor();
    let size = 150;
    ctx.font = `700 ${size}px system-ui, sans-serif`;
    const fit = (w - 40) / ctx.measureText(text).width;
    if (fit < 1) {
      size = Math.floor(size * fit);
      ctx.font = `700 ${size}px system-ui, sans-serif`;
    }
    ctx.textAlign = "center";
    ctx.textBaseline = "middle";
    ctx.fillText(text, w / 2, h / 2 + 6);
  });
  return new THREE.Mesh(
    new THREE.PlaneGeometry(width, width * (200 / 1024)),
    new THREE.MeshBasicMaterial({ map: texture, transparent: true, opacity: 0.85, depthWrite: false }),
  );
}

// Plan pentru logo: textura vine după încărcare (până atunci e invizibil)
function logoMesh() {
  return new THREE.Mesh(
    new THREE.PlaneGeometry(1, 1),
    new THREE.MeshBasicMaterial({ transparent: true, opacity: 0, depthWrite: false }),
  );
}

function wheel(x, z, side, half) {
  const group = new THREE.Group();
  const tire = shadows(new THREE.Mesh(new THREE.CylinderGeometry(WHEEL_R, WHEEL_R, 0.23, 36), new THREE.MeshStandardMaterial({ color: 0x15181d, roughness: 0.95 })));
  const rim = new THREE.Mesh(new THREE.CylinderGeometry(WHEEL_R * 0.6, WHEEL_R * 0.6, 0.235, 24), new THREE.MeshStandardMaterial({ color: 0xb8bec9, roughness: 0.3, metalness: 0.8 }));
  const hub = new THREE.Mesh(new THREE.CylinderGeometry(0.06, 0.06, 0.24, 12), new THREE.MeshStandardMaterial({ color: 0x5b6270, metalness: 0.6, roughness: 0.4 }));
  group.add(tire, rim, hub);
  group.rotation.x = Math.PI / 2;
  group.position.set(x, WHEEL_R, z);

  // aripa roții: semicerc închis la culoare pe lateral, în spatele roții
  const arch = new THREE.Mesh(new THREE.CircleGeometry(WHEEL_R + 0.07, 32, 0, Math.PI), Object.assign(trim(), { side: THREE.DoubleSide }));
  arch.position.set(x, WHEEL_R, side * (half + 0.003));
  return [group, arch];
}

/**
 * @param {{ L: number, W: number, H: number, plate: string, brand?: string, logoUrl?: string|null }} options
 *        dimensiunile spațiului de încărcare (m), numărul, numele firmei și logo-ul (din Setări)
 */
export function createVan({ L, W, H, plate, brand = "", logoUrl = null }) {
  const group = new THREE.Group();

  const Wb = W + 0.14 - 2 * BEVEL; // lățimea caroseriei (fără rotunjire)
  const half = Wb / 2 + BEVEL; // fața laterală
  const bottom = 0.42;
  const roof = FLOOR + H + 0.16;
  const belt = 1.38; // linia geamurilor
  const rear = -L / 2 - 0.06;
  const wall = L / 2; // peretele dintre cabină și marfă
  const wsTop = wall + 1.12; // parbriz, sus
  const wsBottom = wall + 1.82; // parbriz, jos
  const nose = wall + CAB;
  const hood = 1.12;

  const extrude = (shape) => {
    const geometry = new THREE.ExtrudeGeometry(shape, { depth: Wb, bevelEnabled: true, bevelThickness: BEVEL, bevelSize: BEVEL, bevelSegments: 4, curveSegments: 16 });
    geometry.translate(0, 0, -Wb / 2);
    return geometry;
  };

  // ---------- Cabina și botul (opace) ----------
  const cab = new THREE.Shape();
  cab.moveTo(wall - 0.02, bottom);
  cab.lineTo(wall - 0.02, roof);
  cab.lineTo(wsTop - 0.14, roof);
  cab.quadraticCurveTo(wsTop, roof, wsTop + 0.06, roof - 0.14);
  cab.lineTo(wsBottom, belt);
  cab.quadraticCurveTo(wsBottom + 0.06, belt - 0.05, wsBottom + 0.16, belt - 0.08);
  cab.lineTo(nose - 0.1, hood);
  cab.quadraticCurveTo(nose, hood - 0.03, nose, hood - 0.14);
  cab.lineTo(nose, bottom + 0.16);
  cab.quadraticCurveTo(nose, bottom, nose - 0.14, bottom);
  cab.lineTo(wall - 0.02, bottom);
  group.add(shadows(new THREE.Mesh(extrude(cab), paint())));

  // ---------- Spațiul de încărcare (transparent, ca să se vadă coletele) ----------
  const cargo = new THREE.Shape();
  cargo.moveTo(rear, bottom);
  cargo.lineTo(rear, roof - 0.12);
  cargo.quadraticCurveTo(rear, roof, rear + 0.12, roof);
  cargo.lineTo(wall, roof);
  cargo.lineTo(wall, bottom);
  cargo.lineTo(rear, bottom);
  const cargoGeometry = extrude(cargo);
  const shell = new THREE.Mesh(
    cargoGeometry,
    new THREE.MeshStandardMaterial({ color: 0xf3f5f8, transparent: true, opacity: 0.32, roughness: 0.3, metalness: 0.1, depthWrite: false, side: THREE.DoubleSide }),
  );
  shell.renderOrder = 2;
  const outline = new THREE.LineSegments(new THREE.EdgesGeometry(cargoGeometry, 30), new THREE.LineBasicMaterial({ color: 0x9aa4b5 }));
  group.add(shell, outline);

  // podeaua de marfă
  group.add(box(L, 0.04, W, new THREE.MeshStandardMaterial({ color: 0x8a8f99, roughness: 0.9 }), 0, FLOOR - 0.02));
  // șasiu sub podea
  group.add(box(L + 1.2, 0.18, W - 0.5, trim(), 0.4, bottom + 0.02));

  // ---------- Geamuri ----------
  const w = Wb - 0.12;
  const n = new THREE.Vector2(roof - 0.16 - (belt + 0.05), wsBottom - 0.04 - (wsTop + 0.08)).normalize().multiplyScalar(BEVEL + 0.01);
  const windshield = new THREE.BufferGeometry().setFromPoints([
    new THREE.Vector3(wsTop + 0.08 + n.x, roof - 0.16 + n.y, -w / 2),
    new THREE.Vector3(wsTop + 0.08 + n.x, roof - 0.16 + n.y, w / 2),
    new THREE.Vector3(wsBottom - 0.04 + n.x, belt + 0.05 + n.y, w / 2),
    new THREE.Vector3(wsBottom - 0.04 + n.x, belt + 0.05 + n.y, -w / 2),
  ]);
  windshield.setIndex([0, 1, 2, 0, 2, 3]);
  windshield.computeVertexNormals();
  group.add(new THREE.Mesh(windshield, glass()));

  for (const side of [-1, 1]) {
    const pane = new THREE.Shape();
    pane.moveTo(wall + 0.18, belt);
    pane.lineTo(wsBottom - 0.1, belt);
    pane.lineTo(wsTop + 0.02, roof - 0.2);
    pane.lineTo(wall + 0.18, roof - 0.2);
    pane.lineTo(wall + 0.18, belt);
    const pane3d = new THREE.Mesh(new THREE.ShapeGeometry(pane), glass());
    pane3d.position.z = side * (half + 0.004);
    group.add(pane3d);

    // oglinda
    group.add(box(0.07, 0.26, 0.05, trim(), wsBottom - 0.02, belt + 0.18, side * (half + 0.17)));
    group.add(box(0.05, 0.03, 0.17, trim(), wsBottom - 0.02, belt + 0.1, side * (half + 0.08)));

    // bandă de protecție jos, pe lateral
    group.add(box(nose - rear - 0.25, 0.1, 0.03, trim(), (nose + rear) / 2, bottom + 0.06, side * (half + 0.012)));

    // far
    const light = box(0.06, 0.11, 0.34, new THREE.MeshStandardMaterial({ color: 0xfff6dc, emissive: 0xfff1c9, emissiveIntensity: 0.5 }), nose - 0.04, hood - 0.12, side * (Wb / 2 - 0.22));
    group.add(light);

    // stop vertical în spate
    group.add(box(0.05, 0.7, 0.1, new THREE.MeshStandardMaterial({ color: 0xc92a2a, emissive: 0xc92a2a, emissiveIntensity: 0.35 }), rear - BEVEL - 0.005, FLOOR + 0.55, side * (half - 0.08)));
  }

  // ---------- Botul: grilă, bară, număr ----------
  group.add(box(0.05, 0.3, Wb - 0.55, trim(), nose + 0.02, 0.82));
  for (let i = 0; i < 3; i++) {
    group.add(box(0.06, 0.025, Wb - 0.6, new THREE.MeshStandardMaterial({ color: 0x9aa1ad, metalness: 0.7, roughness: 0.3 }), nose + 0.035, 0.74 + i * 0.08));
  }
  group.add(box(0.16, 0.24, Wb + 0.06, trim(), nose + 0.03, bottom + 0.1));
  const front = plateMesh(plate);
  front.position.set(nose + 0.115, bottom + 0.11, 0);
  front.rotation.y = Math.PI / 2;
  group.add(front);

  // ---------- Spate: bară, uși, număr ----------
  group.add(box(0.14, 0.2, Wb + 0.04, trim(), rear - 0.06, bottom + 0.05));
  group.add(box(0.012, roof - bottom - 0.25, 0.012, trim(), rear - BEVEL - 0.004, (roof + bottom) / 2 + 0.05));
  for (const z of [-0.12, 0.12]) group.add(box(0.03, 0.12, 0.05, trim(), rear - BEVEL - 0.01, FLOOR + 0.55, z));
  const back = plateMesh(plate);
  back.position.set(rear - 0.135, bottom + 0.06, 0);
  back.rotation.y = -Math.PI / 2;
  group.add(back);

  // ---------- Ușa culisantă (dreapta) ----------
  const door = [
    [wall - 0.12, bottom + 0.12], [wall - 1.42, bottom + 0.12], [wall - 1.42, roof - 0.14], [wall - 0.12, roof - 0.14],
  ].map(([x, y]) => new THREE.Vector3(x, y, half + 0.006));
  group.add(new THREE.LineLoop(new THREE.BufferGeometry().setFromPoints(door), new THREE.LineBasicMaterial({ color: 0x8a93a6 })));

  // ---------- Logo-ul firmei (sau numele ei) pe laterale ----------
  const maxW = Math.min(2.4, L * 0.55);
  const maxH = H * 0.55;
  const marks = [-1, 1].map((side) => {
    const mark = logoUrl ? logoMesh() : brandMesh(brand.toUpperCase(), maxW);
    mark.position.set(-0.35, FLOOR + H * 0.6, side * (half + 0.008));
    if (side < 0) mark.rotation.y = Math.PI;
    mark.renderOrder = 3;
    group.add(mark);
    return mark;
  });

  // logo-ul se încarcă o dată și se pune pe ambele laterale, la proporția lui
  if (logoUrl) {
    new THREE.TextureLoader().load(logoUrl, (texture) => {
      texture.colorSpace = THREE.SRGBColorSpace;
      texture.anisotropy = 4;
      const aspect = texture.image.width / texture.image.height;
      let w = maxW;
      let h = w / aspect;
      if (h > maxH) {
        h = maxH;
        w = h * aspect;
      }
      for (const mark of marks) {
        mark.scale.set(w, h, 1);
        mark.material.map = texture;
        mark.material.opacity = 1;
        mark.material.needsUpdate = true;
      }
    });
  }

  // ---------- Roți ----------
  const frontAxle = nose - 1.0;
  const rearAxle = frontAxle - L;
  for (const x of [frontAxle, rearAxle]) {
    for (const side of [-1, 1]) {
      group.add(...wheel(x, side * (half - 0.105), side, half));
    }
  }

  return { group, rear: rear - 0.13, front: nose + 0.12, height: roof, width: half * 2 };
}
