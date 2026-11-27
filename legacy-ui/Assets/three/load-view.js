import * as THREE from "three";
import { createViewport } from "./viewport.js";
import { frame, zoom as zoomCamera } from "./framing.js";
import { createLandmarks } from "./landmarks.js";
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
  const landmarks = createLandmarks(container, ["cab", "rear"]);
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
    onFrame: () => landmarks.update(camera, width, height),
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
  function setVehicle(vehicle, companyName, angle) {
    clear(hold);
    const L = vehicle.cargo.l * CM;
    const W = vehicle.cargo.w * CM;
    const H = vehicle.cargo.h * CM;
    size = { L, W, H };

    van = createVan({ L, W, H, plate: vehicle.plate, brand: companyName ?? "" });
    hold.add(van.group);
    cargo.position.y = FLOOR; // coletele stau pe podeaua dubei

    landmarks.place("cab", van.front, van.height + 0.18, 0);
    landmarks.place("rear", van.rear, van.height + 0.18, 0);
    setPerspective(angle);
  }

  function setPerspective(angle) {
    if (!van) return;
    perspective = angle;
    frame(camera, controls, van, directions[angle]);
  }

  const zoom = (factor) => zoomCamera(camera, controls, factor);

  // Desenează coletele așezate (rezultatul din packAll)
  function setParcels(placed, colorFor) {
    clear(cargo);
    const { L, W } = size;

    for (const b of placed) {
      const color = new THREE.Color(colorFor(b.item));
      const geometry = new THREE.BoxGeometry(b.l * CM - 0.01, b.h * CM - 0.01, b.w * CM - 0.01);
      const mesh = new THREE.Mesh(geometry, new THREE.MeshStandardMaterial({ color, roughness: 0.75 }));
      mesh.position.set(
        L / 2 - (b.x + b.l / 2) * CM,
        (b.y + b.h / 2) * CM,
        -W / 2 + (b.z + b.w / 2) * CM,
      );
      mesh.castShadow = true;
      mesh.receiveShadow = true;
      mesh.userData.id = b.item.id;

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
    landmarks.hide();
    dispose();
  }

  return { setVehicle, setParcels, highlight, setPerspective, zoom, dispose: disposeView };
}
