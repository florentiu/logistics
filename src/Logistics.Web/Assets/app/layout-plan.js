import { ZONE_STYLES } from "../three/warehouse/palette.js";
import { rackColumns, rackFootprint } from "../three/warehouse/layout.js";
import { aisleOf, buildingColumns, rackFront } from "../three/warehouse/rules.js";
import { GRID, boundsOf } from "../three/warehouse/edit.js";
import { RACK_TYPES } from "../three/warehouse/rack-types.js";

// Planul depozitului văzut de sus, pentru editor (pages/layout.js): hala cu caroiajul de 1 m și
// stâlpii, zonele, rafturile (fața spre culoar îngroșată, coloanele, codul rândului, coloana 01),
// rampele pe pereți și echipamentele. SVG, cu unitatea 1 mm: x spre est, z (în jos) spre sud.
//
// Un clic alege un element (Shift: încă unul), tragerea mută ce e ales: elementele se mută pe loc,
// cu fixare la 10 cm și la marginile celorlalte rafturi și ale halei (Alt: fără), iar documentul se
// schimbă o singură dată, la sfârșit (onMove). Rotița face zoom unde e cursorul; tragerea pe fundal
// mută planul.

const SVG = "http://www.w3.org/2000/svg";
const MAGNET_PX = 8; // la cât de aproape (pe ecran) se lipește de o margine
const MAGNET_MAX = 300; // dar nu de mai departe de atât (mm), la orice zoom

const hex = (n) => `#${n.toString(16).padStart(6, "0")}`;
const esc = (text) => String(text).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);
const m = (mm) => (mm / 1000).toLocaleString("ro-RO", { maximumFractionDigits: 2 });

/**
 * @param {HTMLElement} host
 * @param {{ readOnly?: boolean, onSelect: (picked: { kind: string, id: string } | null, additive: boolean) => void,
 *           onMove: (ids: string[], dx: number, dz: number) => void }} options
 */
export function createPlan(host, { readOnly = false, onSelect, onMove }) {
  const svg = document.createElementNS(SVG, "svg");
  svg.classList.add("plan");
  svg.setAttribute("role", "img");
  svg.setAttribute("aria-label", "Planul depozitului, văzut de sus");
  svg.setAttribute("preserveAspectRatio", "xMidYMid meet");
  host.append(svg);

  let layout = null;
  let selected = new Set();
  let view = { x: -2000, y: -2000, w: 40000, h: 30000 };
  let gesture = null; // { type: "pan" | "drag", ... }
  let cursor = null;

  const setView = () => svg.setAttribute("viewBox", `${view.x} ${view.y} ${view.w} ${view.h}`);

  /** Un punct de pe ecran, în mm pe hală. */
  function toWorld(clientX, clientY) {
    const point = new DOMPoint(clientX, clientY).matrixTransform(svg.getScreenCTM().inverse());
    return { x: point.x, z: point.y };
  }

  const mmPerPixel = () => view.w / Math.max(1, svg.clientWidth || host.clientWidth || 1);

  // ---------- desenul ----------

  function rackSvg(rack, invalid, classes) {
    const f = rackFootprint(rack);
    const along = rack.rotation % 180 === 0;
    const cx = f.x + f.length / 2;
    const cz = f.z + f.width / 2;
    // liniile dintre coloane, în sistemul halei
    const lines = [];
    const columns = rackColumns(rack);
    const angle = (rack.rotation * Math.PI) / 180;
    const toHall = (lx) => ({ x: cx + lx * 1000 * Math.cos(angle), z: cz - lx * 1000 * Math.sin(angle) });
    const sorted = [...columns].sort((a, b) => a.center - b.center);
    for (const column of sorted.slice(1)) {
      const p = toHall(column.center - column.width / 2);
      lines.push(along ? `M${p.x} ${f.z}V${f.z + f.width}` : `M${f.x} ${p.z}H${f.x + f.length}`);
    }
    // fața spre culoar
    const front = { 0: [f.x, f.z, f.x + f.length, f.z], 180: [f.x, f.z + f.width, f.x + f.length, f.z + f.width], 90: [f.x, f.z, f.x, f.z + f.width], 270: [f.x + f.length, f.z, f.x + f.length, f.z + f.width] }[rack.rotation] ?? [f.x, f.z, f.x + f.length, f.z];
    const first = columns[0] ? toHall(columns[0].center) : { x: cx, z: cz };
    const size = Math.max(250, Math.min(rack.depth * 0.62, 1100));
    const color = classes.get(rack.storageClass)?.color;
    const label = Math.min(size * 0.55, 500);
    const type = RACK_TYPES[rack.type] ? rack.type : "pallet";
    return `<g class="plan-rack plan-rack-${type}${selected.has(rack.id) ? " is-selected" : ""}${invalid.has(rack.id) ? " is-invalid" : ""}" data-kind="rack" data-id="${esc(rack.id)}">
      <rect class="plan-rack-body" x="${f.x}" y="${f.z}" width="${f.length}" height="${f.width}"${color ? ` style="--class-color:${esc(color)}"` : ""}/>
      ${lines.length ? `<path class="plan-rack-bays" d="${lines.join("")}"/>` : ""}
      <line class="plan-rack-front" x1="${front[0]}" y1="${front[1]}" x2="${front[2]}" y2="${front[3]}"/>
      <text class="plan-rack-row" x="${cx}" y="${cz}" font-size="${size}">${esc(rack.row)}</text>
      ${columns.length > 1 ? `<text class="plan-rack-first" x="${first.x}" y="${first.z}" font-size="${label}">01</text>` : ""}
    </g>`;
  }

  function zoneSvg(zone, invalid) {
    const style = ZONE_STYLES[zone.kind] ?? ZONE_STYLES.custom;
    const fill = style.fill == null ? "none" : hex(style.fill);
    const edge = style.edge == null ? "#94a3b8" : hex(style.edge);
    const size = Math.max(250, Math.min(900, Math.min(zone.length, zone.width) * 0.3));
    return `<g class="plan-zone plan-zone-${esc(zone.kind)}${selected.has(zone.id) ? " is-selected" : ""}${invalid.has(zone.id) ? " is-invalid" : ""}" data-kind="zone" data-id="${esc(zone.id)}">
      <rect x="${zone.x}" y="${zone.z}" width="${zone.length}" height="${zone.width}" style="fill:${fill};stroke:${edge}"/>
      ${zone.name ? `<text class="plan-zone-name" x="${zone.x + zone.length / 2}" y="${zone.z + zone.width / 2}" font-size="${size}">${esc(zone.name)}</text>` : ""}
    </g>`;
  }

  function dockSvg(dock, invalid) {
    const b = boundsOf(layout, "dock", dock);
    const size = Math.min(500, Math.min(b.length, b.width) * 0.8);
    return `<g class="plan-dock${selected.has(dock.id) ? " is-selected" : ""}${invalid.has(dock.id) ? " is-invalid" : ""}" data-kind="dock" data-id="${esc(dock.id)}">
      <rect x="${b.x}" y="${b.z}" width="${b.length}" height="${b.width}"/>
      <text x="${b.x + b.length / 2}" y="${b.z + b.width / 2}" font-size="${size}">${esc(dock.number)}</text>
    </g>`;
  }

  function equipmentSvg(item, invalid) {
    const b = boundsOf(layout, "equipment", item);
    return `<g class="plan-equipment plan-equipment-${esc(item.kind)}${selected.has(item.id) ? " is-selected" : ""}${invalid.has(item.id) ? " is-invalid" : ""}" data-kind="equipment" data-id="${esc(item.id)}">
      <rect x="${b.x}" y="${b.z}" width="${b.length}" height="${b.width}"/>
      <text x="${b.x + b.length / 2}" y="${b.z + b.width / 2}" font-size="${Math.min(450, Math.max(b.length, b.width) * 0.06 + 250)}">${esc(item.name || item.kind)}</text>
    </g>`;
  }

  /** Desenează documentul: ce e ales și ce încalcă o regulă (id-urile lor). */
  function render(next, { selection = selected, invalid = new Set() } = {}) {
    layout = next;
    selected = new Set(selection);
    const { length: L, width: W } = layout.building;
    const classes = new Map(layout.storageClasses.map((c) => [c.id, c]));
    const margin = 12000;
    const aisle = aisleOf(layout);
    const fronts = layout.racks.filter((rack) => selected.has(rack.id)).map((rack) => {
      const a = rackFront(rack, aisle);
      return `<rect class="plan-aisle" x="${a.x}" y="${a.z}" width="${a.length}" height="${a.width}"/>`;
    });
    svg.innerHTML = `
      <defs>
        <pattern id="plan-grid" width="1000" height="1000" patternUnits="userSpaceOnUse"><path d="M1000 0H0V1000" class="plan-grid-line"/></pattern>
        <pattern id="plan-grid-5" width="5000" height="5000" patternUnits="userSpaceOnUse"><path d="M5000 0H0V5000" class="plan-grid-line is-major"/></pattern>
      </defs>
      <rect class="plan-ground" x="${-margin}" y="${-margin}" width="${L + 2 * margin}" height="${W + 2 * margin}" data-kind="ground"/>
      <rect class="plan-hall" x="0" y="0" width="${L}" height="${W}" data-kind="ground"/>
      <rect x="0" y="0" width="${L}" height="${W}" fill="url(#plan-grid)" pointer-events="none"/>
      <rect x="0" y="0" width="${L}" height="${W}" fill="url(#plan-grid-5)" pointer-events="none"/>
      <g class="plan-zones">${layout.zones.map((zone) => zoneSvg(zone, invalid)).join("")}</g>
      <g class="plan-columns" pointer-events="none">${buildingColumns(layout.building).map((c) => `<rect x="${c.x}" y="${c.z}" width="${c.length}" height="${c.width}"/>`).join("")}</g>
      <g class="plan-fronts" pointer-events="none">${fronts.join("")}</g>
      <g class="plan-racks">${layout.racks.map((rack) => rackSvg(rack, invalid, classes)).join("")}</g>
      <g class="plan-docks">${layout.docks.map((dock) => dockSvg(dock, invalid)).join("")}</g>
      <g class="plan-equipments">${layout.equipment.map((item) => equipmentSvg(item, invalid)).join("")}</g>
      <g class="plan-dimensions" pointer-events="none">
        <text x="${L / 2}" y="${-700}" font-size="650">${m(L)} m</text>
        <text x="${-700}" y="${W / 2}" font-size="650" transform="rotate(-90 ${-700} ${W / 2})">${m(W)} m</text>
        <text class="plan-north" x="${-700}" y="${-700}" font-size="650">N ↑</text>
      </g>`;
    setView();
  }

  /** Toată hala în fereastră. */
  function fit() {
    if (!layout) return;
    const { length: L, width: W } = layout.building;
    const pad = Math.max(L, W) * 0.06 + 1500;
    const box = { x: -pad, y: -pad, w: L + 2 * pad, h: W + 2 * pad };
    const aspect = (svg.clientWidth || 4) / (svg.clientHeight || 3);
    if (box.w / box.h > aspect) {
      const h = box.w / aspect;
      view = { x: box.x, y: box.y - (h - box.h) / 2, w: box.w, h };
    } else {
      const w = box.h * aspect;
      view = { x: box.x - (w - box.w) / 2, y: box.y, w, h: box.h };
    }
    setView();
  }

  function zoom(factor, around = { x: view.x + view.w / 2, z: view.y + view.h / 2 }) {
    const w = Math.min(2_000_000, Math.max(2000, view.w * factor));
    const k = w / view.w;
    view = { x: around.x - (around.x - view.x) * k, y: around.z - (around.z - view.y) * k, w, h: view.h * k };
    setView();
  }

  /** Mijlocul ferestrei, în mm (unde se pun elementele noi). */
  const center = () => ({ x: view.x + view.w / 2, z: view.y + view.h / 2 });

  // ---------- fixarea la tragere ----------

  function itemOf(kind, id) {
    const list = { rack: layout.racks, zone: layout.zones, dock: layout.docks, equipment: layout.equipment }[kind];
    return list?.find((item) => item.id === id);
  }

  /**
   * Cât se mută de fapt: la 10 cm, apoi lipit de marginile apropiate (rafturi, zone, hală), cel mult
   * 30 cm, și doar pe axa pe care omul chiar a mutat (o tragere spre est nu sare spre nord).
   */
  function snap(box, dx, dz, free) {
    if (free) return { dx: Math.round(dx), dz: Math.round(dz) };
    // pe o axă pe care omul n-a mutat (sub 3 px), elementul rămâne exact unde era, chiar și în afara grilei
    const still = 3 * mmPerPixel();
    let sx = Math.abs(dx) < still ? 0 : Math.round((box.x + dx) / GRID) * GRID - box.x;
    let sz = Math.abs(dz) < still ? 0 : Math.round((box.z + dz) / GRID) * GRID - box.z;
    const reach = Math.min(MAGNET_MAX, MAGNET_PX * mmPerPixel());
    const xs = [0, layout.building.length];
    const zs = [0, layout.building.width];
    for (const item of [...layout.racks, ...layout.zones]) {
      if (gesture.ids.includes(item.id)) continue;
      const b = item.length !== undefined && item.bays === undefined ? item : rackFootprint(item);
      xs.push(b.x, b.x + b.length);
      zs.push(b.z, b.z + b.width);
    }
    const nearest = (edges, values) => {
      let best = null;
      for (const edge of edges) {
        for (const value of values) {
          const d = value - edge;
          if (Math.abs(d) <= reach && (best === null || Math.abs(d) < Math.abs(best))) best = d;
        }
      }
      return best;
    };
    const ax = Math.abs(dx) > reach ? nearest([box.x + sx, box.x + box.length + sx], xs) : null;
    const az = Math.abs(dz) > reach ? nearest([box.z + sz, box.z + box.width + sz], zs) : null;
    if (ax !== null) sx += ax;
    if (az !== null) sz += az;
    return { dx: Math.round(sx), dz: Math.round(sz) };
  }

  function boundsOfAll(ids) {
    const boxes = ids.map((id) => {
      for (const kind of ["rack", "zone", "dock", "equipment"]) {
        const item = itemOf(kind, id);
        if (item) return boundsOf(layout, kind, item);
      }
      return null;
    }).filter(Boolean);
    const x = Math.min(...boxes.map((b) => b.x));
    const z = Math.min(...boxes.map((b) => b.z));
    return { x, z, length: Math.max(...boxes.map((b) => b.x + b.length)) - x, width: Math.max(...boxes.map((b) => b.z + b.width)) - z };
  }

  // ---------- mouse și atingere ----------

  function rememberCursor(event) {
    if (event.pointerType === "mouse") cursor = { x: event.clientX, y: event.clientY };
  }

  function onDown(event) {
    if (event.button !== 0 || !layout) return;
    rememberCursor(event);
    const target = event.target.closest("[data-id]");
    const start = toWorld(event.clientX, event.clientY);
    svg.setPointerCapture(event.pointerId);
    if (!target) {
      gesture = { type: "pan", start: { x: event.clientX, y: event.clientY }, view: { ...view }, moved: false };
      return;
    }
    const picked = { kind: target.dataset.kind, id: target.dataset.id };
    const additive = event.shiftKey;
    if (additive || !selected.has(picked.id)) onSelect(picked, additive);
    if (readOnly || additive) {
      gesture = null;
      return;
    }
    const ids = [...selected];
    gesture = {
      type: "drag",
      start,
      ids,
      box: boundsOfAll(ids),
      nodes: ids.map((id) => ({ node: svg.querySelector(`[data-id="${CSS.escape(id)}"]`), dock: itemOf("dock", id) })).filter((n) => n.node),
      dx: 0,
      dz: 0,
    };
  }

  function onMovePointer(event) {
    rememberCursor(event);
    if (!gesture) return;
    if (gesture.type === "pan") {
      const k = mmPerPixel();
      const dx = (event.clientX - gesture.start.x) * k;
      const dy = (event.clientY - gesture.start.y) * k;
      gesture.moved ||= Math.abs(dx) + Math.abs(dy) > 2 * k;
      view = { ...gesture.view, x: gesture.view.x - dx, y: gesture.view.y - dy };
      setView();
      return;
    }
    const at = toWorld(event.clientX, event.clientY);
    const { dx, dz } = snap(gesture.box, at.x - gesture.start.x, at.z - gesture.start.z, event.altKey);
    gesture.dx = dx;
    gesture.dz = dz;
    for (const { node, dock } of gesture.nodes) {
      // rampele alunecă doar pe peretele lor
      const [tx, tz] = dock ? (dock.wall === "N" || dock.wall === "S" ? [dx, 0] : [0, dz]) : [dx, dz];
      node.setAttribute("transform", `translate(${tx} ${tz})`);
    }
  }

  function onUp(event) {
    if (!gesture) return;
    const done = gesture;
    gesture = null;
    if (svg.hasPointerCapture(event.pointerId)) svg.releasePointerCapture(event.pointerId);
    if (done.type === "pan") {
      if (!done.moved) onSelect(null, false);
      return;
    }
    if (done.dx !== 0 || done.dz !== 0) onMove(done.ids, done.dx, done.dz);
  }

  function onWheel(event) {
    event.preventDefault();
    zoom(Math.exp(event.deltaY * 0.0015), toWorld(event.clientX, event.clientY));
  }

  svg.addEventListener("pointerdown", onDown);
  svg.addEventListener("pointermove", onMovePointer);
  svg.addEventListener("pointerup", onUp);
  svg.addEventListener("pointercancel", onUp);
  svg.addEventListener("pointerleave", () => { cursor = null; });
  svg.addEventListener("wheel", onWheel, { passive: false });
  // la altă mărime a ferestrei: aceeași scară și același mijloc (prima dată: toată hala)
  let size = { w: 0, h: 0 };
  const resize = new ResizeObserver(() => {
    const w = svg.clientWidth;
    const h = svg.clientHeight;
    if (!w || !h) return;
    if (!size.w) {
      size = { w, h };
      fit();
      return;
    }
    const k = view.w / size.w;
    const c = center();
    size = { w, h };
    view = { x: c.x - (w * k) / 2, y: c.z - (h * k) / 2, w: w * k, h: h * k };
    setView();
  });
  resize.observe(svg);

  return {
    render,
    fit,
    zoom,
    center,
    cursor: () => cursor && toWorld(cursor.x, cursor.y),
    dispose() {
      resize.disconnect();
      svg.remove();
    },
  };
}
