import type { CameraPresets } from '../three/warehouse/navigation/camera.ts'
import { frameStatsOf, frameText } from '../three/warehouse/frame-text.ts'
import { QUALITY } from '../three/warehouse/render/quality.ts'
import { createWarehouseView, type Layers } from '../three/warehouse/view.ts'
import { formatNumber } from '../ui/format.ts'
import { demoLayout, demoStock, scaleLayout, scaleStock, typesLayout, type DemoStock } from './demo-layout.ts'

// Pagina de probă a scenei depozitului (web/dev/depozit-3d.html, doar cu serverul Vite; nu intră în build): depozitul
// demo cu stoc la întâmplare, banda care merge, scannerul care citește din două în două secunde și camionul cu ușile
// deschise la rampă. Cu ?types=1, un depozit mic cu toate felurile de raft. Din adresă: ?view=dock, &heat=1,
// &textures=1, &grid=1, &q=C-, &click=x,y, ?walk=C-03-2, &seed=7 (același stoc), &quality=low, &perf=1, &still=1.
// Pentru măsurat desenul: ?racks=3000, un depozit generat cu atâtea rânduri (scaleLayout), și &boxes=…, câte locații
// au marfă (implicit, câte rânduri sunt); &spin=1 rotește camera încontinuu, ca scena să se deseneze la fiecare cadru.

const params = new URLSearchParams(location.search)
const info = document.getElementById('info')!
const sceneElement = document.getElementById('scene')!
const racks = Number(params.get('racks') ?? 0)
const warehouse = racks > 0 ? scaleLayout(racks) : params.has('types') ? typesLayout() : demoLayout()
const classes = new Map((warehouse.storageClasses ?? []).map((c) => [c.id, c.name]))
let stock: DemoStock = { occupied: [], blocked: [] }

const asked = params.get('quality')
const quality = asked && Object.hasOwn(QUALITY, asked) ? (asked as keyof typeof QUALITY) : undefined
const isPerspective = (name: string | null): name is keyof CameraPresets =>
  name === 'overview' || name === 'top' || name === 'racks' || name === 'dock'
const isLayer = (name: string | undefined): name is keyof Layers =>
  name === 'structure' || name === 'labels' || name === 'textures' || name === 'heat'

// ?quality=low: calitatea redusă a tabletelor (render/quality.ts), și pe calculator; ?grid=1: caroiajul de pe teren,
// ca în editor; ?perf=1: contorul de cadre, ca în Locații 3D
const view = createWarehouseView(sceneElement, {
  quality,
  grid: params.get('grid') === '1',
  measure: params.get('perf') === '1',
  onSelect(hit) {
    if (!hit) {
      info.textContent = ''
      return
    }
    if (hit.type === 'location') {
      const entry = stock.occupied.find((o) => o.code === hit.code)
      const state = stock.blocked.includes(hit.code) ? 'blocată' : entry ? `ocupată · ${classes.get(entry.storageClass)}` : 'liberă'
      info.textContent = `Locația ${hit.code} (rândul ${hit.slot.row}, coloana ${hit.slot.column}, nivelul ${hit.slot.level}): ${state}`
      return
    }
    info.textContent = hit.type === 'rack' ? `Rândul ${hit.row}` : `${hit.type}${'code' in hit ? ` ${hit.code}` : ''}${hit.id ? ` (${hit.id})` : ''}`
  },
})
let began = performance.now()
view.setLayout(warehouse)
const built = { layout: performance.now() - began, stock: 0 }

// ?seed=7: același stoc la fiecare încărcare (capturi de comparat între două variante)
const layout = view.layout!
stock =
  racks > 0
    ? scaleStock(layout, view.slots, Number(params.get('boxes') ?? racks))
    : demoStock(layout, view.slots, params.has('seed') ? seeded(Number(params.get('seed'))) : Math.random)
began = performance.now()
view.setStock(stock)
built.stock = performance.now() - began

// contorul: deasupra, ce s-a construit și cât a durat; dedesubt, memoria scriptului (doar unde browserul o spune)
if (params.get('perf') === '1') {
  const panel = document.createElement('p')
  panel.className = 'locations-perf'
  panel.setAttribute('aria-hidden', 'true') // pentru măsurat, nu pentru citit
  sceneElement.append(panel)
  const scene = [
    `${formatNumber(layout.racks.length)} rânduri · ${formatNumber(view.slots.length)} locații · ${formatNumber(stock.occupied.length)} cu marfă`,
    `construit în ${formatNumber(Math.round(built.layout))} ms, stocul în ${formatNumber(Math.round(built.stock))} ms`,
  ]
  const heap = () => (performance as Performance & { memory?: { usedJSHeapSize: number } }).memory?.usedJSHeapSize
  let shown: ReturnType<typeof frameStatsOf> | undefined
  view.onTick(() => {
    const stats = frameStatsOf(view)
    if (stats === shown) return
    shown = stats
    const used = heap()
    panel.textContent = [...scene, frameText(stats, view), ...(used ? [`memoria: ${formatNumber(Math.round(used / 1e6))} MB`] : [])].join('\n')
  })
}

const truck = view.showTruck('dock-1', { gantry: true })
truck?.setDoors(1)
truck?.setCutaway(true)
truck?.setGantry({ x: 0.78, z: 0, extend: 0 })

// banda merge și scannerul citește (scena se desenează încontinuu); cu ?still=1 stau, iar scena intră în repaus ca în
// Locații 3D (se desenează doar ce se schimbă)
const conveyor = view.equipment('conveyor-1')
let clock = 0
if (conveyor && 'advance' in conveyor && params.get('still') !== '1') {
  view.onTick((dt) => {
    conveyor.advance(dt * 2.75 * 1.4, { bridgeMoving: true })
    clock += dt
    conveyor.setScanning(clock % 2 < 0.28)
  })
}
const charger = view.equipment('charger-1')
if (charger && 'setCharging' in charger) charger.setCharging(true)

const pressed = (button: HTMLElement, on: boolean) => button.setAttribute('aria-pressed', String(on))

document.querySelector('.bar')!.addEventListener('click', (event) => {
  const button = (event.target as HTMLElement).closest('button')
  if (!button) return
  const { view: angle = null, layer } = button.dataset
  if (isPerspective(angle)) view.setPerspective(angle)
  if (isLayer(layer)) {
    const on = button.getAttribute('aria-pressed') !== 'true'
    pressed(button, on)
    view.setLayers({ [layer]: on })
  }
  if ('cutaway' in button.dataset) {
    const on = button.getAttribute('aria-pressed') !== 'true'
    pressed(button, on)
    truck?.setCutaway(on)
  }
})

const filterBy = (query: string) => view.setFilter(query ? view.slots.filter((s) => s.code.startsWith(query)).map((s) => s.code) : null)
document.getElementById('search')!.addEventListener('input', (event) => filterBy((event.target as HTMLInputElement).value.trim().toUpperCase()))

// din adresă: ?view=dock&structure=0&heat=1&textures=1&q=C-
const perspective = params.get('view')
if (isPerspective(perspective)) view.setPerspective(perspective, { instant: true })
for (const layer of ['structure', 'labels', 'textures', 'heat'] as const) {
  if (!params.has(layer)) continue
  const on = params.get(layer) === '1'
  view.setLayers({ [layer]: on })
  const button = document.querySelector<HTMLElement>(`[data-layer="${layer}"]`)
  if (button) pressed(button, on)
}
const query = params.get('q')
if (query) {
  filterBy(query.toUpperCase())
  const selected = params.get('select')
  if (selected) view.select(selected)
}

// ?spin=1: camera se rotește în jurul punctului privit, o tură în 16 s, ca la tras cu mouse-ul (contorul măsoară
// desenul în mișcare)
if (params.get('spin') === '1') {
  view.onTick((dt) => {
    const { position, target } = view.cameraState()
    const [x, y, z] = position as [number, number, number]
    const [tx, , tz] = target as [number, number, number]
    const turn = (dt * 2 * Math.PI) / 16
    const [dx, dz] = [x - tx, z - tz]
    view.restoreCamera({ position: [tx + dx * Math.cos(turn) + dz * Math.sin(turn), y, tz - dx * Math.sin(turn) + dz * Math.cos(turn)], target })
  })
}

// ?walk=A-03-2: plimbarea, în fața locației date (?walk=1: unde privește camera; ?walk=at:16,18,1.57: de la (x, z) în
// metri, cu fața la unghiul dat, în radiani, 0 = nord); ?turn=0.5: întoarce (rad)
const walk = params.get('walk')
if (walk) {
  if (walk.startsWith('at:')) {
    const [x, z, yaw] = walk.slice(3).split(',').map(Number)
    view.walk(true, { state: { x, z, yaw, pitch: 0 } })
  } else {
    if (walk !== '1') view.select(walk)
    view.walk(true)
  }
  const turn = params.get('turn')
  if (turn) {
    view.walkPress('turnLeft', true)
    window.setTimeout(() => view.walkPress('turnLeft', false), (Number(turn) / 1.9) * 1000)
  }
}

// ?click=700,450: un clic simulat în desen (x, y în pixeli), ca să se vadă ce alege
const click = params.get('click')
if (click) {
  const [x, y] = click.split(',').map(Number)
  const canvas = sceneElement.querySelector('canvas')!
  window.setTimeout(() => {
    const at = { clientX: x, clientY: y, bubbles: true, pointerType: 'mouse' }
    canvas.dispatchEvent(new PointerEvent('pointerdown', at))
    canvas.dispatchEvent(new PointerEvent('pointerup', at))
  }, 500)
}

Object.assign(window, { view }) // pentru consola browserului

/** Numere „la întâmplare”, dar aceleași pentru aceeași sămânță (mulberry32). */
function seeded(seed: number) {
  return () => {
    seed = (seed + 0x6d2b79f5) | 0
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed)
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296
  }
}
