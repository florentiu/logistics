import type { Layout } from './layout.ts'
import { pasteItems, type Picked } from './layout-edit.ts'

// Starea editorului Configurației (layout-page.tsx): documentul, cu istoricul lui (anularea și refacerea), elementele
// alese și ce s-a copiat. Schimbările documentului vin din layout-edit.ts și layout-fields.ts, ca documente noi
// (commit); aici sunt doar pașii stării, fără ecran.

/** Câte schimbări se pot anula, cel mult. */
export const HISTORY = 200

export type LayoutEditorState = {
  layout: Layout
  /** Documentele dinaintea schimbărilor (cel mai vechi întâi), pentru „Anulează”; cele anulate, pentru „Refă”. */
  past: Layout[]
  future: Layout[]
  /** Id-urile elementelor alese, în ordinea alegerii. */
  selection: string[]
  /** Ce s-a copiat (Ctrl+C), cum era atunci. */
  clipboard: Picked[]
}

export type LayoutEditorAction =
  /** Un document nou (o schimbare), cu alegerea de după, dacă e alta. */
  | { type: 'commit'; layout: Layout; select?: string[] }
  | { type: 'undo' }
  | { type: 'redo' }
  /** Un clic pe plan: un element (Shift: adăugat sau scos din alegere) sau nimic. */
  | { type: 'pick'; id: string | null; additive: boolean }
  | { type: 'select'; ids: string[] }
  | { type: 'copy' }
  /** Ce s-a copiat, lipit la cursor (mm) sau lângă sursă. */
  | { type: 'paste'; at: { x: number; z: number } | null }

export function initialEditor(layout: Layout, selection: string[] = []): LayoutEditorState {
  return { layout, past: [], future: [], selection, clipboard: [] }
}

/** Elementele alese, cu felul lor, în ordinea documentului; ce nu mai e în document nu e ales. */
export function pickedOf({ layout, selection }: Pick<LayoutEditorState, 'layout' | 'selection'>): Picked[] {
  const chosen = new Set(selection)
  return [
    ...layout.racks.filter(({ id }) => chosen.has(id)).map((item): Picked => ({ kind: 'rack', item })),
    ...layout.zones.filter(({ id }) => chosen.has(id)).map((item): Picked => ({ kind: 'zone', item })),
    ...layout.docks.filter(({ id }) => chosen.has(id)).map((item): Picked => ({ kind: 'dock', item })),
    ...layout.equipment.filter(({ id }) => chosen.has(id)).map((item): Picked => ({ kind: 'equipment', item })),
  ]
}

/** Alegerea, fără ce nu mai e în document. */
function present(layout: Layout, selection: string[]) {
  const ids = new Set(pickedOf({ layout, selection }).map(({ item }) => item.id))
  return selection.filter((id) => ids.has(id))
}

/** Alt document în fața omului (o schimbare, o anulare, o refacere), cu alegerea curățată. */
function showing(state: LayoutEditorState, layout: Layout, past: Layout[], future: Layout[], selection = state.selection): LayoutEditorState {
  return { ...state, layout, past, future, selection: present(layout, selection) }
}

export function editorReducer(state: LayoutEditorState, action: LayoutEditorAction): LayoutEditorState {
  switch (action.type) {
    case 'commit': {
      if (action.layout === state.layout) return state
      const past = [...state.past, state.layout].slice(-HISTORY)
      return showing(state, action.layout, past, [], action.select)
    }
    case 'undo': {
      const previous = state.past.at(-1)
      if (!previous) return state
      return showing(state, previous, state.past.slice(0, -1), [...state.future, state.layout])
    }
    case 'redo': {
      const next = state.future.at(-1)
      if (!next) return state
      return showing(state, next, [...state.past, state.layout], state.future.slice(0, -1))
    }
    case 'pick': {
      const { id, additive } = action
      if (!id) return { ...state, selection: [] }
      if (!additive) return { ...state, selection: [id] }
      return { ...state, selection: state.selection.includes(id) ? state.selection.filter((each) => each !== id) : [...state.selection, id] }
    }
    case 'select':
      return { ...state, selection: present(state.layout, action.ids) }
    case 'copy': {
      const picked = pickedOf(state)
      return picked.length ? { ...state, clipboard: structuredClone(picked) } : state
    }
    case 'paste': {
      if (!state.clipboard.length) return state
      const { layout, ids } = pasteItems(state.layout, state.clipboard, action.at)
      return editorReducer(state, { type: 'commit', layout, select: ids })
    }
  }
}
