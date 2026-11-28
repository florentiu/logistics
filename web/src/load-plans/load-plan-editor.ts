import type { CargoSpace, GoodsKind, LoadGoods, LoadPlan, Placement, ProductSheetResponse } from '../api/generated.ts'
import { balance, centred, type Balance } from './balance.ts'
import { onTop, packBest, problem, restingHeight, snap, type Box, type Packed, type PackingSpace } from './packing.ts'

// Editorul unei simulări de încărcare: spațiul și marfa, așezarea automată (packing.ts, packBest) și mutarea de mână,
// cu echilibrul după Codul CTU (balance.ts). Starea e a paginii (load-plan-page.tsx); aici sunt pașii ei, fără
// ecran: o schimbare a mărfii sau a spațiului face așezarea din nou (o cifră scrisă, după o pauză în tastare);
// mutările de mână se păstrează până atunci și se pot anula. Marfa se încarcă întâi cea mai grea (Codul CTU: marfa
// grea jos), iar o încărcătură parțială se mută spre uși până are centrul de greutate la mijloc.

/** Cât de aproape de un perete sau de un vecin se lipește bucata trasă (mm). */
export const SNAP = 50

const PALLETS: Record<string, string> = { '1200:800': 'Palet EUR', '1200:1000': 'Palet industrial', '1100:1100': 'Palet Asia', '1219:1016': 'Palet America' }

/** Marfa în editor: ca în simulare, cu cifrele goale cât nu sunt scrise. */
export type DraftGoods = Omit<LoadGoods, 'length' | 'width' | 'height' | 'weight' | 'quantity' | 'product'> & {
  length: number | null
  width: number | null
  height: number | null
  weight: number | null
  quantity: number | null
  product: string | null
}

/** Spațiul în editor: ca în simulare, cu măsurile, ușa și sarcina utilă goale cât nu sunt scrise. */
export type DraftSpace = Omit<CargoSpace, 'length' | 'width' | 'height' | 'door' | 'payload'> & {
  length: number | null
  width: number | null
  height: number | null
  door: { width: number | null; height: number | null } | null
  payload: number | null
}

/** Câmpurile spațiului care se scriu. */
export type SpaceField = 'length' | 'width' | 'height' | 'doorWidth' | 'doorHeight' | 'payload'

/** Cifrele unei mărfi care se scriu. */
export type GoodsField = 'length' | 'width' | 'height' | 'weight' | 'quantity'

export type Draft = { name: string; space: DraftSpace; goods: DraftGoods[] }

/** O bucată de așezat: marfa ei (cheia), felul, a câta e și laturile, greutatea și stivuirea. */
export type Unit = { goods: string; kind: GoodsKind; index: number; l: number; w: number; h: number; kg: number; stackable: boolean }

/** Unde stă fiecare bucată și ce a rămas afară, în spațiul în care s-a așezat (după pauza în tastare). */
export type Layout = Packed<Unit> & { space: DraftSpace }

export type EditorState = {
  draft: Draft
  layout: Layout
  /** Așezările dinaintea mutărilor de mână (și a lui „Așază automat”), pentru „Anulează”. */
  history: Box<Unit>[][]
  selected: number | null
  /** Marfa sau spațiul s-au schimbat (o cifră scrisă): așezarea se face din nou după o pauză în tastare. */
  arrangeDue: boolean
  /** De câte ori s-a schimbat ce se salvează: salvarea pornește după o pauză. */
  revision: number
}

export type EditorAction =
  | { type: 'name'; name: string }
  | { type: 'space'; field: SpaceField; value: number | null }
  | { type: 'standard'; space: CargoSpace }
  | { type: 'goods'; id: string; field: GoodsField; value: number | null }
  | { type: 'goods-name'; id: string; name: string }
  | { type: 'stackable'; id: string; stackable: boolean }
  | { type: 'add'; goods: DraftGoods }
  | { type: 'remove'; id: string }
  | { type: 'arrange'; undoable?: boolean }
  | { type: 'select'; index: number | null }
  | { type: 'move'; index: number; box: Box<Unit> }
  | { type: 'undo' }

type ReadyGoods = DraftGoods & { length: number; width: number; height: number; weight: number; quantity: number }

/** Marfa are măsurile, greutatea și bucățile scrise: se poate așeza. */
export const isReady = (goods: DraftGoods): goods is ReadyGoods =>
  [goods.length, goods.width, goods.height].every((side) => side !== null && side >= 1) && (goods.weight ?? 0) > 0 && (goods.quantity ?? 0) >= 1

/** Spațiul are interiorul scris. */
export const spaceReady = (space: DraftSpace) => [space.length, space.width, space.height].every((side) => side !== null && side >= 1)

/** Bucățile mărfii gata de așezat, fiecare cu marfa ei, în ordinea din listă. */
export const unitsOf = (goods: DraftGoods[]): Unit[] =>
  goods.filter(isReady).flatMap((each) =>
    Array.from({ length: each.quantity }, (_, index) => ({
      goods: each.id,
      kind: each.kind,
      index,
      l: each.length,
      w: each.width,
      h: each.height,
      kg: each.weight,
      stackable: each.stackable,
    })),
  )

/** Spațiul, în forma așezării (cu interiorul scris). */
export function packingSpaceOf(space: DraftSpace): PackingSpace & { kind: CargoSpace['kind'] } {
  const { length, width, height, door, payload, kind } = space
  return {
    l: length ?? 0,
    w: width ?? 0,
    h: height ?? 0,
    door: door ? { w: door.width ?? 0, h: door.height ?? 0 } : null,
    payload,
    kind,
  }
}

/** Așezarea automată: întâi marfa cea mai grea (jos), apoi cea mai ușoară; la urmă, toată spre mijlocul lungimii. */
export function arranged({ space, goods }: Pick<Draft, 'space' | 'goods'>): Layout {
  const all = unitsOf(goods).sort((a, b) => b.kg - a.kg)
  if (!spaceReady(space)) return { placed: [], rejected: all.map((item) => ({ item, reason: null })), space }
  const packing = packingSpaceOf(space)
  const packed = packBest(packing, all)
  return { ...packed, placed: centred(packing, packed.placed), space }
}

/** Așezarea salvată: fiecare poziție primește o bucată din marfa ei; ce rămâne e afară. */
export function fromPlacements({ space, goods }: Pick<Draft, 'space' | 'goods'>, placements: Placement[]): Layout {
  const free = new Map<string, Unit[]>(goods.map((each) => [each.id, []]))
  for (const unit of unitsOf(goods)) free.get(unit.goods)!.push(unit)
  const placed: Box<Unit>[] = []
  for (const p of placements) {
    const item = free.get(p.goods)?.shift()
    if (item) placed.push({ x: p.x, y: p.y, z: p.z, l: p.turned ? item.w : item.l, w: p.turned ? item.l : item.w, h: item.h, item })
  }
  return { placed, rejected: [...free.values()].flat().map((item) => ({ item, reason: null })), space }
}

/** Starea de la deschidere: așezarea salvată sau, fără ea, cea automată (de salvat, dacă a pus ceva). */
export function initialState(plan: LoadPlan): EditorState {
  const draft: Draft = {
    name: plan.name,
    space: plan.space,
    goods: (plan.goods ?? []).map((goods) => ({ ...goods, product: goods.product ?? null })),
  }
  const placements = plan.placements ?? []
  const layout = placements.length ? fromPlacements(draft, placements) : arranged(draft)
  return { draft, layout, history: [], selected: null, arrangeDue: false, revision: !placements.length && layout.placed.length ? 1 : 0 }
}

function withSpaceField(space: DraftSpace, field: SpaceField, value: number | null): DraftSpace {
  switch (field) {
    case 'doorWidth':
      return { ...space, door: { width: value, height: space.door?.height ?? null } }
    case 'doorHeight':
      return { ...space, door: { width: space.door?.width ?? null, height: value } }
    default:
      return { ...space, [field]: value }
  }
}

const mapGoods = (state: EditorState, id: string, change: (goods: DraftGoods) => DraftGoods) => state.draft.goods.map((goods) => (goods.id === id ? change(goods) : goods))

/** Marfa sau spațiul altele, așezate din nou acum. */
function rearranged(state: EditorState, draft: Draft): EditorState {
  return { ...state, draft, layout: arranged(draft), history: [], selected: null, arrangeDue: false, revision: state.revision + 1 }
}

export function editorReducer(state: EditorState, action: EditorAction): EditorState {
  const { draft } = state
  switch (action.type) {
    case 'name':
      return { ...state, draft: { ...draft, name: action.name }, revision: state.revision + 1 }
    case 'space':
      return { ...state, draft: { ...draft, space: withSpaceField(draft.space, action.field, action.value) }, arrangeDue: true }
    case 'standard':
      return rearranged(state, { ...draft, space: action.space })
    case 'goods':
      return { ...state, draft: { ...draft, goods: mapGoods(state, action.id, (goods) => ({ ...goods, [action.field]: action.value })) }, arrangeDue: true }
    case 'goods-name':
      return { ...state, draft: { ...draft, goods: mapGoods(state, action.id, (goods) => ({ ...goods, name: action.name })) }, revision: state.revision + 1 }
    case 'stackable':
      return rearranged(state, { ...draft, goods: mapGoods(state, action.id, (goods) => ({ ...goods, stackable: action.stackable })) })
    case 'add':
      return rearranged(state, { ...draft, goods: [...draft.goods, action.goods] })
    case 'remove':
      return rearranged(state, { ...draft, goods: draft.goods.filter((goods) => goods.id !== action.id) })
    case 'arrange': {
      const next = rearranged(state, draft)
      // „Așază automat” se poate anula, ca o mutare
      return action.undoable ? { ...next, history: [...state.history, state.layout.placed] } : next
    }
    case 'select':
      return { ...state, selected: action.index }
    case 'move':
      return {
        ...state,
        layout: { ...state.layout, placed: state.layout.placed.map((box, i) => (i === action.index ? action.box : box)) },
        history: [...state.history, state.layout.placed],
        selected: action.index,
        revision: state.revision + 1,
      }
    case 'undo': {
      const previous = state.history.at(-1)
      if (!previous) return state
      return { ...state, layout: { ...state.layout, placed: previous }, history: state.history.slice(0, -1), selected: null, revision: state.revision + 1 }
    }
  }
}

/** Cheia unei mărfi noi: m1, m2 …, una nefolosită. */
function nextId(goods: DraftGoods[]) {
  const ids = new Set(goods.map((each) => each.id))
  let n = goods.length + 1
  while (ids.has(`m${n}`)) n++
  return `m${n}`
}

/**
 * Marfa nouă, din „Adaugă…”: un palet ISO 6780 cu laturile lui („pallet:1200:800”), un palet de alt format
 * („pallet”) sau o cutie („box”, se stivuiește); restul se scrie.
 */
export function goodsFromChoice(choice: string, goods: DraftGoods[]): DraftGoods {
  const [kind, l, w] = choice.split(':') as [GoodsKind, string | undefined, string | undefined]
  return {
    id: nextId(goods),
    kind,
    name: kind === 'box' ? 'Cutie' : (PALLETS[`${l}:${w}`] ?? 'Palet'),
    length: l ? Number(l) : null,
    width: w ? Number(w) : null,
    height: null,
    weight: null,
    stackable: kind === 'box',
    quantity: null,
    product: null,
  }
}

/** Un produs din fișe: paletul plin, cu măsurile, greutatea și stivuirea fișei; bucățile se scriu. */
export function goodsFromProduct(sheet: ProductSheetResponse, goods: DraftGoods[]): DraftGoods {
  return {
    id: nextId(goods),
    kind: 'pallet',
    name: sheet.name,
    length: sheet.palletLength,
    width: sheet.palletWidth,
    height: sheet.palletHeight,
    weight: sheet.palletWeight,
    stackable: sheet.stackable ?? false,
    quantity: null,
    product: sheet.code,
  }
}

/** Câte bucăți din fiecare marfă stau în spațiu, câte afară și de ce; ready: marfa e completă. */
export function goodsStates({ draft, layout }: EditorState) {
  return new Map(
    draft.goods.map((goods) => {
      const out = layout.rejected.filter(({ item }) => item.goods === goods.id)
      return [
        goods.id,
        {
          ready: isReady(goods),
          inside: layout.placed.filter((box) => box.item.goods === goods.id).length,
          outside: out.length,
          reasons: [...new Set(out.flatMap(({ reason }) => (reason ? [reason] : [])))],
        },
      ]
    }),
  )
}

/** Unde ar ajunge bucata trasă: lipită de pereți și vecini, lăsată pe ce e sub ea; problem: de ce nu poate sta acolo. */
export type Dragged = { blocked: string | null; box: Box<Unit>; problem: string | null }

const BLOCKED = 'Are marfă deasupra: mută întâi ce e peste ea.'

/** Bucata a i-a trasă cu colțul la `corner` (mm). O bucată cu marfă peste ea nu se mută (blocked). */
export function dragged({ layout }: EditorState, index: number, corner: { x: number; z: number }): Dragged {
  const original = layout.placed[index]!
  if (onTop(layout.placed, original).length) return { blocked: BLOCKED, box: original, problem: null }
  const space = packingSpaceOf(layout.space)
  const rest = layout.placed.filter((_, i) => i !== index)
  const candidate = { ...original, x: corner.x, z: corner.z }
  Object.assign(candidate, snap(space, rest, candidate, SNAP))
  candidate.y = restingHeight(rest, candidate)
  return { blocked: null, box: candidate, problem: problem(space, rest, candidate) }
}

/** Bucata a i-a rotită cu 90° în jurul mijlocului ei; problem (sau marfa de deasupra): de ce nu se poate. */
export function rotated({ layout }: EditorState, index: number): { box: Box<Unit>; problem: string | null } {
  const box = layout.placed[index]!
  if (onTop(layout.placed, box).length) return { box, problem: BLOCKED }
  const turned = { ...box, l: box.w, w: box.l, x: Math.round(box.x + (box.l - box.w) / 2), z: Math.round(box.z + (box.w - box.l) / 2) }
  const rest = layout.placed.filter((_, i) => i !== index)
  turned.y = restingHeight(rest, turned)
  return { box: turned, problem: problem(packingSpaceOf(layout.space), rest, turned) }
}

/** Cât s-a pus, în spațiul așezării: bucățile din câte, volumul (0–1), greutatea, cât din podea (mm, de la capăt) și echilibrul. */
export type Summary = { placed: number; total: number; volume: number; kg: number; floor: number; balance: Balance | null }

export function summaryOf({ layout }: Pick<EditorState, 'layout'>): Summary {
  const { space } = layout
  const packing = packingSpaceOf(space)
  return {
    placed: layout.placed.length,
    total: layout.placed.length + layout.rejected.length,
    volume: spaceReady(space) ? layout.placed.reduce((sum, box) => sum + box.l * box.w * box.h, 0) / (packing.l * packing.w * packing.h) : 0,
    kg: layout.placed.reduce((sum, box) => sum + box.item.kg, 0),
    floor: layout.placed.reduce((max, box) => Math.max(max, box.x + box.l), 0),
    balance: layout.placed.length ? balance(packing, layout.placed) : null,
  }
}

/** Ce se salvează (fără versiune), sau null cât lipsește numele, o măsură a spațiului sau a mărfii. */
export function planToSave({ draft, layout }: EditorState): Omit<LoadPlan, 'version'> | null {
  const { space, goods } = draft
  if (!draft.name.trim() || !spaceReady(space) || !goods.every(isReady)) return null
  return {
    name: draft.name,
    space: {
      ...space,
      length: space.length!,
      width: space.width!,
      height: space.height!,
      door: space.door ? { width: space.door.width ?? 0, height: space.door.height ?? 0 } : null,
    },
    goods: goods.filter(isReady),
    placements: layout.placed.map((box) => ({ goods: box.item.goods, x: box.x, y: box.y, z: box.z, turned: box.l !== box.item.l })),
  }
}
