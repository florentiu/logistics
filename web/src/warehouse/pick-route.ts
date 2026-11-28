import { MM, dockFrame, rackToWorld, walkObstacles, type Layout, type Slot } from './layout.ts'

// Traseul de culegere al unui stivuitor: pe unde merge printre rafturi, în ce ordine trece pe la
// locațiile unei liste și cât durează. Hala se împarte într-o grilă (celule de cel puțin 25 cm);
// rafturile, stâlpii și echipamentele, lățite cu jumătate din stivuitor, nu se pot traversa.
// Distanțele dintre opriri vin din drumurile prin grilă (Dijkstra din fiecare oprire), ordinea
// cea mai scurtă din „cel mai apropiat următor” îmbunătățit cu 2-opt (pornind și din ordinea
// listei, ca rezultatul să nu fie niciodată mai lung decât ea), iar drumul desenat e îndreptat
// (de la un punct, cât de departe se vede liber). Funcțiile sunt pure (fără three.js, fără DOM).
//
// const route = planRoute(layout, slots, lines);  // lines: [{ index, location, … }], în ordinea listei
// route.plans.short / route.plans.list: { order, legs, distance, time }
// const timeline = buildTimeline(route, route.plans.short); poseAt(timeline, t)

/** Stivuitorul: viteze, timpi și cât ocupă (pentru estimări și pentru desen). */
export const FORKLIFT = {
  speed: 1.6, // m/s, prin culoare (cu încetinirile din viraje)
  lift: 0.35, // m/s, furcile în sus și în jos
  turn: 4, // s la fiecare raft: întors spre raft și înapoi
  handle: 15, // s pe rând: luatul mărfii de pe raft
  clearance: 0.55, // m: jumătate din lățimea lui, cu puțin loc
  rest: 0.25, // m: furcile, jos
}

const SQRT2 = Math.SQRT2
const MAX_CELLS = 220_000

/** Un punct pe podea (m). */
export type Point = { x: number; z: number }

/** Grila halei: celulele libere pentru stivuitor (blocked[i] = 1 dacă nu încape acolo). */
export type Grid = {
  L: number
  W: number
  cell: number
  nx: number
  nz: number
  blocked: Uint8Array
  /** Celula punctului (x, z), cea de la margine dacă e în afara halei. */
  at: (x: number, z: number) => number
  center: (index: number) => Point
  free: (x: number, z: number) => boolean
}

/** Un rând al listei de cules, cât îi trebuie traseului: poziția lui în listă și locația (null: fără stoc). */
export type RouteLine = { index: number; location: string | null }

/** O oprire: locația, punctul din culoar de unde se ia marfa, înălțimea locației (m) și rândurile luate acolo. */
export type Stop<L extends RouteLine = RouteLine> = { code: string; slot: Slot; point: Point; height: number; lines: L[] }

/** Un rând din afara traseului: fără stoc, cu o locație care nu e pe plan sau unde stivuitorul nu ajunge. */
export type Skipped<L extends RouteLine = RouteLine> = { line: L; reason: 'missing' | 'off-plan' | 'unreachable' }

/** O bucată de drum, între două opriri (indici în stops; -1 e plecarea și întoarcerea): punctele și lungimea (m). */
export type Leg = { from: number; to: number; points: Point[]; length: number }

/** Un plan: ordinea opririlor (indici în stops), drumurile, distanța (m) și timpul estimat (s). */
export type Plan = { order: number[]; legs: Leg[]; distance: number; time: number }

/** Planurile: în ordinea listei și cel mai scurt. */
export type PlanName = 'list' | 'short'

export type Route<L extends RouteLine = RouteLine> = {
  /** De unde pleacă stivuitorul și unde se întoarce. */
  start: Point & { name: string }
  stops: Stop<L>[]
  skipped: Skipped<L>[]
  plans: Record<PlanName, Plan>
  grid: Grid
}

/** Grila halei, cu ce nu se traversează lățit cu `clearance` (m); `cell`: latura celulei (m), altfel cât încape. */
export function floorGrid(layout: Layout, { clearance = FORKLIFT.clearance, cell = null }: { clearance?: number; cell?: number | null } = {}): Grid {
  const L = layout.building.length * MM
  const W = layout.building.width * MM
  const size = cell ?? Math.max(0.25, Math.sqrt((L * W) / MAX_CELLS))
  const nx = Math.max(1, Math.ceil(L / size))
  const nz = Math.max(1, Math.ceil(W / size))
  const blocked = new Uint8Array(nx * nz)

  // pereții halei
  for (let j = 0; j < nz; j++) {
    for (let i = 0; i < nx; i++) {
      const x = (i + 0.5) * size
      const z = (j + 0.5) * size
      if (x < clearance || z < clearance || x > L - clearance || z > W - clearance) blocked[j * nx + i] = 1
    }
  }
  // ce nu se traversează, lățit cu jumătate din stivuitor
  for (const o of walkObstacles(layout)) {
    const minX = o.minX - clearance
    const maxX = o.maxX + clearance
    const minZ = o.minZ - clearance
    const maxZ = o.maxZ + clearance
    const i0 = Math.max(0, Math.floor(minX / size))
    const i1 = Math.min(nx - 1, Math.floor(maxX / size))
    const j0 = Math.max(0, Math.floor(minZ / size))
    const j1 = Math.min(nz - 1, Math.floor(maxZ / size))
    for (let j = j0; j <= j1; j++) {
      const z = (j + 0.5) * size
      if (z <= minZ || z >= maxZ) continue
      for (let i = i0; i <= i1; i++) {
        const x = (i + 0.5) * size
        if (x > minX && x < maxX) blocked[j * nx + i] = 1
      }
    }
  }

  const at = (x: number, z: number) => {
    const i = Math.min(nx - 1, Math.max(0, Math.floor(x / size)))
    const j = Math.min(nz - 1, Math.max(0, Math.floor(z / size)))
    return j * nx + i
  }
  const inside = (x: number, z: number) => x >= 0 && z >= 0 && x <= L && z <= W
  return {
    L,
    W,
    cell: size,
    nx,
    nz,
    blocked,
    at,
    center: (index) => ({ x: ((index % nx) + 0.5) * size, z: (Math.floor(index / nx) + 0.5) * size }),
    free: (x, z) => inside(x, z) && !blocked[at(x, z)],
  }
}

/** Cea mai apropiată celulă liberă de (x, z) (căutare în lățime); -1 dacă nu e niciuna până la `reach` m. */
export function nearestFreeCell(grid: Grid, x: number, z: number, reach = 4) {
  const start = grid.at(x, z)
  if (!grid.blocked[start]) return start
  const limit = Math.ceil(reach / grid.cell)
  const si = start % grid.nx
  const sj = Math.floor(start / grid.nx)
  let best = -1
  let bestDistance = Infinity
  for (let r = 1; r <= limit && best < 0; r++) {
    for (let j = sj - r; j <= sj + r; j++) {
      for (let i = si - r; i <= si + r; i++) {
        if (Math.max(Math.abs(i - si), Math.abs(j - sj)) !== r) continue // doar inelul
        if (i < 0 || j < 0 || i >= grid.nx || j >= grid.nz) continue
        const index = j * grid.nx + i
        if (grid.blocked[index]) continue
        const c = grid.center(index)
        const d = Math.hypot(c.x - x, c.z - z)
        if (d < bestDistance) {
          bestDistance = d
          best = index
        }
      }
    }
  }
  return best
}

/** Pașii din grilă: pe orizontală, pe verticală și pe diagonală (cu lungimea lor, în celule). */
const STEPS: [di: number, dj: number, step: number][] = [
  [1, 0, 1],
  [-1, 0, 1],
  [0, 1, 1],
  [0, -1, 1],
  [1, 1, SQRT2],
  [1, -1, SQRT2],
  [-1, 1, SQRT2],
  [-1, -1, SQRT2],
]

/**
 * Distanța (în celule) de la celula `from` la toate celelalte, pe 8 direcții, fără tăiat colțurile
 * obstacolelor. Infinity: nu se ajunge. `out`: tabloul de refolosit (mărimea grilei).
 */
export function distanceField(grid: Grid, from: number, out: Float32Array | null = null) {
  const { nx, nz, blocked } = grid
  const n = nx * nz
  const dist = out ?? new Float32Array(n)
  dist.fill(Infinity)
  if (from < 0 || blocked[from]) return dist
  // un heap binar pe tablouri: celula și distanța ei
  let heapCells = new Int32Array(1024)
  let heapCosts = new Float32Array(1024)
  let size = 0
  const push = (cell: number, cost: number) => {
    if (size === heapCells.length) {
      const cells = new Int32Array(size * 2)
      cells.set(heapCells)
      heapCells = cells
      const costs = new Float32Array(size * 2)
      costs.set(heapCosts)
      heapCosts = costs
    }
    let i = size++
    while (i > 0) {
      const parent = (i - 1) >> 1
      if (heapCosts[parent] <= cost) break
      heapCells[i] = heapCells[parent]
      heapCosts[i] = heapCosts[parent]
      i = parent
    }
    heapCells[i] = cell
    heapCosts[i] = cost
  }
  const pop = () => {
    const top = heapCells[0]
    const lastCell = heapCells[--size]
    const lastCost = heapCosts[size]
    let i = 0
    for (;;) {
      let child = 2 * i + 1
      if (child >= size) break
      if (child + 1 < size && heapCosts[child + 1] < heapCosts[child]) child++
      if (heapCosts[child] >= lastCost) break
      heapCells[i] = heapCells[child]
      heapCosts[i] = heapCosts[child]
      i = child
    }
    heapCells[i] = lastCell
    heapCosts[i] = lastCost
    return top
  }

  dist[from] = 0
  push(from, 0)
  while (size > 0) {
    const cost = heapCosts[0]
    const cell = pop()
    if (cost > dist[cell]) continue // o intrare veche
    const ci = cell % nx
    const cj = (cell - ci) / nx
    for (const [di, dj, step] of STEPS) {
      const i = ci + di
      const j = cj + dj
      if (i < 0 || j < 0 || i >= nx || j >= nz) continue
      const next = j * nx + i
      if (blocked[next]) continue
      if (di && dj && (blocked[cj * nx + i] || blocked[j * nx + ci])) continue // colțul
      const through = cost + step
      if (through < dist[next]) {
        dist[next] = through
        push(next, through)
      }
    }
  }
  return dist
}

/** Se vede liber de la a la b (m)? Verificat din sfert în sfert de celulă. */
function clear(grid: Grid, a: Point, b: Point) {
  const length = Math.hypot(b.x - a.x, b.z - a.z)
  const steps = Math.max(1, Math.ceil(length / (grid.cell / 4)))
  for (let s = 1; s < steps; s++) {
    const t = s / steps
    if (!grid.free(a.x + (b.x - a.x) * t, a.z + (b.z - a.z) * t)) return false
  }
  return true
}

/**
 * Drumul de la sursa câmpului (distanța 0) la celula `to`, ca puncte (m), îndreptat: din fiecare
 * punct, direct la cel mai depărtat punct al drumului care se vede liber. null: nu se ajunge.
 */
export function pathTo(grid: Grid, field: Float32Array, to: number): Point[] | null {
  if (to < 0 || !Number.isFinite(field[to])) return null
  const { nx, nz, blocked } = grid
  const cells = [to]
  let cell = to
  while (field[cell] > 0) {
    const ci = cell % nx
    const cj = (cell - ci) / nx
    let best = -1
    let bestCost = field[cell]
    for (const [di, dj] of STEPS) {
      const i = ci + di
      const j = cj + dj
      if (i < 0 || j < 0 || i >= nx || j >= nz) continue
      const next = j * nx + i
      if (blocked[next] || field[next] >= bestCost) continue
      if (di && dj && (blocked[cj * nx + i] || blocked[j * nx + ci])) continue
      best = next
      bestCost = field[next]
    }
    if (best < 0) break
    cells.push(best)
    cell = best
  }
  cells.reverse() // de la sursă la țintă
  const raw = cells.map((c) => grid.center(c))
  const points = [raw[0]]
  let from = 0
  while (from < raw.length - 1) {
    let next = raw.length - 1
    while (next > from + 1 && !clear(grid, raw[from], raw[next])) next--
    points.push(raw[next])
    from = next
  }
  return points
}

export const pathLength = (points: Point[]) =>
  points.reduce((sum, p, i) => (i ? sum + Math.hypot(p.x - points[i - 1].x, p.z - points[i - 1].z) : 0), 0)

/**
 * De unde pleacă stivuitorul și unde aduce marfa: zona de expediere (altfel cea de pregătire, altfel
 * prima rampă, din fața ușii; altfel mijlocul halei), în m.
 */
export function routeStart(layout: Pick<Layout, 'zones' | 'docks' | 'building'>): Point & { name: string } {
  const zone = ['dispatch', 'staging'].map((kind) => layout.zones.find((z) => z.kind === kind)).find(Boolean)
  if (zone)
    return {
      x: (zone.x + zone.length / 2) * MM,
      z: (zone.z + zone.width / 2) * MM,
      name: zone.name || (zone.kind === 'dispatch' ? 'Expediere' : 'Pregătire'),
    }
  const dock = layout.docks[0]
  if (dock) {
    const at = rackToWorld(dockFrame(dock, layout.building), -3, 0) // 3 m în hală, din fața ușii
    return { ...at, name: dock.name ?? `Rampa ${dock.number}` }
  }
  return { x: (layout.building.length * MM) / 2, z: (layout.building.width * MM) / 2, name: 'Mijlocul halei' }
}

/** Punctul din culoar din fața unei locații, de unde se ia marfa (m): la jumătatea culoarului, cel mult 1,4 m de raft. */
export function pickPoint(slot: Pick<Slot, 'x' | 'z' | 'angle' | 'depth'>, aisle = 2.5): Point {
  const out = slot.depth / 2 + Math.min(1.4, aisle / 2)
  return { x: slot.x - Math.sin(slot.angle) * out, z: slot.z - Math.cos(slot.angle) * out }
}

/** Lungimea unui drum care trece prin opriri în ordinea dată, plecând și întorcându-se la 0 (matricea are 0 = plecarea). */
function tourLength(matrix: number[][], order: number[]) {
  let sum = 0
  let at = 0
  for (const stop of order) {
    sum += matrix[at][stop]
    at = stop
  }
  return sum + matrix[at][0]
}

/** 2-opt pe un drum cu capetele fixe (plecarea și întoarcerea): întoarce bucăți cât timp drumul se scurtează. */
function twoOpt(matrix: number[][], order: number[]) {
  const tour = [0, ...order, 0]
  let better = true
  for (let pass = 0; better && pass < 50; pass++) {
    better = false
    for (let i = 1; i < tour.length - 2; i++) {
      for (let k = i + 1; k < tour.length - 1; k++) {
        const before = matrix[tour[i - 1]][tour[i]] + matrix[tour[k]][tour[k + 1]]
        const after = matrix[tour[i - 1]][tour[k]] + matrix[tour[i]][tour[k + 1]]
        if (after < before - 1e-6) {
          for (let a = i, b = k; a < b; a++, b--) [tour[a], tour[b]] = [tour[b], tour[a]]
          better = true
        }
      }
    }
  }
  return tour.slice(1, -1)
}

/** Cel mai apropiat următor, de la plecare. */
function nearestNeighbor(matrix: number[][], count: number) {
  const left = new Set(Array.from({ length: count }, (_, i) => i + 1))
  const order: number[] = []
  let at = 0
  while (left.size) {
    let best = -1
    for (const stop of left) if (best < 0 || matrix[at][stop] < matrix[at][best]) best = stop
    order.push(best)
    left.delete(best)
    at = best
  }
  return order
}

/** Cât durează o oprire (s): întorsul, furcile până la locație și înapoi, luatul fiecărui rând. */
export function stopTime(stop: Pick<Stop, 'height' | 'lines'>) {
  const lift = Math.max(0, stop.height + 0.1 - FORKLIFT.rest)
  return FORKLIFT.turn + (2 * lift) / FORKLIFT.lift + FORKLIFT.handle * stop.lines.length
}

/**
 * Traseul unei liste de culegere: rândurile, în ordinea listei, pe locațiile configurației (slots, din layoutSlots).
 * În order și legs, opririle sunt indici în stops; -1 e plecarea (și întoarcerea).
 */
export function planRoute<L extends RouteLine>(
  layout: Layout,
  slots: Slot[],
  lines: L[],
  { clearance = FORKLIFT.clearance }: { clearance?: number } = {},
): Route<L> {
  const grid = floorGrid(layout, { clearance })
  const byCode = new Map(slots.map((slot) => [slot.code, slot]))
  const aisle = layout.minAisle * MM
  const start = routeStart(layout)
  const startCell = nearestFreeCell(grid, start.x, start.z, 8)

  // opririle: o locație o dată (cu toate rândurile ei), în ordinea în care apare prima dată pe listă
  const stops: Stop<L>[] = []
  const cells: number[] = []
  const skipped: Skipped<L>[] = []
  const byStop = new Map<string, Stop<L>>()
  for (const line of lines) {
    if (!line.location) {
      skipped.push({ line, reason: 'missing' })
      continue
    }
    const slot = byCode.get(line.location)
    if (!slot) {
      skipped.push({ line, reason: 'off-plan' })
      continue
    }
    const known = byStop.get(line.location)
    if (known) {
      known.lines.push(line)
      continue
    }
    const point = pickPoint(slot, aisle)
    const cell = nearestFreeCell(grid, point.x, point.z, 3)
    if (cell < 0) {
      skipped.push({ line, reason: 'unreachable' })
      continue
    }
    const stop = { code: slot.code, slot, point: grid.center(cell), height: slot.type === 'floor' ? 0 : slot.y, lines: [line] }
    byStop.set(slot.code, stop)
    stops.push(stop)
    cells.push(cell)
  }

  // distanțele: Dijkstra din plecare și din fiecare oprire (0 = plecarea, i + 1 = oprirea i)
  const sources = [startCell, ...cells]
  const n = sources.length
  const field = new Float32Array(grid.nx * grid.nz)
  const matrix = Array.from({ length: n }, () => new Array<number>(n).fill(Infinity))
  for (let a = 0; a < n; a++) {
    distanceField(grid, sources[a], field)
    for (let b = 0; b < n; b++) matrix[a][b] = field[sources[b]] * grid.cell
  }
  // ce nu se leagă de plecare nu se poate culege (alt colț al halei, închis de rafturi)
  const cut = new Set<number>()
  for (let i = 1; i < n; i++) if (!Number.isFinite(matrix[0][i]) || !Number.isFinite(matrix[i][0])) cut.add(i)
  if (startCell < 0) for (let i = 1; i < n; i++) cut.add(i)
  for (const i of [...cut].sort((a, b) => b - a)) {
    for (const line of stops[i - 1].lines) skipped.push({ line, reason: 'unreachable' })
  }
  const keep = Array.from({ length: n - 1 }, (_, i) => i + 1).filter((i) => !cut.has(i))
  const reached = keep.map((i) => stops[i - 1])
  const reachedCells = [startCell, ...keep.map((i) => sources[i])]
  const m = [0, ...keep].map((a) => [0, ...keep].map((b) => matrix[a][b]))

  // ordinea listei și cea scurtă (din cel mai apropiat următor și din ordinea listei, cea mai bună)
  const listOrder = reached.map((_, i) => i + 1)
  const candidates = [twoOpt(m, nearestNeighbor(m, reached.length)), twoOpt(m, listOrder)]
  const shortOrder = candidates.reduce((best, order) => (tourLength(m, order) < tourLength(m, best) - 1e-6 ? order : best), listOrder)

  // drumurile desenate, pentru amândouă: un câmp din fiecare sursă, refolosit de ambele ordini
  const orders: Record<PlanName, number[]> = { list: listOrder, short: shortOrder }
  const legs: Record<PlanName, Leg[]> = { list: [], short: [] }
  const wanted = new Map<number, { name: PlanName; k: number; to: number }[]>() // sursa → drumurile care pleacă din ea
  for (const name of ['list', 'short'] as const) {
    const tour = [0, ...orders[name], 0]
    for (let k = 0; k < tour.length - 1; k++) {
      const from = tour[k]
      wanted.set(from, [...(wanted.get(from) ?? []), { name, k, to: tour[k + 1] }])
    }
  }
  for (const [from, list] of wanted) {
    distanceField(grid, reachedCells[from], field)
    for (const { name, k, to } of list) {
      const points = from === to ? [grid.center(reachedCells[from])] : (pathTo(grid, field, reachedCells[to]) ?? [])
      legs[name][k] = { from: from - 1, to: to - 1, points, length: pathLength(points) }
    }
  }

  const plan = (name: PlanName): Plan => {
    const distance = legs[name].reduce((sum, leg) => sum + leg.length, 0)
    const handling = orders[name].reduce((sum, i) => sum + stopTime(reached[i - 1]), 0)
    return { order: orders[name].map((i) => i - 1), legs: legs[name], distance, time: distance / FORKLIFT.speed + handling }
  }

  return {
    start: { ...start, ...(startCell >= 0 ? grid.center(startCell) : start) },
    stops: reached,
    skipped,
    plans: { list: plan('list'), short: plan('short') },
    grid,
  }
}

/**
 * Pozițiile tuturor rândurilor listei în ordinea unui plan (cum le primește serverul): rândurile fiecărei opriri (în
 * ordinea lor din listă), apoi cele fără oprire (lipsă, nu sunt pe plan, nu se ajunge la ele), ca înainte.
 */
export function lineOrder<L extends RouteLine>(lines: L[], route: Route<L>, plan: Plan) {
  const order = plan.order.flatMap((i) => route.stops[i].lines.map((line) => line.index))
  const taken = new Set(order)
  return [...order, ...lines.map((line) => line.index).filter((index) => !taken.has(index))]
}

// ---------- mersul în timp: pentru desen ----------

/** Unghiul y al stivuitorului (furcile spre +x în sistemul lui) când merge spre (dx, dz). */
export const headingOf = (dx: number, dz: number) => Math.atan2(-dz, dx)

/** Unghiul y cu furcile spre raftul locației (fața raftului e spre -z în sistemul lui). */
export const facingOf = (slot: Pick<Slot, 'angle'>) => slot.angle - Math.PI / 2

function turnBetween(a: number, b: number, t: number) {
  let d = (b - a) % (2 * Math.PI)
  if (d > Math.PI) d -= 2 * Math.PI
  if (d < -Math.PI) d += 2 * Math.PI
  return a + d * t
}

/** Un drum, în timp: începutul și sfârșitul (s) și lungimile cumulate ale punctelor lui (m). */
type DriveStep = { kind: 'drive'; start: number; end: number; leg: Leg; marks: number[]; index: number }

/** O oprire, în timp: începutul și sfârșitul (s), numărul ei în plan și cât durează întorsul, furcile și luatul. */
export type StopStep<L extends RouteLine = RouteLine> = {
  kind: 'stop'
  start: number
  end: number
  stop: Stop<L>
  number: number
  phases: { turn: number; lift: number; handle: number }
}

export type Timeline<L extends RouteLine = RouteLine> = { steps: (DriveStep | StopStep<L>)[]; duration: number; start: Point }

/**
 * Mersul pas cu pas al unui plan: drumurile (la viteza stivuitorului) și opririle (întors spre
 * raft, furcile sus, luatul, furcile jos, întors înapoi), cu începutul și sfârșitul fiecăruia (s).
 */
export function buildTimeline<L extends RouteLine>(route: Route<L>, plan: Plan): Timeline<L> {
  const steps: Timeline<L>['steps'] = []
  let t = 0
  plan.legs.forEach((leg, k) => {
    const duration = leg.length / FORKLIFT.speed
    // lungimile cumulate, pentru poziția după distanța parcursă
    const marks = [0]
    for (let i = 1; i < leg.points.length; i++)
      marks.push(marks[i - 1] + Math.hypot(leg.points[i].x - leg.points[i - 1].x, leg.points[i].z - leg.points[i - 1].z))
    steps.push({ kind: 'drive', start: t, end: t + duration, leg, marks, index: k })
    t += duration
    if (leg.to < 0) return // înapoi la plecare
    const stop = route.stops[leg.to]
    const lift = Math.max(0, stop.height + 0.1 - FORKLIFT.rest) / FORKLIFT.lift
    const handle = FORKLIFT.handle * stop.lines.length
    const half = FORKLIFT.turn / 2
    steps.push({ kind: 'stop', start: t, end: t + stopTime(stop), stop, number: k + 1, phases: { turn: half, lift, handle } })
    t += stopTime(stop)
  })
  return { steps, duration: t, start: route.start }
}

/** Unde e pe drum, după distanța parcursă (m), și încotro merge (netezit pe 0,8 m, ca să nu se smucească în colțuri). */
function along(step: DriveStep, s: number): Point & { heading: number | null } {
  const { points } = step.leg
  const { marks } = step
  const at = (d: number) => {
    const dd = Math.min(Math.max(d, 0), marks[marks.length - 1])
    let i = 1
    while (i < marks.length - 1 && marks[i] < dd) i++
    const a = points[i - 1] ?? points[0]
    const b = points[i] ?? a
    const span = (marks[i] ?? 0) - (marks[i - 1] ?? 0)
    const f = span > 0 ? (dd - marks[i - 1]) / span : 0
    return { x: a.x + (b.x - a.x) * f, z: a.z + (b.z - a.z) * f }
  }
  const p = at(s)
  const back = at(s - 0.4)
  const ahead = at(s + 0.4)
  const dx = ahead.x - back.x
  const dz = ahead.z - back.z
  return { ...p, heading: Math.hypot(dx, dz) > 1e-6 ? headingOf(dx, dz) : null }
}

/** Încotro pleacă stivuitorul pe un drum (null: drumul n-are lungime, sau pasul nu e un drum). */
function departure(step: DriveStep | StopStep | undefined) {
  return step?.kind === 'drive' && step.leg.points.length > 1 ? along(step, 0.4).heading : null
}

/** Ce face stivuitorul: merge, se întoarce spre raft, ridică furcile, ia marfa, coboară furcile, pleacă, a terminat. */
export type Phase = 'drive' | 'turn' | 'lift' | 'handle' | 'lower' | 'back' | 'done'

/**
 * Starea stivuitorului: unde e, încotro e întors, cât de sus sunt furcile (m), oprirea la care e (și numărul ei),
 * ce face, câte opriri a terminat și dacă are marfă în furci.
 */
export type Pose<L extends RouteLine = RouteLine> = Point & {
  heading: number
  fork: number
  stop: Stop<L> | null
  number: number | null
  phase: Phase
  done: number
  loaded: boolean
}

/** Starea stivuitorului la momentul t (s); cu marfa în furci după prima oprire. */
export function poseAt<L extends RouteLine>(timeline: Timeline<L>, t: number): Pose<L> {
  const { steps } = timeline
  const rest = FORKLIFT.rest
  let heading = departure(steps.find((step) => departure(step) !== null)) ?? 0
  let done = 0
  let at: Point = { x: timeline.start.x, z: timeline.start.z }
  for (let n = 0; n < steps.length; n++) {
    const step = steps[n]
    const inside = t < step.end
    if (step.kind === 'drive') {
      const total = step.marks[step.marks.length - 1] ?? 0
      const duration = step.end - step.start
      const f = inside && duration > 0 ? Math.max(0, (t - step.start) / duration) : 1
      const p = step.leg.points.length ? along(step, f * total) : { ...at, heading: null }
      at = { x: p.x, z: p.z }
      if (p.heading !== null) heading = p.heading
      if (inside) return { ...at, heading, fork: rest, stop: null, number: null, phase: 'drive', done, loaded: done > 0 }
      continue
    }

    const facing = facingOf(step.stop.slot)
    const leave = departure(steps[n + 1]) ?? facing
    if (inside) {
      const { turn, lift, handle } = step.phases
      const top = Math.max(rest, step.stop.height + 0.1)
      const pose = (phase: Phase, h: number, fork: number): Pose<L> => ({
        ...at,
        heading: h,
        fork,
        stop: step.stop,
        number: step.number,
        phase,
        done,
        loaded: done > 0 || phase === 'lower' || phase === 'back',
      })
      let local = Math.max(0, t - step.start)
      if (local < turn) return pose('turn', turnBetween(heading, facing, local / turn), rest)
      local -= turn
      if (local < lift) return pose('lift', facing, rest + (top - rest) * (local / lift))
      local -= lift
      if (local < handle) return pose('handle', facing, top)
      local -= handle
      if (local < lift) return pose('lower', facing, top - (top - rest) * (local / lift))
      local -= lift
      return pose('back', turnBetween(facing, leave, Math.min(1, local / turn)), rest)
    }
    done++
    heading = leave
  }
  return { ...at, heading, fork: rest, stop: null, number: null, phase: 'done', done, loaded: done > 0 }
}
