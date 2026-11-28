import { getRouteApi } from '@tanstack/react-router'
import { Suspense, lazy, useEffect, useEffectEvent, useImperativeHandle, useMemo, useReducer, useRef, useState, type Ref } from 'react'
import { useGetApiWarehouseLayoutSuspense } from '../api/generated.ts'
import { count } from '../ui/format.ts'
import { toast } from '../ui/toast.ts'
import { normalizeLayout, type Layout } from './layout.ts'
import { addDock, addEquipment, addRack, addZone, addClass, duplicateRack, move, pairRack, remove, removeClass, rotateRack } from './layout-edit.ts'
import { editorReducer, initialEditor, pickedOf } from './layout-editor.ts'
import { fieldChange, toggleCell, type FieldInput } from './layout-fields.ts'
import { LayoutInspector, type InspectorAction } from './layout-inspector.tsx'
import { createPlan, type Plan, type PlanPick } from './layout-plan.ts'
import { locationCount, validate } from './layout-rules.ts'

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

/**
 * Configurația depozitului: editorul. Planul văzut de sus (sau 3D-ul), proprietățile elementului ales, anularea și
 * refacerea, regulile verificate pe loc (aceleași ca în server), copierea și lipirea, tastatura. ?row=C alege rândul C
 * (de exemplu din Locații); ?view=3d deschide 3D-ul. Cine nu e administrator o vede, fără s-o poată schimba.
 */
export function LayoutPage() {
  const search = route.useSearch()
  const { data: state } = useGetApiWarehouseLayoutSuspense() // încărcată deja de rută
  const canEdit = state.canEdit
  const [editor, dispatch] = useReducer(editorReducer, null, () => {
    const layout = normalizeLayout(state.draft.layout)
    const asked = search.row ? layout.racks.find((rack) => rack.row === search.row?.toUpperCase()) : undefined
    return initialEditor(layout, asked ? [asked.id] : [])
  })
  const { layout, selection } = editor
  const [mode, setMode] = useState<'plan' | '3d'>(search.view === '3d' ? '3d' : 'plan')
  // 3D-ul, odată deschis, rămâne (cu camera lui) și când planul e în față
  const [sceneOpened, setSceneOpened] = useState(mode === '3d')
  const plan = useRef<PlanControls>(null)

  const issues = useMemo(() => validate(layout), [layout])
  const invalid = useMemo(() => new Set(issues.flatMap((issue) => (issue.id ? [issue.id] : []))), [issues])
  const picked = useMemo(() => pickedOf(editor), [editor])
  const [first] = picked
  const changed = state.changed || editor.past.length > 0 || editor.future.length > 0

  /** Un document nou, dacă omul poate schimba configurația (cu alegerea de după, dacă e alta). */
  function commit(next: Layout, select?: string[]) {
    if (canEdit) dispatch({ type: 'commit', layout: next, select })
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
    if (event.defaultPrevented || typing(event.target)) return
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
      dispatch({ type: 'paste', at: mode === 'plan' ? (plan.current?.cursor() ?? null) : null })
    } else if (ctrl && letter === 'z') {
      event.preventDefault()
      dispatch({ type: event.shiftKey ? 'redo' : 'undo' })
    } else if (ctrl && letter === 'y') {
      event.preventDefault()
      dispatch({ type: 'redo' })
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

  const status = [
    canEdit ? null : 'Doar de văzut',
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
                onClick={() => dispatch({ type: 'undo' })}
              >
                Anulează
              </button>
              <button
                type="button"
                className="btn btn-outline-secondary"
                title="Refă (Ctrl+Y)"
                disabled={!editor.future.length}
                onClick={() => dispatch({ type: 'redo' })}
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
        <span className="layout-status" role="status">
          {status.join(' · ')}
        </span>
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
    </div>
  )
}
