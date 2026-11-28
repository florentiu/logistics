// Așezarea mărfii într-un spațiu de încărcare: duba, containerul, remorca.
//
// Măsurile sunt într-o singură unitate, aceeași pentru spațiu și pentru marfă (cm la dube, mm la containere).
// Axele:
//   x = de la peretele din față (cabina, capătul containerului) spre uși
//   y = în sus
//   z = pe lățime
//
// Ușa e cea prin care intră marfa, dacă e mai mică decât interiorul (fără ea: prelata, încărcată pe lateral).
// Sarcina utilă e în kg (fără ea, greutatea nu se verifică).
//
// Regulile unei poziții (problem): marfa stă înăuntru, nu se suprapune, stă cu fața în sus și se poate roti
// doar pe podea (90°). Peste alta stă pe ea cu cel puțin MIN_SUPPORT din bază, iar ea și cea de sub ea trebuie
// să se poată stivui. Pe ușă intră cum stă: lățimea și înălțimea ei încap în ușă. Serverul verifică aceleași
// reguli, cu aceleași mesaje (LoadPlanRules).

/** Spațiul: interiorul, ușa (null: cât interiorul) și sarcina utilă (null: nu se știe). */
export type PackingSpace = { l: number; w: number; h: number; door?: { w: number; h: number } | null; payload?: number | null }

/** O bucată de așezat: laturile, greutatea (fără ea: 0) și dacă se stivuiește (fără: da); restul îl pune pagina. */
export type Item = { l: number; w: number; h: number; kg?: number; stackable?: boolean }

/** O bucată pusă: colțul dinspre capăt, podea și stânga, laturile cum stă și bucata. */
export type Box<T extends Item = Item> = { x: number; y: number; z: number; l: number; w: number; h: number; item: T }

/** O bucată rămasă afară, cu motivul (null: nu s-a încercat). */
export type Rejected<T extends Item = Item> = { item: T; reason: string | null }

export type Packed<T extends Item = Item> = { placed: Box<T>[]; rejected: Rejected<T>[] }

/** Partea din baza unei bucăți care trebuie să stea pe marfa de sub ea (LoadPlanRules.MinSupport). */
export const MIN_SUPPORT = 0.7

/** De ce rămâne marfa afară la așezarea automată. */
export const REASONS = {
  door: 'nu trece prin ușă',
  payload: 'trece de sarcina utilă',
  room: 'nu mai încape',
} as const

type Point = { x: number; y: number; z: number }
type Footprint = Pick<Box, 'x' | 'z' | 'l' | 'w'>
type Solid = Footprint & Pick<Box, 'y' | 'h'>

/**
 * Așază marfa în ordinea primită, de la capăt spre uși: întâi rândul din față, pe podea, apoi în sus, apoi mai
 * spre spate. Ce ar trece de sarcina utilă rămâne afară, dar marfa mai ușoară de după ea încă se încearcă.
 */
export function packAll<T extends Item>(space: PackingSpace, items: T[]): Packed<T> {
  const placed: Box<T>[] = []
  const rejected: Rejected<T>[] = []
  const points: Point[] = [{ x: 0, y: 0, z: 0 }]
  const noRoom = new Set<string>() // ce n-a mai încăput de la ultima marfă pusă: la fel nu încape nici acum
  let kg = 0

  for (const item of items) {
    const turns = orientations(item).filter((box) => passesDoor(space, box))
    if (!turns.length) {
      rejected.push({ item, reason: REASONS.door })
      continue
    }
    if (space.payload != null && kg + (item.kg ?? 0) > space.payload) {
      rejected.push({ item, reason: REASONS.payload })
      continue
    }
    const shape = `${item.l}×${item.w}×${item.h}${item.stackable === false ? '' : '+'}`
    const box = noRoom.has(shape) ? null : findSpot(space, placed, points, item, turns)
    if (!box) {
      noRoom.add(shape)
      rejected.push({ item, reason: REASONS.room })
      continue
    }

    noRoom.clear()
    placed.push(box)
    kg += item.kg ?? 0
    // un punct acoperit de marfă sau în afara spațiului nu mai primește nimic: nu se mai încearcă
    const open = (p: Point) => p.x < space.l && p.y < space.h && p.z < space.w && !placed.some((other) => covers(other, p))
    const next = points.filter((p) => !covers(box, p))
    for (const p of [
      { x: box.x + box.l, y: box.y, z: box.z }, // în spatele lui
      { x: box.x, y: box.y + box.h, z: box.z }, // deasupra lui
      { x: box.x, y: box.y, z: box.z + box.w }, // lângă el
    ]) {
      if (open(p) && !next.some((q) => q.x === p.x && q.y === p.y && q.z === p.z)) next.push(p)
    }
    points.splice(0, points.length, ...next.sort((a, b) => a.x - b.x || a.y - b.y || a.z - b.z))
  }

  return { placed, rejected }
}

const covers = (box: Solid, p: Point) => box.x <= p.x && p.x < box.x + box.l && box.y <= p.y && p.y < box.y + box.h && box.z <= p.z && p.z < box.z + box.w

/**
 * Așezarea cea mai plină dintre două: cu fiecare marfă încercată întâi cum e dată, apoi întâi rotită. Așa se
 * formează singure culoarele de paleți puși pe lat lângă cei puși pe lung (11 paleți EUR într-un 20', nu 9).
 * Câștigă cea cu mai mult volum pus; la egalitate, prima.
 */
export function packBest<T extends Item>(space: PackingSpace, items: T[]): Packed<T> {
  const asGiven = packAll(space, items)
  const original = new Map(items.map((item) => [{ ...item, l: item.w, w: item.l }, item]))
  const turned = packAll(space, [...original.keys()])
  const volume = ({ placed }: Packed<T>) => placed.reduce((sum, box) => sum + box.l * box.w * box.h, 0)
  if (volume(turned) <= volume(asGiven)) return asGiven

  // înapoi la marfa primită (pagina o recunoaște după obiect); poziția și laturile rămân cele puse
  return {
    placed: turned.placed.map((box) => ({ ...box, item: original.get(box.item)! })),
    rejected: turned.rejected.map((entry) => ({ ...entry, item: original.get(entry.item)! })),
  }
}

/**
 * Poziția trasă de mână, lipită de pereți și de marfa de lângă ea (cu fața de fața ei, sau aliniată cu ea),
 * dacă e la cel mult `tolerance` de ele.
 */
export function snap(space: PackingSpace, placed: Footprint[], box: Footprint, tolerance: number): { x: number; z: number } {
  const others = placed.filter((other) => other !== box)
  const nearest = (value: number, candidates: number[]) => {
    let best = value
    let distance = tolerance
    for (const candidate of candidates) {
      if (Math.abs(candidate - value) <= distance) {
        best = candidate
        distance = Math.abs(candidate - value)
      }
    }
    return best
  }
  return {
    x: nearest(box.x, [0, space.l - box.l, ...others.flatMap((o) => [o.x + o.l, o.x - box.l, o.x, o.x + o.l - box.l])]),
    z: nearest(box.z, [0, space.w - box.w, ...others.flatMap((o) => [o.z + o.w, o.z - box.w, o.z, o.z + o.w - box.w])]),
  }
}

/** Marfa care stă direct pe `box` (fără ea, ar rămâne în aer). */
export const onTop = <B extends Solid>(placed: B[], box: Solid) => placed.filter((other) => other !== box && other.y === box.y + box.h && overlapsFloor(other, box))

/** Înălțimea la care ajunge marfa lăsată în jos la x, z: pe podea sau pe cea mai înaltă de sub ea. */
export function restingHeight(placed: Solid[], box: Footprint) {
  let y = 0
  for (const other of placed) {
    if (other !== box && overlapsFloor(other, box)) y = Math.max(y, other.y + other.h)
  }
  return y
}

/** Ce nu e bine la poziția dată (mesajul, pentru om), sau null dacă marfa poate sta acolo. */
export function problem(space: PackingSpace, placed: Box[], box: Box): string | null {
  const others = placed.filter((other) => other !== box)
  if (box.x < 0 || box.y < 0 || box.z < 0 || box.x + box.l > space.l || box.y + box.h > space.h || box.z + box.w > space.w) {
    return 'iese din spațiu'
  }
  if (!passesDoor(space, box)) return REASONS.door
  if (others.some((other) => overlaps(other, box))) return 'se suprapune cu altă marfă'
  if (box.y === 0) return null

  if (box.item.stackable === false) return 'nu se stivuiește'
  const below = others.filter((other) => other.y + other.h === box.y && overlapsFloor(other, box))
  if (below.some((other) => other.item.stackable === false)) return 'sub el e marfă care nu se stivuiește'
  const area = below.reduce((sum, other) => sum + floorOverlap(other, box), 0)
  return area >= MIN_SUPPORT * box.l * box.w ? null : 'nu stă pe destulă marfă'
}

function orientations(item: Item) {
  const flat = { l: item.l, w: item.w, h: item.h }
  return item.l === item.w ? [flat] : [flat, { l: item.w, w: item.l, h: item.h }]
}

const passesDoor = (space: PackingSpace, box: { w: number; h: number }) => !space.door || (box.w <= space.door.w && box.h <= space.door.h)

function findSpot<T extends Item>(space: PackingSpace, placed: Box<T>[], points: Point[], item: T, turns: { l: number; w: number; h: number }[]): Box<T> | null {
  for (const point of points) {
    for (const turn of turns) {
      const box = { ...point, ...turn, item }
      if (problem(space, placed, box) === null) return box
    }
  }
  return null
}

const overlaps = (a: Solid, b: Solid) => overlapsFloor(a, b) && a.y < b.y + b.h && b.y < a.y + a.h

const overlapsFloor = (a: Footprint, b: Footprint) => a.x < b.x + b.l && b.x < a.x + a.l && a.z < b.z + b.w && b.z < a.z + a.w

const floorOverlap = (a: Footprint, b: Footprint) => (Math.min(a.x + a.l, b.x + b.l) - Math.max(a.x, b.x)) * (Math.min(a.z + a.w, b.z + b.w) - Math.max(a.z, b.z))
