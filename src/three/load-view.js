import * as THREE from "three";
import { createViewport } from "./viewport.js";

const CM = 0.01; // dimensiunile vin în cm, scena e în metri

// Vederea 3D a spațiului de încărcare: podea, pereți transparenți,
// cabina (doar ca reper pentru față) și coletele așezate.
export function createLoadView(container) {
  const { scene, camera, controls } = createViewport(container);

  scene.add(new THREE.HemisphereLight(0xffffff, 0xd8dce5, 1.5));

  const sun = new THREE.DirectionalLight(0xffffff, 2);
  sun.position.set(-6, 14, 9);
  sun.castShadow = true;
  sun.shadow.mapSize.set(2048, 2048);
  Object.assign(sun.shadow.camera, { left: -10, right: 10, top: 10, bottom: -10, near: 1, far: 50 });
  scene.add(sun);

  const ground = new THREE.Mesh(
    new THREE.PlaneGeometry(200, 200),
    new THREE.MeshStandardMaterial({ color: 0xeceef3, roughness: 1 }),
  );
  ground.rotation.x = -Math.PI / 2;
  ground.position.y = -0.05;
  ground.receiveShadow = true;
  scene.add(ground);

  const hold = new THREE.Group();
  const cargo = new THREE.Group();
  scene.add(hold, cargo);

  let size = { L: 0, W: 0, H: 0 };

  function clear(group) {
    group.traverse((o) => {
      o.geometry?.dispose();
      o.material?.dispose();
    });
    group.clear();
  }

  // Desenează spațiul de încărcare al vehiculului și potrivește camera
  function setVehicle(vehicle) {
    clear(hold);
    const L = vehicle.cargo.l * CM;
    const W = vehicle.cargo.w * CM;
    const H = vehicle.cargo.h * CM;
    size = { L, W, H };

    // Podea
    const floor = new THREE.Mesh(
      new THREE.BoxGeometry(L, 0.04, W),
      new THREE.MeshStandardMaterial({ color: 0xd5dae3, roughness: 0.9 }),
    );
    floor.position.y = -0.02;
    floor.receiveShadow = true;
    hold.add(floor);

    // Pereți transparenți + contur
    const shell = new THREE.BoxGeometry(L, H, W);
    const walls = new THREE.Mesh(
      shell,
      new THREE.MeshStandardMaterial({
        color: 0x9aa5b8,
        transparent: true,
        opacity: 0.07,
        depthWrite: false,
        side: THREE.DoubleSide,
      }),
    );
    walls.position.y = H / 2;
    const outline = new THREE.LineSegments(
      new THREE.EdgesGeometry(shell),
      new THREE.LineBasicMaterial({ color: 0x8a93a6 }),
    );
    outline.position.y = H / 2;
    hold.add(walls, outline);

    // Cabina: arată unde e fața vehiculului
    const CAB_GAP = 0.15;
    const CAB_LENGTH = 1.4;
    const cabH = Math.min(H, 2.4) * 0.9;
    const cab = new THREE.Mesh(
      new THREE.BoxGeometry(CAB_LENGTH, cabH, W),
      new THREE.MeshStandardMaterial({ color: 0x3b6cf6, roughness: 0.5 }),
    );
    cab.position.set(L / 2 + CAB_GAP + CAB_LENGTH / 2, cabH / 2, 0);
    cab.castShadow = true;
    hold.add(cab);

    // Camera: din spate-stânga, de sus, cât să încapă tot vehiculul (cu cabină)
    // în cadru, ținând cont de proporțiile zonei 3D
    const totalLength = L + CAB_GAP + CAB_LENGTH;
    const target = new THREE.Vector3((CAB_GAP + CAB_LENGTH) / 2, H / 2, 0);
    const radius = Math.hypot(totalLength / 2, W / 2, H / 2);
    const vFov = THREE.MathUtils.degToRad(camera.fov);
    const hFov = 2 * Math.atan(Math.tan(vFov / 2) * camera.aspect);
    const distance = radius / Math.sin(Math.min(vFov, hFov) / 2);
    const direction = new THREE.Vector3(-0.6, 0.6, 0.9).normalize();
    controls.target.copy(target);
    camera.position.copy(target).addScaledVector(direction, distance);
    controls.minDistance = 2;
    controls.maxDistance = distance * 2.5;
    controls.maxPolarAngle = Math.PI / 2 - 0.05;
    controls.update();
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

  return { setVehicle, setParcels, highlight };
}
