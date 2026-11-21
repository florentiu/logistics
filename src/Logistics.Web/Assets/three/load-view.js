import * as THREE from "three";
import { createViewport } from "./viewport.js";
import { FLOOR, createVan } from "./van.js";
import { token } from "../app/format.js";

const CM = 0.01; // dimensiunile vin în cm, scena e în metri
const directions = {
  overview: new THREE.Vector3(0.75, 0.38, 0.95).normalize(),
  top: new THREE.Vector3(0, 1, 0.012).normalize(),
  rear: new THREE.Vector3(-0.9, 0.42, 0.52).normalize(),
};

// Vederea 3D: duba (cu spațiul de încărcare transparent) și coletele așezate în ea.
export function createLoadView(container) {
  const markers = ["cab", "rear"].map((id) => ({
    label: container.querySelector(`[data-landmark="${id}"]`),
    anchor: new THREE.Vector3(),
    screen: new THREE.Vector3(),
  }));
  let width = 0;
  let height = 0;
  let van;
  let perspective = "overview";
  const { scene, camera, controls, dispose } = createViewport(container, {
    onResize(w, h) {
      width = w;
      height = h;
      if (van) setPerspective(perspective);
    },
    onFrame: positionMarkers,
  });

  scene.add(new THREE.HemisphereLight(0xffffff, 0xd8dce5, 1.5));

  const sun = new THREE.DirectionalLight(0xffffff, 2);
  sun.position.set(-6, 14, 9);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  Object.assign(sun.shadow.camera, { left: -10, right: 10, top: 10, bottom: -10, near: 1, far: 50 });
  scene.add(sun);

  const ground = new THREE.Mesh(
    new THREE.PlaneGeometry(200, 200),
    new THREE.MeshStandardMaterial({ color: new THREE.Color(token("surface-2", "#f6f5f1")), roughness: 1 }),
  );
  ground.rotation.x = -Math.PI / 2;
  ground.position.y = 0;
  ground.receiveShadow = true;
  scene.add(ground);

  const hold = new THREE.Group();
  const cargo = new THREE.Group();
  scene.add(hold, cargo);

  let size = { L: 0, W: 0, H: 0 };

  function clear(group) {
    group.traverse((o) => {
      o.geometry?.dispose();
      o.material?.map?.dispose();
      o.material?.dispose();
    });
    group.clear();
  }

  // Desenează duba (cu spațiul de încărcare transparent) și potrivește camera
  function setVehicle(vehicle, branding, angle) {
    clear(hold);
    const L = vehicle.cargo.l * CM;
    const W = vehicle.cargo.w * CM;
    const H = vehicle.cargo.h * CM;
    size = { L, W, H };

    van = createVan({ L, W, H, plate: vehicle.plate, brand: branding.name ?? "", logoUrl: branding.logoUrl ?? null });
    hold.add(van.group);
    cargo.position.y = FLOOR; // coletele stau pe podeaua dubei

    markers[0].anchor.set(van.front, van.height + 0.18, 0);
    markers[1].anchor.set(van.rear, van.height + 0.18, 0);
    for (const marker of markers) marker.label.hidden = false;
    setPerspective(angle);
  }

  function setPerspective(angle) {
    if (!van) return;
    perspective = angle;
    const length = van.front - van.rear;
    const target = new THREE.Vector3((van.front + van.rear) / 2, van.height / 2, 0);
    const radius = Math.hypot(length / 2, van.width / 2, van.height / 2);
    const vFov = THREE.MathUtils.degToRad(camera.fov);
    const hFov = 2 * Math.atan(Math.tan(vFov / 2) * camera.aspect);
    const distance = (radius / Math.sin(Math.min(vFov, hFov) / 2)) * 0.92;
    controls.target.copy(target);
    camera.position.copy(target).addScaledVector(directions[angle], distance);
    controls.minDistance = Math.max(1.5, radius * 0.6);
    controls.maxDistance = distance * 2.5;
    controls.maxPolarAngle = Math.PI / 2 - 0.05;
    controls.update();
  }

  function zoom(factor) {
    const offset = camera.position.clone().sub(controls.target);
    const distance = THREE.MathUtils.clamp(offset.length() * factor, controls.minDistance, controls.maxDistance);
    camera.position.copy(controls.target).add(offset.setLength(distance));
    controls.update();
  }

  function positionMarkers() {
    if (!van || !width || !height) return;
    const clamp = THREE.MathUtils.clamp;
    for (const marker of markers) {
      marker.screen.copy(marker.anchor).project(camera);
      marker.screen.x = clamp((marker.screen.x + 1) * width / 2, 44, width - 44);
      marker.screen.y = clamp((1 - marker.screen.y) * height / 2, 14, height - 14);
    }
    const [cab, rear] = markers;
    if (Math.abs(cab.screen.x - rear.screen.x) < 78 && Math.abs(cab.screen.y - rear.screen.y) < 25) {
      const middle = clamp((cab.screen.y + rear.screen.y) / 2, 26, height - 26);
      cab.screen.y = middle - 12;
      rear.screen.y = middle + 12;
    }
    for (const { label, screen } of markers) {
      const position = `translate(${Math.round(screen.x)}px, ${Math.round(screen.y)}px) translate(-50%, -50%)`;
      if (label.style.transform !== position) label.style.transform = position;
    }
  }

  // Desenează coletele așezate (rezultatul din packAll)
  function setParcels(placed, colorFor) {
    clear(cargo);
    const { L, W } = size;

    for (const b of placed) {
      const color = new THREE.Color(colorFor(b.parcel));
      const geometry = new THREE.BoxGeometry(b.l * CM - 0.01, b.h * CM - 0.01, b.w * CM - 0.01);
      const mesh = new THREE.Mesh(geometry, new THREE.MeshStandardMaterial({ color, roughness: 0.75 }));
      mesh.position.set(
        L / 2 - (b.x + b.l / 2) * CM,
        (b.y + b.h / 2) * CM,
        -W / 2 + (b.z + b.w / 2) * CM,
      );
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      mesh.userData.id = b.parcel.id;

      const edges = new THREE.LineSegments(
        new THREE.EdgesGeometry(geometry),
        new THREE.LineBasicMaterial({ color: color.clone().multiplyScalar(0.6), transparent: true }),
      );
      mesh.add(edges);
      cargo.add(mesh);
    }
  }

  // Scoate în evidență un colet (restul devin transparente). null = toate normale.
  function highlight(id) {
    for (const mesh of cargo.children) {
      const dim = Boolean(id) && mesh.userData.id !== id;
      mesh.material.transparent = dim;
      mesh.material.opacity = dim ? 0.15 : 1;
      mesh.material.depthWrite = !dim;
      mesh.material.emissive.setHex(id && !dim ? 0x222222 : 0x000000);
      mesh.material.needsUpdate = true;
      mesh.children[0].material.opacity = dim ? 0.2 : 1;
      mesh.castShadow = !dim;
    }
  }

  function disposeView() {
    markers.forEach(({ label }) => { label.hidden = true; });
    dispose();
  }

  return { setVehicle, setParcels, highlight, setPerspective, zoom, dispose: disposeView };
}
