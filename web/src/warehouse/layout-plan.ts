import { ZONE_STYLES } from '../three/warehouse/core/palette.ts'
import {
  boundsOf,
  buildingColumns,
  rackColumns,
  rackFootprint,
  type Area,
  type Layout,
  type LayoutDock,
  type LayoutEquipment,
  type LayoutRack,
  type LayoutZone,
} from './layout.ts'
import { GRID, type PickedKind } from './layout-edit.ts'
import { rackFront } from './layout-rules.ts'
import { RACK_TYPES } from './rack-types.ts'

// Planul depozitului văzut de sus, pentru editor (layout-page.tsx): hala cu caroiajul de 1 m și
// stâlpii, zonele, rafturile (fața spre culoar îngroșată, coloanele, codul rândului, coloana 01),
// rampele pe pereți și echipamentele. SVG, cu unitatea 1 mm: x spre est, z (în jos) spre sud.
//
// Un clic alege un element (Shift: încă unul), tragerea mută ce e ales: elementele se mută pe loc,
// cu fixare la 10 cm și la marginile celorlalte rafturi și ale halei (Alt: fără), iar documentul se
// schimbă o singură dată, la sfârșit (onMove). Rotița face zoom unde e cursorul; tragerea pe fundal
// mută planul. Planul e al celui care îl face: dispose() îl scoate din pagină.

const SVG = 'http://www.w3.org/2000/svg'
const MAGNET_PX = 8 // la cât de aproape (pe ecran) se lipește de o margine
const MAGNET_MAX = 300 // dar nu de mai departe de atât (mm), la orice zoom

const hex = (n: number) => `#${n.toString(16).padStart(6, '0')}`
const esc = (text: unknown) =>
  String(text).replace(/[&<>"']/g, (c) => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[c] ?? c)
const metersFormat = new Intl.NumberFormat('ro-RO', { maximumFractionDigits: 2 })
const m = (mm: number) => metersFormat.format(mm / 1000)

/** Ce s-a ales cu un clic: felul și id-ul elementului. */
export type PlanPick = { kind: PickedKind; id: string }

export type PlanOptions = {
  readOnly?: boolean
  /** Un clic pe un element (Shift: additive) sau pe fundal (null). */
  onSelect: (picked: PlanPick | null, additive: boolean) => void
  /** Elementele trase, cu cât s-au mutat (mm), la sfârșitul tragerii. */
  onMove: (ids: string[], dx: number, dz: number) => void
}

type View = { x: number; y: number; w: number; h: number }

/** Ce face omul cu mouse-ul (sau degetul) acum: mută planul sau trage elementele alese. */
type Gesture =
  | { type: 'pan'; start: { x: number; y: number }; view: View; moved: boolean }
  | { type: 'drag'; start: { x: number; z: number }; ids: string[]; box: Area; docks: Map<string, LayoutDock>; dx: number; dz: number }

export function createPlan(host: HTMLElement, { readOnly = false, onSelect, onMove }: PlanOptions) {
  const svg = document.createElementNS(SVG, 'svg')
  svg.classList.add('plan')
  svg.setAttribute('role', 'img')
  svg.setAttribute('aria-label', 'Planul depozitului, văzut de sus')
  svg.setAttribute('preserveAspectRatio', 'xMidYMid meet')
  host.append(svg)

  let layout: Layout | null = null
  let selected = new Set<string>()
  let view: View = { x: -2000, y: -2000, w: 40000, h: 30000 }
  let gesture: Gesture | null = null
  let cursor: { x: number; y: number } | null = null

  const setView = () => svg.setAttribute('viewBox', `${view.x} ${view.y} ${view.w} ${view.h}`)

  /** Un punct de pe ecran, în mm pe hală. */
  function toWorld(clientX: number, clientY: number) {
    const point = new DOMPoint(clientX, clientY).matrixTransform(svg.getScreenCTM()?.inverse())
    return { x: point.x, z: point.y }
  }

  const mmPerPixel = () => view.w / Math.max(1, svg.clientWidth || host.clientWidth || 1)

  // ---------- desenul ----------

  const classes = (states: { selected: boolean; invalid: boolean }) =>
    `${states.selected ? ' is-selected' : ''}${states.invalid ? ' is-invalid' : ''}`

  function rackSvg(rack: LayoutRack, invalid: Set<string>, colors: Map<string, string>) {
    const f = rackFootprint(rack)
    const along = rack.rotation % 180 === 0
    const cx = f.x + f.length / 2
    const cz = f.z + f.width / 2
    // liniile dintre coloane, în sistemul halei
    const lines: string[] = []
    const columns = rackColumns(rack)
    const angle = (rack.rotation * Math.PI) / 180
    const toHall = (lx: number) => ({ x: cx + lx * 1000 * Math.cos(angle), z: cz - lx * 1000 * Math.sin(angle) })
    const sorted = [...columns].sort((a, b) => a.center - b.center)
    for (const column of sorted.slice(1)) {
      const p = toHall(column.center - column.width / 2)
      lines.push(along ? `M${p.x} ${f.z}V${f.z + f.width}` : `M${f.x} ${p.z}H${f.x + f.length}`)
    }
    // fața spre culoar
    const front =
      rack.rotation === 180
        ? [f.x, f.z + f.width, f.x + f.length, f.z + f.width]
        : rack.rotation === 90
          ? [f.x, f.z, f.x, f.z + f.width]
          : rack.rotation === 270
            ? [f.x + f.length, f.z, f.x + f.length, f.z + f.width]
            : [f.x, f.z, f.x + f.length, f.z]
    const first = columns[0] ? toHall(columns[0].center) : { x: cx, z: cz }
    const size = Math.max(250, Math.min(rack.depth * 0.62, 1100))
    const color = rack.storageClass ? colors.get(rack.storageClass) : undefined
    const label = Math.min(size * 0.55, 500)
    const type = Object.hasOwn(RACK_TYPES, rack.type) ? rack.type : 'pallet'
    return `<g class="plan-rack plan-rack-${type}${classes({ selected: selected.has(rack.id), invalid: invalid.has(rack.id) })}" data-kind="rack" data-id="${esc(rack.id)}">
      <rect class="plan-rack-body" x="${f.x}" y="${f.z}" width="${f.length}" height="${f.width}"${color ? ` style="--class-color:${esc(color)}"` : ''}/>
      ${lines.length ? `<path class="plan-rack-bays" d="${lines.join('')}"/>` : ''}
      <line class="plan-rack-front" x1="${front[0]}" y1="${front[1]}" x2="${front[2]}" y2="${front[3]}"/>
      <text class="plan-rack-row" x="${cx}" y="${cz}" font-size="${size}">${esc(rack.row)}</text>
      ${columns.length > 1 ? `<text class="plan-rack-first" x="${first.x}" y="${first.z}" font-size="${label}">01</text>` : ''}
    </g>`
  }

  function zoneSvg(zone: LayoutZone, invalid: Set<string>) {
    const style: { fill: number | null; edge: number | null } = ZONE_STYLES[zone.kind as keyof typeof ZONE_STYLES] ?? ZONE_STYLES.custom
    const fill = style.fill == null ? 'none' : hex(style.fill)
    const edge = style.edge == null ? '#94a3b8' : hex(style.edge)
    const size = Math.max(250, Math.min(900, Math.min(zone.length, zone.width) * 0.3))
    return `<g class="plan-zone plan-zone-${esc(zone.kind)}${classes({ selected: selected.has(zone.id), invalid: invalid.has(zone.id) })}" data-kind="zone" data-id="${esc(zone.id)}">
      <rect x="${zone.x}" y="${zone.z}" width="${zone.length}" height="${zone.width}" style="fill:${fill};stroke:${edge}"/>
      ${zone.name ? `<text class="plan-zone-name" x="${zone.x + zone.length / 2}" y="${zone.z + zone.width / 2}" font-size="${size}">${esc(zone.name)}</text>` : ''}
    </g>`
  }

  function dockSvg(current: Layout, dock: LayoutDock, invalid: Set<string>) {
    const b = boundsOf(current, 'dock', dock)
    const size = Math.min(500, Math.min(b.length, b.width) * 0.8)
    return `<g class="plan-dock${classes({ selected: selected.has(dock.id), invalid: invalid.has(dock.id) })}" data-kind="dock" data-id="${esc(dock.id)}">
      <rect x="${b.x}" y="${b.z}" width="${b.length}" height="${b.width}"/>
      <text x="${b.x + b.length / 2}" y="${b.z + b.width / 2}" font-size="${size}">${esc(dock.number)}</text>
    </g>`
  }

  function equipmentSvg(current: Layout, item: LayoutEquipment, invalid: Set<string>) {
    const b = boundsOf(current, 'equipment', item)
    return `<g class="plan-equipment plan-equipment-${esc(item.kind)}${classes({ selected: selected.has(item.id), invalid: invalid.has(item.id) })}" data-kind="equipment" data-id="${esc(item.id)}">
      <rect x="${b.x}" y="${b.z}" width="${b.length}" height="${b.width}"/>
      <text x="${b.x + b.length / 2}" y="${b.z + b.width / 2}" font-size="${Math.min(450, Math.max(b.length, b.width) * 0.06 + 250)}">${esc(item.name || item.kind)}</text>
    </g>`
  }

  /** Desenează documentul: ce e ales și ce încalcă o regulă (id-urile lor). */
  function render(next: Layout, { selection, invalid }: { selection: Iterable<string>; invalid: Set<string> }) {
    layout = next
    selected = new Set(selection)
    const { length: L, width: W } = next.building
    const colors = new Map(next.storageClasses.map((c) => [c.id, c.color]))
    const margin = 12000
    const fronts = next.racks
      .filter((rack) => selected.has(rack.id))
      .map((rack) => {
        const a = rackFront(rack, next.minAisle)
        return `<rect class="plan-aisle" x="${a.x}" y="${a.z}" width="${a.length}" height="${a.width}"/>`
      })
    svg.innerHTML = `
      <defs>
        <pattern id="plan-grid" width="1000" height="1000" patternUnits="userSpaceOnUse"><path d="M1000 0H0V1000" class="plan-grid-line"/></pattern>
        <pattern id="plan-grid-5" width="5000" height="5000" patternUnits="userSpaceOnUse"><path d="M5000 0H0V5000" class="plan-grid-line is-major"/></pattern>
      </defs>
      <rect class="plan-ground" x="${-margin}" y="${-margin}" width="${L + 2 * margin}" height="${W + 2 * margin}" data-kind="ground"/>
      <rect class="plan-hall" x="0" y="0" width="${L}" height="${W}" data-kind="ground"/>
      <rect x="0" y="0" width="${L}" height="${W}" fill="url(#plan-grid)" pointer-events="none"/>
      <rect x="0" y="0" width="${L}" height="${W}" fill="url(#plan-grid-5)" pointer-events="none"/>
      <g class="plan-zones">${next.zones.map((zone) => zoneSvg(zone, invalid)).join('')}</g>
      <g class="plan-columns" pointer-events="none">${buildingColumns(next.building)
        .map((c) => `<rect x="${c.x}" y="${c.z}" width="${c.length}" height="${c.width}"/>`)
        .join('')}</g>
      <g class="plan-fronts" pointer-events="none">${fronts.join('')}</g>
      <g class="plan-racks">${next.racks.map((rack) => rackSvg(rack, invalid, colors)).join('')}</g>
      <g class="plan-docks">${next.docks.map((dock) => dockSvg(next, dock, invalid)).join('')}</g>
      <g class="plan-equipments">${next.equipment.map((item) => equipmentSvg(next, item, invalid)).join('')}</g>
      <g class="plan-dimensions" pointer-events="none">
        <text x="${L / 2}" y="${-700}" font-size="650">${m(L)} m</text>
        <text x="${-700}" y="${W / 2}" font-size="650" transform="rotate(-90 ${-700} ${W / 2})">${m(W)} m</text>
        <text class="plan-north" x="${-700}" y="${-700}" font-size="650">N ↑</text>
      </g>`
    setView()
  }

  /** Toată hala în fereastră. */
  function fit() {
    if (!layout) return
    const { length: L, width: W } = layout.building
    const pad = Math.max(L, W) * 0.06 + 1500
    const box = { x: -pad, y: -pad, w: L + 2 * pad, h: W + 2 * pad }
    const aspect = (svg.clientWidth || 4) / (svg.clientHeight || 3)
    if (box.w / box.h > aspect) {
      const h = box.w / aspect
      view = { x: box.x, y: box.y - (h - box.h) / 2, w: box.w, h }
    } else {
      const w = box.h * aspect
      view = { x: box.x - (w - box.w) / 2, y: box.y, w, h: box.h }
    }
    setView()
  }

  /** Mărește (factor < 1) sau micșorează, în jurul punctului dat (mm; implicit mijlocul ferestrei). */
  function zoom(factor: number, around = { x: view.x + view.w / 2, z: view.y + view.h / 2 }) {
    const w = Math.min(2_000_000, Math.max(2000, view.w * factor))
    const k = w / view.w
    view = { x: around.x - (around.x - view.x) * k, y: around.z - (around.z - view.y) * k, w, h: view.h * k }
    setView()
  }

  /** Mijlocul ferestrei, în mm (unde se pun elementele noi). */
  const center = () => ({ x: view.x + view.w / 2, z: view.y + view.h / 2 })

  // ---------- fixarea la tragere ----------

  function boxOf(current: Layout, id: string): Area | null {
    const rack = current.racks.find((item) => item.id === id)
    if (rack) return rackFootprint(rack)
    const zone = current.zones.find((item) => item.id === id)
    if (zone) return boundsOf(current, 'zone', zone)
    const dock = current.docks.find((item) => item.id === id)
    if (dock) return boundsOf(current, 'dock', dock)
    const item = current.equipment.find((each) => each.id === id)
    return item ? boundsOf(current, 'equipment', item) : null
  }

  /**
   * Cât se mută de fapt: la 10 cm, apoi lipit de marginile apropiate (rafturi, zone, hală), cel mult
   * 30 cm, și doar pe axa pe care omul chiar a mutat (o tragere spre est nu sare spre nord).
   */
  function snap(current: Layout, moving: string[], box: Area, dx: number, dz: number, free: boolean) {
    if (free) return { dx: Math.round(dx), dz: Math.round(dz) }
    // pe o axă pe care omul n-a mutat (sub 3 px), elementul rămâne exact unde era, chiar și în afara grilei
    const still = 3 * mmPerPixel()
    let sx = Math.abs(dx) < still ? 0 : Math.round((box.x + dx) / GRID) * GRID - box.x
    let sz = Math.abs(dz) < still ? 0 : Math.round((box.z + dz) / GRID) * GRID - box.z
    const reach = Math.min(MAGNET_MAX, MAGNET_PX * mmPerPixel())
    const xs = [0, current.building.length]
    const zs = [0, current.building.width]
    const edges: Area[] = [
      ...current.racks.filter((rack) => !moving.includes(rack.id)).map(rackFootprint),
      ...current.zones.filter((zone) => !moving.includes(zone.id)),
    ]
    for (const b of edges) {
      xs.push(b.x, b.x + b.length)
      zs.push(b.z, b.z + b.width)
    }
    const nearest = (ends: number[], values: number[]) => {
      let best: number | null = null
      for (const end of ends) {
        for (const value of values) {
          const d = value - end
          if (Math.abs(d) <= reach && (best === null || Math.abs(d) < Math.abs(best))) best = d
        }
      }
      return best
    }
    const ax = Math.abs(dx) > reach ? nearest([box.x + sx, box.x + box.length + sx], xs) : null
    const az = Math.abs(dz) > reach ? nearest([box.z + sz, box.z + box.width + sz], zs) : null
    if (ax !== null) sx += ax
    if (az !== null) sz += az
    return { dx: Math.round(sx), dz: Math.round(sz) }
  }

  /** Dreptunghiul care cuprinde elementele date (mm). */
  function boundsOfAll(current: Layout, ids: string[]): Area {
    const boxes = ids.flatMap((id) => boxOf(current, id) ?? [])
    const x = Math.min(...boxes.map((b) => b.x))
    const z = Math.min(...boxes.map((b) => b.z))
    return { x, z, length: Math.max(...boxes.map((b) => b.x + b.length)) - x, width: Math.max(...boxes.map((b) => b.z + b.width)) - z }
  }

  // ---------- mouse și atingere ----------

  function rememberCursor(event: PointerEvent) {
    if (event.pointerType === 'mouse') cursor = { x: event.clientX, y: event.clientY }
  }

  function onDown(event: PointerEvent) {
    if (event.button !== 0 || !layout) return
    rememberCursor(event)
    const target = (event.target as Element).closest<SVGElement>('[data-id]')
    const start = toWorld(event.clientX, event.clientY)
    svg.setPointerCapture(event.pointerId)
    if (!target) {
      gesture = { type: 'pan', start: { x: event.clientX, y: event.clientY }, view: { ...view }, moved: false }
      return
    }
    const picked = { kind: target.dataset.kind as PickedKind, id: target.dataset.id ?? '' }
    const additive = event.shiftKey
    if (additive || !selected.has(picked.id)) {
      onSelect(picked, additive)
      // alegerea e a paginii, care desenează din nou după; tragerea mută de acum elementul ales
      if (!additive) selected = new Set([picked.id])
    }
    if (readOnly || additive) {
      gesture = null
      return
    }
    const ids = [...selected]
    gesture = {
      type: 'drag',
      start,
      ids,
      box: boundsOfAll(layout, ids),
      docks: new Map(layout.docks.filter((dock) => ids.includes(dock.id)).map((dock) => [dock.id, dock])),
      dx: 0,
      dz: 0,
    }
  }

  function onMovePointer(event: PointerEvent) {
    rememberCursor(event)
    if (!gesture || !layout) return
    if (gesture.type === 'pan') {
      const k = mmPerPixel()
      const dx = (event.clientX - gesture.start.x) * k
      const dy = (event.clientY - gesture.start.y) * k
      gesture.moved ||= Math.abs(dx) + Math.abs(dy) > 2 * k
      view = { ...gesture.view, x: gesture.view.x - dx, y: gesture.view.y - dy }
      setView()
      return
    }
    const at = toWorld(event.clientX, event.clientY)
    const { dx, dz } = snap(layout, gesture.ids, gesture.box, at.x - gesture.start.x, at.z - gesture.start.z, event.altKey)
    gesture.dx = dx
    gesture.dz = dz
    // elementele trase, din desenul de acum (pagina îl poate face din nou după alegere)
    for (const id of gesture.ids) {
      const dock = gesture.docks.get(id)
      // rampele alunecă doar pe peretele lor
      const [tx, tz] = dock ? (dock.wall === 'N' || dock.wall === 'S' ? [dx, 0] : [0, dz]) : [dx, dz]
      svg.querySelector(`[data-id="${CSS.escape(id)}"]`)?.setAttribute('transform', `translate(${tx} ${tz})`)
    }
  }

  function onUp(event: PointerEvent) {
    if (!gesture) return
    const done = gesture
    gesture = null
    if (svg.hasPointerCapture(event.pointerId)) svg.releasePointerCapture(event.pointerId)
    if (done.type === 'pan') {
      if (!done.moved) onSelect(null, false)
      return
    }
    if (done.dx !== 0 || done.dz !== 0) onMove(done.ids, done.dx, done.dz)
  }

  function onWheel(event: WheelEvent) {
    event.preventDefault()
    zoom(Math.exp(event.deltaY * 0.0015), toWorld(event.clientX, event.clientY))
  }

  const onLeave = () => {
    cursor = null
  }

  svg.addEventListener('pointerdown', onDown)
  svg.addEventListener('pointermove', onMovePointer)
  svg.addEventListener('pointerup', onUp)
  svg.addEventListener('pointercancel', onUp)
  svg.addEventListener('pointerleave', onLeave)
  svg.addEventListener('wheel', onWheel, { passive: false })
  // la altă mărime a ferestrei: aceeași scară și același mijloc (prima dată: toată hala)
  let size = { w: 0, h: 0 }
  const resize = new ResizeObserver(() => {
    const w = svg.clientWidth
    const h = svg.clientHeight
    if (!w || !h) return
    if (!size.w) {
      size = { w, h }
      fit()
      return
    }
    const k = view.w / size.w
    const c = center()
    size = { w, h }
    view = { x: c.x - (w * k) / 2, y: c.z - (h * k) / 2, w: w * k, h: h * k }
    setView()
  })
  resize.observe(svg)

  return {
    render,
    fit,
    zoom,
    center,
    /** Unde e mouse-ul pe hală (mm), dacă e peste plan. */
    cursor: () => (cursor ? toWorld(cursor.x, cursor.y) : null),
    dispose() {
      resize.disconnect()
      svg.removeEventListener('pointerdown', onDown)
      svg.removeEventListener('pointermove', onMovePointer)
      svg.removeEventListener('pointerup', onUp)
      svg.removeEventListener('pointercancel', onUp)
      svg.removeEventListener('pointerleave', onLeave)
      svg.removeEventListener('wheel', onWheel)
      svg.remove()
    },
  }
}

export type Plan = ReturnType<typeof createPlan>
