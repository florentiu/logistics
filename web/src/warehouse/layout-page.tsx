import { getRouteApi, useBlocker } from '@tanstack/react-router'
import {
  Suspense,
  lazy,
  useEffect,
  useEffectEvent,
  useImperativeHandle,
  useMemo,
  useReducer,
  useRef,
  useState,
  type ChangeEvent,
  type Ref,
} from 'react'
import {
  useGetApiWarehouseLayoutSuspense,
  usePostApiWarehouseLayoutPreview,
  usePostApiWarehouseLayoutPublish,
  usePostApiWarehouseLayoutVersionsNumberRestore,
  type LayoutDraft,
  type LayoutPreviewResponse,
  type LayoutStateResponse,
  type WarehouseLayout,
} from '../api/generated.ts'
import { count, timeOf } from '../ui/format.ts'
import { toast } from '../ui/toast.ts'
import { normalizeLayout, type Layout } from './layout.ts'
import {
  addClass,
  addDock,
  addEquipment,
  addRack,
  addZone,
  duplicateRack,
  generateRows,
  move,
  pairRack,
  remove,
  removeClass,
  rotateRack,
  type RowsSpec,
} from './layout-edit.ts'
import { GeneratorDialog, PublishDialog, VersionsDialog } from './layout-dialogs.tsx'
import { editorReducer, initialEditor, pickedOf, type LayoutEditorAction } from './layout-editor.ts'
import { fieldChange, toggleCell, type FieldInput } from './layout-fields.ts'
import { LayoutInspector, type InspectorAction } from './layout-inspector.tsx'
import { createPlan, type Plan, type PlanPick } from './layout-plan.ts'
import { locationCount, structureIssues, validate } from './layout-rules.ts'
import { useDraftSave, type SaveState } from './layout-save.ts'

// three.js și scena depozitului se încarcă doar când omul trece la 3D
const LayoutScene = lazy(() => import('./layout-scene.tsx'))

const route = getRouteApi('/_app/warehouse/layout')

/** Ce poate cere pagina planului: toată hala în fereastră, zoom, mijlocul ferestrei și unde e mouse-ul (mm). */
type PlanControls = Pick<Plan, 'fit' | 'zoom' | 'center' | 'cursor'>

type PlanProps = {
  ref: Ref<PlanControls>
  layout: Layout
  selection: string[]
  invalid: Set<string>
  readOnly: boolean
  hidden: boolean
  onSelect: (picked: PlanPick | null, additive: boolean) => void
  onMove: (ids: string[], dx: number, dz: number) => void
}

/**
 * Planul văzut de sus (layout-plan.ts): componenta îl deține (îl face la apariție, îl scoate la plecare) și îl ține la
 * zi cu documentul, alegerea și ce încalcă regulile. Cât e în față 3D-ul, rămâne (cu fereastra lui), ascuns.
 */
function LayoutPlan({ ref, layout, selection, invalid, readOnly, hidden, onSelect, onMove }: PlanProps) {
  const host = useRef<HTMLDivElement>(null)
  const [plan, setPlan] = useState<Plan | null>(null)
  const select = useEffectEvent(onSelect)
  const moved = useEffectEvent(onMove)
  // desenul de acum, din prima clipă: încadrarea halei (la prima mărime a planului) are nevoie de el
  const draw = useEffectEvent((target: Plan) => target.render(layout, { selection, invalid }))

  useEffect(() => {
    const created = createPlan(host.current!, {
      readOnly,
      onSelect: (picked, additive) => select(picked, additive),
      onMove: (ids, dx, dz) => moved(ids, dx, dz),
    })
    draw(created)
    setPlan(created)
    return () => created.dispose()
  }, [readOnly])
  useEffect(() => {
    plan?.render(layout, { selection, invalid })
  }, [plan, layout, selection, invalid])
  useImperativeHandle(
    ref,
    () => ({
      fit: () => plan?.fit(),
      zoom: (factor, around) => plan?.zoom(factor, around),
      center: () => plan?.center() ?? { x: 0, z: 0 },
      cursor: () => plan?.cursor() ?? null,
    }),
    [plan],
  )
  return <div className="layout-plan" ref={host} hidden={hidden} />
}

const typing = (target: EventTarget | null) =>
  target instanceof HTMLElement && (target.isContentEditable || target.matches('input, textarea, select'))

/** Fereastra deschisă: generatorul de rânduri, publicarea (cu ce ar face) sau versiunile. */
type Dialog = { kind: 'generate' } | { kind: 'publish'; preview: LayoutPreviewResponse } | { kind: 'versions' }

/** Starea ciornei, pentru bara de unelte: se salvează, nu se salvează și de ce, salvată la ora dată. */
function saveText(save: SaveState) {
  switch (save.status) {
    case 'conflict':
      return 'Ciorna a fost salvată între timp de altcineva: încarcă din nou pagina'
    case 'saving':
      return 'Se salvează…'
    case 'pending':
      return 'Modificări nesalvate'
    case 'blocked':
      return `Nu se salvează: ${save.error}`
    case 'error':
      return `Nu s-a salvat: ${save.error}`
    default:
      return save.at ? `Salvată la ${timeOf(save.at)}` : 'Ciorna nu e salvată încă'
  }
}

/**
 * Configurația depozitului: editorul (Editor), pornit de la ciorna de pe server; o versiune pusă înapoi în ciornă îl
 * pornește din nou, de la ea.
 */
export function LayoutPage() {
  const { data: state } = useGetApiWarehouseLayoutSuspense() // încărcată deja de rută
  const [restored, setRestored] = useState<LayoutDraft | null>(null)
  return <Editor key={restored?.revision ?? 'draft'} state={state} draft={restored ?? state.draft} onRestored={setRestored} />
}

/**
 * Editorul: planul văzut de sus (sau 3D-ul), proprietățile elementului ales, anularea și refacerea, regulile verificate
 * pe loc (aceleași ca în server), copierea și lipirea, tastatura; ciorna se salvează singură (useDraftSave), iar
 * publicarea arată întâi ce se schimbă la locații. ?row=C alege rândul C (de exemplu din Locații); ?view=3d deschide
 * 3D-ul. Cine nu e administrator o vede, fără s-o poată schimba.
 */
function Editor({ state, draft, onRestored }: { state: LayoutStateResponse; draft: LayoutDraft; onRestored: (draft: LayoutDraft) => void }) {
  const search = route.useSearch()
  const canEdit = state.canEdit
  const [editor, dispatch] = useReducer(editorReducer, null, () => {
    const layout = normalizeLayout(draft.layout)
    const asked = search.row ? layout.racks.find((rack) => rack.row === search.row?.toUpperCase()) : undefined
    return initialEditor(layout, asked ? [asked.id] : [])
  })
  const { layout, selection } = editor
  const [mode, setMode] = useState<'plan' | '3d'>(search.view === '3d' ? '3d' : 'plan')
  // 3D-ul, odată deschis, rămâne (cu camera lui) și când planul e în față
  const [sceneOpened, setSceneOpened] = useState(mode === '3d')
  const plan = useRef<PlanControls>(null)
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const save = useDraftSave(layout, draft, canEdit)
  const preview = usePostApiWarehouseLayoutPreview()
  const publish = usePostApiWarehouseLayoutPublish()
  const restore = usePostApiWarehouseLayoutVersionsNumberRestore()

  useBlocker({
    shouldBlockFn: () => !window.confirm('Ultimele schimbări ale configurației nu s-au salvat încă. Pleci oricum?'),
    enableBeforeUnload: save.unsaved,
    disabled: !save.unsaved,
  })

  const issues = useMemo(() => validate(layout), [layout])
  const invalid = useMemo(() => new Set(issues.flatMap((issue) => (issue.id ? [issue.id] : []))), [issues])
  const picked = useMemo(() => pickedOf(editor), [editor])
  const [first] = picked
  // ciorna diferă de ce e publicat: după server (la fiecare salvare) sau, până se salvează, după ce s-a schimbat aici
  const changed = state.changed || save.unsaved

  /**
   * O schimbare a documentului (una nouă, o anulare, o refacere, o lipire): intră în istoric și se salvează. Una care nu
   * schimbă nimic (nimic de anulat, nimic copiat) nu pornește salvarea.
   */
  function change(action: LayoutEditorAction) {
    if (!canEdit) return
    const next = editorReducer(editor, action)
    if (next === editor) return
    dispatch(action)
    if (next.layout !== editor.layout) save.changed()
  }

  /** Un document nou (cu alegerea de după, dacă e alta). */
  function commit(next: Layout, select?: string[]) {
    change({ type: 'commit', layout: next, select })
  }

  /** Unde se pun elementele noi: mijlocul planului, în hală. */
  function where() {
    const center = plan.current?.center() ?? { x: 0, z: 0 }
    return {
      x: Math.max(0, Math.min(layout.building.length - 2000, center.x)),
      z: Math.max(0, Math.min(layout.building.width - 2000, center.z)),
    }
  }

  function add(made: { layout: Layout; id: string | null }) {
    commit(made.layout, made.id ? [made.id] : undefined)
  }

  /** Un element nou, pus la mijlocul planului. */
  function addAt(make: (layout: Layout, x: number, z: number) => { layout: Layout; id: string | null }) {
    const { x, z } = where()
    add(make(layout, x, z))
  }

  function show(next: 'plan' | '3d') {
    setMode(next)
    if (next === '3d') setSceneOpened(true)
  }

  function field(input: FieldInput) {
    const next = fieldChange(layout, picked, input)
    if (!next) return false
    commit(next)
    return true
  }

  function act(action: InspectorAction) {
    switch (action.type) {
      case 'rotate':
        if (first?.kind === 'rack') commit(rotateRack(layout, first.item.id, 90))
        return
      case 'duplicate':
        if (first?.kind === 'rack') add(duplicateRack(layout, first.item.id))
        return
      case 'pair':
        if (first?.kind === 'rack') add(pairRack(layout, first.item.id))
        return
      case 'delete':
        if (selection.length) commit(remove(layout, selection), [])
        return
      case 'add-class':
        commit(addClass(layout).layout)
        return
      case 'remove-class':
        commit(removeClass(layout, action.id))
        return
      case 'cell':
        if (first?.kind === 'rack') commit(toggleCell(layout, first.item.id, action.cell))
        return
      case 'pick':
        dispatch({ type: 'select', ids: [action.id] })
        return
    }
  }

  // tastatura: copierea și lipirea, anularea, ștergerea, rotirea, mutarea cu săgețile; Esc lasă alegerea
  const keydown = useEffectEvent((event: KeyboardEvent) => {
    if (event.defaultPrevented || typing(event.target) || dialog) return
    const key = event.key
    const letter = key.toLowerCase()
    const ctrl = event.ctrlKey || event.metaKey
    if (key === 'Escape' && selection.length) {
      dispatch({ type: 'select', ids: [] })
      return
    }
    if (!canEdit) return
    const clipboardShortcut = ctrl && !event.shiftKey && !event.altKey
    if (clipboardShortcut && letter === 'c' && picked.length && window.getSelection()?.isCollapsed !== false) {
      event.preventDefault()
      if (event.repeat) return
      dispatch({ type: 'copy' })
      toast(`${picked.length === 1 ? 'Un element copiat' : count(picked.length, 'element copiat', 'elemente copiate')}.`)
    } else if (clipboardShortcut && letter === 'v' && editor.clipboard.length) {
      event.preventDefault()
      if (event.repeat) return
      change({ type: 'paste', at: mode === 'plan' ? (plan.current?.cursor() ?? null) : null })
    } else if (ctrl && letter === 'z') {
      event.preventDefault()
      change({ type: event.shiftKey ? 'redo' : 'undo' })
    } else if (ctrl && letter === 'y') {
      event.preventDefault()
      change({ type: 'redo' })
    } else if ((key === 'Delete' || key === 'Backspace') && selection.length) {
      event.preventDefault()
      commit(remove(layout, selection), [])
    } else if (!ctrl && letter === 'r' && selection.length === 1) {
      if (first?.kind === 'rack') commit(rotateRack(layout, first.item.id, event.shiftKey ? -90 : 90))
    } else if (key.startsWith('Arrow') && selection.length) {
      event.preventDefault()
      const step = event.shiftKey ? 1000 : 100
      const [dx, dz] = key === 'ArrowLeft' ? [-step, 0] : key === 'ArrowRight' ? [step, 0] : key === 'ArrowUp' ? [0, -step] : [0, step]
      commit(move(layout, selection, dx, dz))
    }
  })
  useEffect(() => {
    const listener = (event: KeyboardEvent) => keydown(event)
    document.addEventListener('keydown', listener)
    return () => document.removeEventListener('keydown', listener)
  }, [])

  /** Rândurile generate: în document, alese, cu codurile lor într-un mesaj. */
  function generated(spec: RowsSpec) {
    const result = generateRows(layout, spec)
    commit(result.layout, result.ids)
    const rows = result.layout.racks.filter((rack) => result.ids.includes(rack.id)).map((rack) => rack.row)
    toast(`${result.ids.length === 1 ? 'Un rând nou' : count(result.ids.length, 'rând nou', 'rânduri noi')}: ${rows.join(', ')}.`)
  }

  /** Publicarea: întâi ciorna salvată, apoi ce ar face publicarea, în fereastra ei. */
  async function askPublish() {
    const saved = await save.ensureSaved()
    if (saved.status !== 'idle') {
      toast(saved.error ?? 'Ciorna nu s-a putut salva.', 'danger')
      return
    }
    try {
      setDialog({ kind: 'publish', preview: await preview.mutateAsync({ data: { layout } }) })
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    }
  }

  /** O versiune publicată, înapoi în ciornă: întâi se salvează ce e de salvat; editorul pornește apoi de la ea. */
  async function restoreVersion(number: number) {
    const saved = await save.ensureSaved()
    if (saved.status !== 'idle' && saved.status !== 'conflict') return
    try {
      const answer = await restore.mutateAsync({ number, data: { revision: save.revision() } })
      toast(`Versiunea ${number} e în ciornă.`)
      setDialog(null)
      onRestored(answer.draft)
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    }
  }

  /** Documentul de acum, ca fișier JSON (de păstrat sau de dus în alt depozit). */
  function exportLayout() {
    const blob = new Blob([JSON.stringify(layout, null, 2)], { type: 'application/json' })
    const link = document.createElement('a')
    link.href = URL.createObjectURL(blob)
    link.download = `configuratie-depozit${state.published ? `-v${state.published.number}` : ''}.json`
    link.click()
    window.setTimeout(() => URL.revokeObjectURL(link.href), 1000)
  }

  /** O configurație dintr-un fișier JSON, în ciornă (se poate anula), dacă e întreagă și cu structura bună. */
  async function importLayout(event: ChangeEvent<HTMLInputElement>) {
    const [file] = event.target.files ?? []
    event.target.value = ''
    if (!file) return
    try {
      const parsed: unknown = JSON.parse(await file.text())
      const [broken] = structureIssues(parsed)
      if (broken) throw new Error(broken.message)
      // structura e bună (structureIssues a verificat și că documentul e întreg)
      commit(normalizeLayout(parsed as WarehouseLayout), [])
      plan.current?.fit()
      toast(`Configurația din ${file.name} e în ciornă: verific-o, apoi public-o.`)
    } catch (error) {
      toast(`Fișierul nu e o configurație de depozit: ${error instanceof Error ? error.message : String(error)}`, 'danger')
    }
  }

  const problem = canEdit && (save.state.status === 'conflict' || save.state.status === 'error' || save.state.status === 'blocked')
  const status = [
    canEdit ? saveText(save.state) : 'Doar de văzut',
    !state.published ? 'nepublicată' : changed ? null : `publicată: versiunea ${state.published.number}`,
    count(locationCount(layout), 'locație', 'locații'),
  ].filter(Boolean)

  return (
    <div className="layout-editor">
      <title>Configurație · Logistics</title>
      {!canEdit && (
        <div className="alert alert-info small">Configurația depozitului o poate schimba doar un administrator. O poți vedea pe plan și în 3D.</div>
      )}
      <section className="app-card layout-toolbar" aria-label="Unelte">
        {canEdit && (
          <>
            <div className="btn-group btn-group-sm" role="group" aria-label="Adaugă">
              <button type="button" className="btn btn-outline-secondary" title="Un raft nou, ca ultimul" onClick={() => addAt(addRack)}>
                + Raft
              </button>
              <button type="button" className="btn btn-outline-secondary" aria-haspopup="dialog" onClick={() => setDialog({ kind: 'generate' })}>
                Generează rânduri
              </button>
              <button type="button" className="btn btn-outline-secondary" onClick={() => addAt(addZone)}>
                + Zonă
              </button>
              <button type="button" className="btn btn-outline-secondary" onClick={() => add(addDock(layout))}>
                + Rampă
              </button>
              <button type="button" className="btn btn-outline-secondary" onClick={() => addAt(addEquipment)}>
                + Echipament
              </button>
            </div>
            <div className="btn-group btn-group-sm" role="group" aria-label="Istoric">
              <button
                type="button"
                className="btn btn-outline-secondary"
                title="Anulează (Ctrl+Z)"
                disabled={!editor.past.length}
                onClick={() => change({ type: 'undo' })}
              >
                Anulează
              </button>
              <button
                type="button"
                className="btn btn-outline-secondary"
                title="Refă (Ctrl+Y)"
                disabled={!editor.future.length}
                onClick={() => change({ type: 'redo' })}
              >
                Refă
              </button>
            </div>
          </>
        )}
        <div className="btn-group btn-group-sm" role="group" aria-label="Vederea">
          {(
            [
              ['plan', 'Plan'],
              ['3d', '3D'],
            ] as const
          ).map(([value, label]) => (
            <button
              key={value}
              type="button"
              className={mode === value ? 'btn btn-outline-secondary active' : 'btn btn-outline-secondary'}
              aria-pressed={mode === value}
              onClick={() => show(value)}
            >
              {label}
            </button>
          ))}
        </div>
        {mode === 'plan' && (
          <div className="btn-group btn-group-sm" role="group" aria-label="Zoom">
            <button type="button" className="btn btn-outline-secondary" aria-label="Micșorează" onClick={() => plan.current?.zoom(1.4)}>
              −
            </button>
            <button type="button" className="btn btn-outline-secondary" onClick={() => plan.current?.fit()}>
              Toată hala
            </button>
            <button type="button" className="btn btn-outline-secondary" aria-label="Mărește" onClick={() => plan.current?.zoom(0.7)}>
              +
            </button>
          </div>
        )}
        <span className={problem ? 'layout-status text-danger' : 'layout-status'} role="status">
          {status.join(' · ')}
        </span>
        <div className="layout-toolbar-end">
          <button type="button" className="btn btn-sm btn-outline-secondary" aria-haspopup="dialog" onClick={() => setDialog({ kind: 'versions' })}>
            Versiuni
          </button>
          <button type="button" className="btn btn-sm btn-outline-secondary" onClick={exportLayout}>
            Export
          </button>
          {canEdit && (
            <>
              <label className="btn btn-sm btn-outline-secondary mb-0">
                Import
                <input type="file" accept="application/json,.json" className="visually-hidden" onChange={importLayout} />
              </label>
              <button type="button" className="btn btn-sm btn-primary" aria-haspopup="dialog" onClick={() => void askPublish()}>
                Publică
              </button>
            </>
          )}
        </div>
      </section>

      <div className="layout-main">
        <section className="app-card layout-canvas" aria-label="Planul depozitului">
          <LayoutPlan
            ref={plan}
            layout={layout}
            selection={selection}
            invalid={invalid}
            readOnly={!canEdit}
            hidden={mode !== 'plan'}
            onSelect={(choice, additive) => dispatch({ type: 'pick', id: choice?.id ?? null, additive })}
            onMove={(ids, dx, dz) => commit(move(layout, ids, dx, dz))}
          />
          {sceneOpened && (
            <Suspense
              fallback={
                <p className="locations-3d-message" role="status">
                  Se pregătește vederea 3D…
                </p>
              }
            >
              <LayoutScene
                layout={layout}
                rack={picked.find((each) => each.kind === 'rack')?.item.id ?? null}
                active={mode === '3d'}
                onPickRack={(id) => dispatch({ type: 'select', ids: id ? [id] : [] })}
              />
            </Suspense>
          )}
          {mode === 'plan' && (
            <p className="layout-hint">
              {canEdit
                ? 'Clic ca să alegi, Shift + clic pentru mai multe. Ctrl/⌘ + C copiază, Ctrl/⌘ + V lipește. Trage ca să muți (Alt: fără fixare). Rotița mărește sau micșorează, trage pe fundal ca să muți planul. R rotește, Delete șterge, săgețile mută cu 10 cm (Shift: 1 m).'
                : 'Clic pe un element ca să-i vezi măsurile. Rotița: zoom; trage pe fundal: mută planul.'}
            </p>
          )}
        </section>
        <LayoutInspector layout={layout} picked={picked} issues={issues} canEdit={canEdit} onField={field} onAction={act} />
      </div>

      {dialog?.kind === 'generate' && <GeneratorDialog layout={layout} onGenerate={generated} onClose={() => setDialog(null)} />}
      {dialog?.kind === 'publish' && (
        <PublishDialog
          preview={dialog.preview}
          published={state.published?.number ?? null}
          onPublish={async () => {
            await publish.mutateAsync({ data: { revision: save.revision() } })
            toast('Configurația e publicată: locațiile sunt la zi.')
          }}
          onClose={() => setDialog(null)}
        />
      )}
      {dialog?.kind === 'versions' && (
        <VersionsDialog canEdit={canEdit} onRestore={(number) => void restoreVersion(number)} onClose={() => setDialog(null)} />
      )}
    </div>
  )
}
