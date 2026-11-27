import { createWarehouseView } from "../three/warehouse/view.js";
import { demoLayout, demoStock, typesLayout } from "../warehouse/demo.js";
import { mountPerfPanel, perfRequested } from "../app/perf-panel.js";

// Pagina de probă: depozitul demo cu stoc la întâmplare, banda care merge, scannerul care citește
// din două în două secunde și camionul cu ușile deschise la rampă. Cu ?types=1, un depozit mic cu
// toate felurile de raft (paletizare, polițe, consolă, stivuire la sol).

const params = new URLSearchParams(location.search);
const info = document.getElementById("info");
const layout = params.has("types") ? typesLayout() : demoLayout();
const classes = new Map(layout.storageClasses.map((c) => [c.id, c.name]));
let stock = { occupied: [], blocked: [] };

// ?quality=low: calitatea redusă a tabletelor (render/quality.js), și pe calculator; ?grid=1:
// caroiajul de pe teren, ca în editor; ?perf=1: contorul de cadre, ca în Locații 3D
const view = createWarehouseView(document.getElementById("scene"), {
  quality: params.get("quality") ?? undefined,
  grid: params.get("grid") === "1",
  measure: perfRequested(),
  onSelect(hit) {
    if (!hit) {
      info.textContent = "";
      return;
    }
    if (hit.type === "location") {
      const entry = stock.occupied.find((o) => o.code === hit.code);
      const state = stock.blocked.includes(hit.code) ? "blocată" : entry ? `ocupată · ${classes.get(entry.storageClass)}` : "liberă";
      info.textContent = `Locația ${hit.code} (rândul ${hit.slot.row}, coloana ${hit.slot.column}, nivelul ${hit.slot.level}): ${state}`;
      return;
    }
    info.textContent = hit.type === "rack" ? `Rândul ${hit.row}` : `${hit.type}${hit.code ? ` ${hit.code}` : ""}${hit.id ? ` (${hit.id})` : ""}`;
  },
});
view.setLayout(layout);
if (perfRequested()) mountPerfPanel(view, document.getElementById("scene"));
// ?seed=7: același stoc la fiecare încărcare (capturi de comparat între două variante)
stock = demoStock(view.layout, view.slots, params.has("seed") ? seeded(Number(params.get("seed"))) : Math.random);
view.setStock(stock);

const truck = view.showTruck("dock-1", { gantry: true });
truck?.setDoors(1);
truck?.setCutaway(true);
truck?.setGantry({ x: 0.78, z: 0, extend: 0 });

// banda merge și scannerul citește (scena se desenează încontinuu); cu ?still=1 stau, iar scena
// intră în repaus ca în Locații 3D (se desenează doar ce se schimbă)
const conveyor = view.equipment("conveyor-1");
let clock = 0;
if (params.get("still") !== "1") {
  view.onTick((dt) => {
    conveyor?.advance(dt * 2.75 * 1.4, { bridgeMoving: true });
    clock += dt;
    conveyor?.setScanning(clock % 2 < 0.28);
  });
}
view.equipment("charger-1")?.setCharging(true);

document.querySelector(".bar").addEventListener("click", (event) => {
  const button = event.target.closest("button");
  if (!button) return;
  if (button.dataset.view) view.setPerspective(button.dataset.view);
  if (button.dataset.layer) {
    const on = button.getAttribute("aria-pressed") !== "true";
    button.setAttribute("aria-pressed", on);
    view.setLayers({ [button.dataset.layer]: on });
  }
  if ("cutaway" in button.dataset) {
    const on = button.getAttribute("aria-pressed") !== "true";
    button.setAttribute("aria-pressed", on);
    truck?.setCutaway(on);
  }
});

document.getElementById("search").addEventListener("input", (event) => {
  const query = event.target.value.trim().toUpperCase();
  view.setFilter(query ? view.slots.filter((s) => s.code.startsWith(query)).map((s) => s.code) : null);
});

// din adresă: ?view=dock&structure=0&heat=1&textures=1&q=C-
if (params.has("view")) view.setPerspective(params.get("view"), { instant: true });
for (const layer of ["structure", "labels", "textures", "heat"]) {
  if (!params.has(layer)) continue;
  const on = params.get(layer) === "1";
  view.setLayers({ [layer]: on });
  document.querySelector(`[data-layer="${layer}"]`)?.setAttribute("aria-pressed", on);
}
if (params.has("q")) {
  const query = params.get("q").toUpperCase();
  view.setFilter(view.slots.filter((s) => s.code.startsWith(query)).map((s) => s.code));
  if (params.has("select")) view.select(params.get("select"));
}

// ?walk=A-03-2: plimbarea, în fața locației date (?walk=1: unde privește camera); ?turn=0.5: întoarce (rad)
if (params.has("walk")) {
  const code = params.get("walk");
  // ?walk=at:16,18,1.57: de la (x, z) în metri, cu fața la unghiul dat (rad; 0 = nord)
  if (code.startsWith("at:")) {
    const [x, z, yaw] = code.slice(3).split(",").map(Number);
    view.walk(true, { state: { x, z, yaw, pitch: 0 } });
  } else {
    if (code !== "1") view.select(code);
    view.walk(true);
  }
  if (params.has("turn")) {
    view.walkPress("turnLeft", true);
    setTimeout(() => view.walkPress("turnLeft", false), Number(params.get("turn")) / 1.9 * 1000);
  }
}

// ?click=700,450: un clic simulat în desen (x, y în pixeli), ca să se vadă ce alege
if (params.has("click")) {
  const [x, y] = params.get("click").split(",").map(Number);
  const canvas = document.querySelector("#scene canvas");
  setTimeout(() => {
    const at = { clientX: x, clientY: y, bubbles: true, pointerType: "mouse" };
    canvas.dispatchEvent(new PointerEvent("pointerdown", at));
    canvas.dispatchEvent(new PointerEvent("pointerup", at));
  }, 500);
}

window.view = view; // pentru consola browserului

/** Numere „la întâmplare”, dar aceleași pentru aceeași sămânță (mulberry32). */
function seeded(seed) {
  return () => {
    seed = (seed + 0x6d2b79f5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}
