import * as THREE from "three";

// Etichetele de plimbare: codul fiecărei locații din jurul omului (până la RADIUS metri), pe grinda
// ei, în fața raftului, cum sunt etichetele adevărate de pe grinzi. Sunt plăcuțe (sprite) întoarse
// mereu spre om, deci se citesc din orice unghi; un raft le ascunde pe cele din spatele lui. Se
// fac doar pentru locațiile apropiate și se refolosesc: oricât de mare e depozitul, pe ecran sunt
// cel mult MAX, iar texturile lor se eliberează când omul se îndepărtează.

const RADIUS = 9; // m
const MAX = 90;
const KEEP = 160; // câte plăcuțe rămân făcute (pentru întoarceri), peste cele de pe ecran
const WIDTH = 0.34; // m
const HEIGHT = 0.12;

function labelTexture(code) {
  const canvas = document.createElement("canvas");
  canvas.width = 256;
  canvas.height = 90;
  const ctx = canvas.getContext("2d");
  ctx.fillStyle = "#ffffff";
  ctx.fillRect(0, 0, 256, 90);
  ctx.strokeStyle = "#0f172a";
  ctx.lineWidth = 6;
  ctx.strokeRect(3, 3, 250, 84);
  ctx.fillStyle = "#0f172a";
  let size = 46;
  ctx.font = `700 ${size}px "IBM Plex Mono", ui-monospace, monospace`;
  const fit = 228 / Math.max(1, ctx.measureText(code).width);
  if (fit < 1) {
    size = Math.floor(size * fit);
    ctx.font = `700 ${size}px "IBM Plex Mono", ui-monospace, monospace`;
  }
  ctx.textAlign = "center";
  ctx.textBaseline = "middle";
  ctx.fillText(code, 128, 47);
  const texture = new THREE.CanvasTexture(canvas);
  texture.colorSpace = THREE.SRGBColorSpace;
  texture.anisotropy = 4;
  return texture;
}

/**
 * Unde stă eticheta unei locații: pe fața raftului, pe grinda locației (puțin sub ea), în m. La
 * stivuirea la sol nu sunt grinzi: etichetele paleților unul peste altul stau jos, una peste alta,
 * lângă linia locului (altfel ar pluti în aer deasupra unui loc gol).
 */
export function labelPoint(slot) {
  const out = slot.depth / 2 + 0.04; // fața raftului e spre -z în sistemul lui
  return {
    x: slot.x - Math.sin(slot.angle) * out,
    y: slot.type === "floor" ? 0.12 + (slot.level - 1) * 0.15 : Math.max(0.12, slot.y - 0.07),
    z: slot.z - Math.cos(slot.angle) * out,
  };
}

/** Locațiile cele mai apropiate de (x, z), cel mult `max`, până la `radius` metri. */
export function nearbySlots(slots, x, z, { radius = RADIUS, max = MAX } = {}) {
  const near = [];
  for (const slot of slots) {
    const p = labelPoint(slot);
    const d = Math.hypot(p.x - x, p.z - z);
    if (d <= radius) near.push({ slot, d });
  }
  return near.sort((a, b) => a.d - b.d).slice(0, max).map((entry) => entry.slot);
}

export function createWalkLabels() {
  const group = new THREE.Group();
  group.name = "walk-labels";
  const made = new Map(); // cod → sprite
  let last = null;

  function sprite(slot) {
    let label = made.get(slot.code);
    if (!label) {
      const material = new THREE.SpriteMaterial({ map: labelTexture(slot.code), depthWrite: false, toneMapped: false });
      label = new THREE.Sprite(material);
      label.scale.set(WIDTH, HEIGHT, 1);
      const p = labelPoint(slot);
      label.position.set(p.x, p.y, p.z);
      label.renderOrder = 2;
      group.add(label);
      made.set(slot.code, label);
    }
    return label;
  }

  function forget(code) {
    const label = made.get(code);
    if (!label) return;
    label.removeFromParent();
    label.material.map.dispose();
    label.material.dispose();
    made.delete(code);
  }

  return {
    group,
    /**
     * Arată etichetele din jurul omului (x, z în m); se recalculează doar când omul s-a mutat
     * destul. `visible`: stratul etichetelor e pornit.
     */
    update(slots, x, z, visible = true) {
      group.visible = visible;
      if (!visible) return;
      if (last && Math.hypot(last.x - x, last.z - z) < 0.4) return;
      last = { x, z };
      const near = nearbySlots(slots, x, z);
      const shown = new Set(near.map((slot) => slot.code));
      for (const slot of near) sprite(slot).visible = true;
      for (const [code, label] of made) label.visible = shown.has(code);
      // cele departe nu mai țin textura (păstrăm câteva, pentru întoarceri)
      if (made.size > KEEP) {
        for (const code of [...made.keys()].filter((code) => !shown.has(code)).slice(0, made.size - KEEP)) forget(code);
      }
    },
    /** Fără etichete (plimbarea s-a oprit, altă configurație). */
    clear() {
      for (const code of [...made.keys()]) forget(code);
      last = null;
    },
    get count() {
      return made.size;
    },
    dispose() {
      this.clear();
      group.removeFromParent();
    },
  };
}
