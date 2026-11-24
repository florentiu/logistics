import * as THREE from "three";
import { MM, rackFootprint } from "./layout.js";
import { buildingColumns } from "./rules.js";
import { boundsOf } from "./edit.js";

// Plimbarea prin depozit, la ochii unui om de 1,7 m: W/S sau săgețile sus/jos merg înainte și
// înapoi, A/D pășesc în lături, săgețile stânga/dreapta (sau Q/E) întorc, Shift aleargă; trasul cu
// mouse-ul (sau cu degetul) privește în jur. Nu se trece prin rafturi, stâlpi, echipamente sau
// pereții halei. Camera merge singură (controalele de orbită sunt oprite cât ține plimbarea).

/** Ochii unui om de 1,7 m (m). */
export const EYE = 1.6;

const RADIUS = 0.3; // cât ocupă omul (m)
const WALK = 1.4; // m/s
const RUN = 3.6;
const TURN = 1.9; // rad/s, cu săgețile
const LOOK = 0.0035; // rad pe pixel, cu mouse-ul
const PITCH = 1.3; // cât poate privi în sus sau în jos (rad)
const FOV = 70; // unghiul de vedere al unui om (camera de ansamblu are unul îngust)

const KEYS = {
  KeyW: "forward", ArrowUp: "forward",
  KeyS: "back", ArrowDown: "back",
  KeyA: "left", KeyD: "right",
  ArrowLeft: "turnLeft", KeyQ: "turnLeft",
  ArrowRight: "turnRight", KeyE: "turnRight",
  ShiftLeft: "run", ShiftRight: "run",
};

/**
 * Ce nu se poate traversa, în metri ({ minX, minZ, maxX, maxZ }): rafturile (și locurile de la
 * sol), stâlpii halei și echipamentele așezate (fără AGV-uri, care se mută).
 */
export function walkObstacles(layout) {
  const box = (a) => ({ minX: a.x * MM, minZ: a.z * MM, maxX: (a.x + a.length) * MM, maxZ: (a.z + a.width) * MM });
  return [
    ...layout.racks.map((rack) => box(rackFootprint(rack))),
    ...buildingColumns(layout.building).map(box),
    ...(layout.equipment ?? []).filter((item) => item.kind !== "agv").map((item) => box(boundsOf(layout, "equipment", item))),
  ];
}

/**
 * @param {{ camera: THREE.PerspectiveCamera, controls: object, element: EventTarget, onExit?: () => void, keys?: EventTarget }} options
 *        keys: unde se ascultă tastele (fereastra; în teste, altceva)
 */
export function createWalk({ camera, controls, element, onExit, keys = globalThis.window }) {
  let active = false;
  let obstacles = [];
  let hall = { L: 0, W: 0 };
  let yaw = 0;
  let pitch = 0;
  const held = new Set();
  const position = new THREE.Vector3();
  const look = new THREE.Vector3();
  const saved = { position: new THREE.Vector3(), target: new THREE.Vector3(), fov: camera.fov };
  let drag = null;

  /** Punctul (m) e liber: în hală și nu peste ceva. */
  function free(x, z) {
    if (x < RADIUS || z < RADIUS || x > hall.L - RADIUS || z > hall.W - RADIUS) return false;
    return !obstacles.some((o) => x > o.minX - RADIUS && x < o.maxX + RADIUS && z > o.minZ - RADIUS && z < o.maxZ + RADIUS);
  }

  /** Cel mai apropiat loc liber de (x, z), căutat pe cercuri tot mai mari. */
  function nearestFree(x, z) {
    if (free(x, z)) return { x, z };
    for (let r = 0.25; r < 40; r += 0.25) {
      const steps = Math.max(8, Math.round((2 * Math.PI * r) / 0.25));
      for (let i = 0; i < steps; i++) {
        const a = (i / steps) * Math.PI * 2;
        const px = x + Math.cos(a) * r;
        const pz = z + Math.sin(a) * r;
        if (free(px, pz)) return { x: px, z: pz };
      }
    }
    return { x: hall.L / 2, z: hall.W / 2 };
  }

  function aim() {
    look.set(-Math.sin(yaw) * Math.cos(pitch), Math.sin(pitch), -Math.cos(yaw) * Math.cos(pitch)).add(position);
    camera.position.copy(position);
    camera.lookAt(look);
  }

  const typing = (target) => Boolean(target?.isContentEditable) || /^(INPUT|TEXTAREA|SELECT)$/.test(target?.tagName ?? "");

  function onKeyDown(event) {
    if (typing(event.target) || event.ctrlKey || event.metaKey || event.altKey) return;
    if (event.code === "Escape") {
      event.preventDefault();
      stop();
      onExit?.();
      return;
    }
    const action = KEYS[event.code];
    if (!action) return;
    event.preventDefault(); // săgețile nu mai derulează pagina
    held.add(action);
  }

  function onKeyUp(event) {
    const action = KEYS[event.code];
    if (action) held.delete(action);
  }

  const clear = () => held.clear();

  function onPointerDown(event) {
    if (event.button !== 0) return;
    drag = { x: event.clientX, y: event.clientY };
  }

  function onPointerMove(event) {
    if (!drag || !event.buttons) {
      drag = null;
      return;
    }
    yaw -= (event.clientX - drag.x) * LOOK;
    pitch = THREE.MathUtils.clamp(pitch - (event.clientY - drag.y) * LOOK, -PITCH, PITCH);
    drag = { x: event.clientX, y: event.clientY };
    aim();
  }

  const onPointerUp = () => {
    drag = null;
  };

  function start(layout, { at = null, facing = null, state = null } = {}) {
    obstacles = walkObstacles(layout);
    hall = { L: layout.building.length * MM, W: layout.building.width * MM };
    saved.position.copy(camera.position);
    saved.target.copy(controls.target);
    saved.fov = camera.fov;
    controls.enabled = false;
    camera.fov = FOV;
    camera.updateProjectionMatrix();

    // de unde pornește: punctul dat sau cel privit acum, pe podea; cu fața ca privirea de acum
    const from = at ?? { x: controls.target.x, z: controls.target.z };
    const spot = nearestFree(from.x, from.z);
    position.set(spot.x, EYE, spot.z);
    if (facing) {
      yaw = Math.atan2(-(facing.x - spot.x), -(facing.z - spot.z));
    } else {
      const direction = camera.getWorldDirection(new THREE.Vector3());
      yaw = Math.atan2(-direction.x, -direction.z);
    }
    pitch = facing ? -0.12 : 0;
    if (state) {
      // unde era omul înainte (pagina luată din nou)
      const back = nearestFree(state.x, state.z);
      position.set(back.x, EYE, back.z);
      yaw = state.yaw;
      pitch = state.pitch;
    }
    held.clear();
    active = true;
    aim();

    keys.addEventListener("keydown", onKeyDown);
    keys.addEventListener("keyup", onKeyUp);
    keys.addEventListener("blur", clear);
    element.addEventListener("pointerdown", onPointerDown);
    element.addEventListener("pointermove", onPointerMove);
    element.addEventListener("pointerup", onPointerUp);
  }

  function stop() {
    if (!active) return;
    active = false;
    held.clear();
    drag = null;
    keys.removeEventListener("keydown", onKeyDown);
    keys.removeEventListener("keyup", onKeyUp);
    keys.removeEventListener("blur", clear);
    element.removeEventListener("pointerdown", onPointerDown);
    element.removeEventListener("pointermove", onPointerMove);
    element.removeEventListener("pointerup", onPointerUp);
    // camera înapoi unde era, cu orbita pornită
    camera.position.copy(saved.position);
    controls.target.copy(saved.target);
    camera.fov = saved.fov;
    camera.updateProjectionMatrix();
    controls.enabled = true;
    controls.update();
  }

  /** Mută omul după tastele ținute; alunecă pe lângă ce nu se poate traversa. */
  function update(dt) {
    if (!active || dt <= 0) return;
    if (held.has("turnLeft")) yaw += TURN * dt;
    if (held.has("turnRight")) yaw -= TURN * dt;
    const ahead = (held.has("forward") ? 1 : 0) - (held.has("back") ? 1 : 0);
    const side = (held.has("right") ? 1 : 0) - (held.has("left") ? 1 : 0);
    if (ahead || side) {
      const speed = (held.has("run") ? RUN : WALK) * dt / (ahead && side ? Math.SQRT2 : 1);
      const dx = (-Math.sin(yaw) * ahead + Math.cos(yaw) * side) * speed;
      const dz = (-Math.cos(yaw) * ahead - Math.sin(yaw) * side) * speed;
      if (free(position.x + dx, position.z)) position.x += dx;
      if (free(position.x, position.z + dz)) position.z += dz;
    }
    aim();
  }

  return {
    start,
    stop,
    update,
    /** Butoanele de pe ecran (tabletă): o acțiune ținută sau lăsată. */
    press(action, on) {
      if (on) held.add(action);
      else held.delete(action);
    },
    get active() {
      return active;
    },
    /** Unde e omul (m) și încotro privește, ca plimbarea să continue după ce pagina se ia din nou. */
    get state() {
      return active ? { x: position.x, z: position.z, yaw, pitch } : null;
    },
    dispose: stop,
  };
}
