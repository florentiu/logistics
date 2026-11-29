import { Link, getRouteApi, useNavigate } from '@tanstack/react-router'
import { useEffect, useEffectEvent, useMemo, useReducer, useRef, useState } from 'react'
import {
  useDeleteApiLoadPlansId,
  useGetApiLoadPlansIdSuspense,
  useGetApiLoadPlansSpacesSuspense,
  usePutApiLoadPlansId,
  type CargoSpace,
  type LoadPlan,
} from '../api/generated.ts'
import { ApiError } from '../api/http.ts'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import type { HoldSpace } from '../three/load-plan-view.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { count, dayTimeOf, formatDecimal, timeOf } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { toast } from '../ui/toast.ts'
import { stopColor } from '../ui/tokens.ts'
import type { Balance } from './balance.ts'
import { GoodsList } from './goods-list.tsx'
import { dragged, editorReducer, initialState, planToSave, rotated, spaceReady, summaryOf, type Dragged, type EditorState, type Unit } from './load-plan-editor.ts'
import type { Box } from './packing.ts'
import { PlanScene } from './plan-scene.tsx'
import { SpaceFields } from './space-fields.tsx'

const route = getRouteApi('/_app/load-plans/$id')

/** Liniștea după ultima schimbare, până la salvare. */
const SAVE_AFTER_MS = 800
/** Pauza după ultima cifră scrisă în marfă sau în spațiu, până la așezarea din nou. */
const ARRANGE_AFTER_MS = 300

const CTU =
  'Codul CTU, anexa 7: la container, centrul de greutate al mărfii stă în banda din mijloc, lată de 5% din lungime ' +
  '(±2,5%, verde pe podea); până la 10% (galben) doar cu spreadere care compensează. La camion, limitele sunt în diagrama lui.'

const message = (error: unknown) => (error instanceof Error ? error.message : String(error))
const metres = (mm: number) => formatDecimal(mm / 1000, 2)
const whole = (value: number) => formatDecimal(value, 0)
const MOVE_HINT = 'Trage o bucată ca s-o muți; R o rotește, Ctrl Z anulează mutarea.'

/** Toate problemele unui refuz al serverului (422, `problems`), sau doar mesajul lui. */
function problemsOf(error: unknown): string[] {
  const problem = error instanceof ApiError ? error.problem : undefined
  const problems = typeof problem === 'object' && problem !== null && 'problems' in problem ? problem.problems : undefined
  return Array.isArray(problems) && problems.length ? problems.map(String) : [message(error)]
}

type SaveStatus = { text: string; tone: 'muted' | 'warning' | 'danger' }

/**
 * Salvarea: după fiecare schimbare (revision), când se face liniște, peste versiunea văzută. Una salvată între timp
 * (409) sau ștearsă (404) oprește salvarea: pagina nu mai arată ce e pe server. La plecarea de pe pagină, ce aștepta
 * liniștea (și o așezare neterminată) se salvează pe loc.
 */
function useAutosave(id: number, plan: LoadPlan, state: EditorState) {
  const { mutateAsync: put } = usePutApiLoadPlansId()
  const [status, setStatus] = useState<SaveStatus>({ text: `Salvată ${dayTimeOf(plan.savedAt!)} · ${plan.savedBy}`, tone: 'muted' })
  const version = useRef(plan.version ?? 0)
  const timer = useRef<number | undefined>(undefined)
  const saving = useRef(false)
  const again = useRef(false)
  const stopped = useRef(false)
  // o schimbare venită cât se salva: încă o salvare, după cea de acum
  const [retries, setRetries] = useState(0)

  // salvează starea dată (implicit, cea de acum: funcția citește mereu ultima stare)
  const persist = useEffectEvent(async (current: EditorState = state) => {
    if (saving.current) {
      again.current = true
      return
    }
    const body = planToSave(current)
    if (!body) {
      setStatus({ text: 'Nesalvată: completează numele, măsurile și marfa.', tone: 'warning' })
      return
    }
    saving.current = true
    setStatus({ text: 'Se salvează…', tone: 'muted' })
    try {
      const { plan: saved } = await put({ id, data: { plan: { ...body, version: version.current } } })
      version.current = saved.version ?? version.current
      setStatus({ text: `Salvată la ${timeOf(saved.savedAt!)}`, tone: 'muted' })
    } catch (error) {
      if (error instanceof ApiError && (error.status === 409 || error.status === 404)) {
        stopped.current = true
        setStatus({ text: error.message, tone: 'danger' })
        toast(error.message, 'danger')
      } else {
        setStatus({ text: `Nesalvată: ${problemsOf(error)[0]}`, tone: 'danger' })
      }
    } finally {
      saving.current = false
      if (again.current && !stopped.current) {
        again.current = false
        setRetries((count) => count + 1)
      }
    }
  })
  const flush = useEffectEvent(() => {
    const pending = timer.current !== undefined || state.arrangeDue
    window.clearTimeout(timer.current)
    timer.current = undefined
    if (pending && !stopped.current) void persist(state.arrangeDue ? editorReducer(state, { type: 'arrange' }) : state)
  })

  // după o schimbare de salvat, liniștea: temporizatorul rămâne peste alte randări, până la schimbarea următoare
  useEffect(() => {
    if (state.revision === 0 || stopped.current) return
    setStatus({ text: 'Nesalvată…', tone: 'muted' })
    window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => {
      timer.current = undefined
      void persist()
    }, SAVE_AFTER_MS)
  }, [state.revision, retries])

  useEffect(() => () => flush(), [])

  return {
    status,
    /** Salvarea se oprește (o ștergere pornește); `resume`: ștergerea n-a reușit, salvarea reia. */
    stop() {
      window.clearTimeout(timer.current)
      timer.current = undefined
      stopped.current = true
    },
    resume() {
      stopped.current = false
    },
  }
}

/** Centrul de greutate: lângă mijloc, doar cu spreadere, prea departe, sau după diagrama camionului; abaterile. */
function BalanceText({ balance: { along, across, low } }: { balance: Balance }) {
  const [tone, text] = {
    ok: ['success', 'lângă mijloc'],
    spreader: ['warning', 'doar cu spreadere care compensează'],
    off: ['danger', 'prea departe de mijloc: mută marfa'],
    diagram: ['muted', 'după diagrama de încărcare a vehiculului'],
  }[along.level]
  return (
    <>
      <span title={CTU}>
        <StatusChip title={text} tone={tone} />
      </span>
      <span className="mono">
        {metres(Math.abs(along.offset))} m {along.offset >= 0 ? 'spre uși' : 'spre capăt'} ({formatDecimal(along.ratio * 100, 1)}% din lungime)
      </span>
      {Math.abs(across.offset) >= 1 && <span className="mono">{metres(Math.abs(across.offset))} m de la mijlocul lățimii</span>}
      {!low && <span className="text-danger">sus: peste jumătatea înălțimii, pune marfa grea jos</span>}
    </>
  )
}

/**
 * O simulare de încărcare: spațiul și marfa în stânga; în dreapta, așezarea automată și mutarea de mână în 3D, cu
 * echilibrul după Codul CTU. Fiecare schimbare se salvează singură (useAutosave).
 */
function Editor({ id, plan, spaces }: { id: number; plan: LoadPlan; spaces: CargoSpace[] }) {
  const navigate = useNavigate()
  const [state, dispatch] = useReducer(editorReducer, plan, initialState)
  const autosave = useAutosave(id, plan, state)
  const { mutateAsync: remove } = useDeleteApiLoadPlansId()
  const [deleting, setDeleting] = useState(false)
  const [moving, setMoving] = useState<string | null>(null) // ce spune tragerea de acum
  const drag = useRef<(Dragged & { index: number; original: Box<Unit> }) | null>(null)
  const { draft, layout, selected, history } = state

  // fiecare marfă are culoarea ei: a opririi cu numărul ei din listă
  const goodsIds = JSON.stringify(draft.goods.map((goods) => goods.id))
  const colors = useMemo(() => new Map((JSON.parse(goodsIds) as string[]).map((goodsId, i) => [goodsId, stopColor(i + 1)])), [goodsIds])
  const colorOf = useMemo(() => (item: Unit) => colors.get(item.goods) ?? stopColor(1), [colors])
  const summary = useMemo(() => summaryOf({ layout }), [layout])
  const hold = useMemo<HoldSpace | null>(
    () => (spaceReady(layout.space) ? { body: layout.space.body, length: layout.space.length!, width: layout.space.width!, height: layout.space.height! } : null),
    [layout.space],
  )
  const balance = useMemo(
    () => ({ centre: summary.balance?.centre ?? null, level: summary.balance?.along.level, bands: layout.space.kind === 'container' }),
    [summary, layout.space.kind],
  )

  // marfa sau spațiul scrise: așezarea din nou, după o pauză în tastare
  useEffect(() => {
    if (!state.arrangeDue) return
    const timer = window.setTimeout(() => dispatch({ type: 'arrange' }), ARRANGE_AFTER_MS)
    return () => window.clearTimeout(timer)
  }, [state.arrangeDue, draft])

  /** Cum se descrie locul unei bucăți: „Palet EUR: 1.200 mm de la capăt, 0 mm de la stânga, pe podea”. */
  function describe(box: Box<Unit>) {
    const goods = draft.goods.find((each) => each.id === box.item.goods)
    return `${goods?.name ?? 'Marfa'}: ${whole(box.x)} mm de la capăt, ${whole(box.z)} mm de la stânga${box.y ? `, pe ${whole(box.y)} mm` : ', pe podea'}`
  }

  function rotate() {
    if (selected === null) return
    const turned = rotated(state, selected)
    if (turned.problem) toast(turned.problem.startsWith('Are marfă') ? turned.problem : `Nu se poate roti aici: ${turned.problem}.`, 'warning')
    else dispatch({ type: 'move', index: selected, box: turned.box })
  }

  const keys = useEffectEvent((event: KeyboardEvent) => {
    if (event.defaultPrevented || event.isComposing) return
    if (event.target instanceof Element && event.target.closest('input, select, textarea, .modal')) return
    if ((event.ctrlKey || event.metaKey) && !event.altKey && event.key.toLowerCase() === 'z') {
      event.preventDefault()
      dispatch({ type: 'undo' })
    } else if (!event.ctrlKey && !event.metaKey && !event.altKey && event.key.toLowerCase() === 'r') {
      rotate()
    } else if (event.key === 'Escape' && selected !== null) {
      dispatch({ type: 'select', index: null })
    }
  })
  useEffect(() => {
    const onKeyDown = (event: KeyboardEvent) => keys(event)
    document.addEventListener('keydown', onKeyDown)
    return () => document.removeEventListener('keydown', onKeyDown)
  }, [])

  function onDrag(index: number, corner: { x: number; z: number }) {
    const original = drag.current?.original ?? layout.placed[index]!
    const next = dragged(state, index, corner)
    drag.current = { ...next, index, original }
    if (next.blocked) {
      setMoving(next.blocked)
      return null
    }
    setMoving(next.problem ? `Nu poate sta aici: ${next.problem}.` : `${describe(next.box)}.`)
    return { box: next.box, allowed: !next.problem }
  }

  function onDrop(index: number) {
    const current = drag.current
    drag.current = null
    setMoving(null)
    if (!current) return null
    if (current.blocked || current.problem) {
      toast(current.blocked ?? `Rămâne unde era: ${current.problem}.`, 'warning')
      dispatch({ type: 'select', index })
      return current.original
    }
    dispatch({ type: 'move', index, box: current.box })
    return null
  }

  const chosen = selected === null ? undefined : layout.placed[selected]
  const space = layout.space

  return (
    <div className="loadplan">
      <title>{`${draft.name || 'Simulare'} · Logistics`}</title>
      <TitleActions>
        <div className="loadplan-actions">
          <span className={`loadplan-save small text-${autosave.status.tone === 'muted' ? 'body-secondary' : autosave.status.tone}`} role="status">
            {autosave.status.text}
          </span>
          {/* un drum spre listă, nu un tab: activ doar pe adresa ei, nu și pe a unei simulări */}
          <Button asChild variant="outline" size="sm">
            <Link to="/load-plans" activeOptions={{ exact: true }}>
              Toate simulările
            </Link>
          </Button>
          <Button type="button" variant="destructive" size="sm" onClick={() => setDeleting(true)}>
            Șterge
          </Button>
        </div>
      </TitleActions>

      <section className="app-card loadplan-side" aria-label="Spațiul și marfa">
        <SpaceFields state={state} spaces={spaces} dispatch={dispatch} />
        <GoodsList state={state} colors={colors} dispatch={dispatch} />
      </section>

      <PlanScene
        space={hold}
        truck={space.kind === 'truck'}
        boxes={layout.placed}
        colorOf={colorOf}
        selected={selected}
        balance={balance}
        onSelect={(index) => dispatch({ type: 'select', index })}
        onDrag={onDrag}
        onDrop={onDrop}
        tools={
          <>
            <Button type="button" variant="outline" size="sm" disabled={selected === null} title="Rotește bucata aleasă cu 90° (R)" onClick={rotate}>
              Rotește
            </Button>
            <Button type="button" variant="outline" size="sm" disabled={history.length === 0} title="Anulează ultima mutare (Ctrl Z)" onClick={() => dispatch({ type: 'undo' })}>
              Anulează
            </Button>
            <Button type="button" size="sm" onClick={() => dispatch({ type: 'arrange', undoable: true })}>
              Așază automat
            </Button>
          </>
        }
      >
        <div className="loadplan-move" role="status">
          {moving ?? (chosen ? `${describe(chosen)}. Trage-o, sau R ca s-o rotești.` : MOVE_HINT)}
        </div>
        <dl className="loadplan-summary">
          <div>
            <dt>Puse</dt>
            <dd>
              {whole(summary.placed)} din {count(summary.total, 'bucată', 'bucăți')}
              {summary.total > summary.placed && <span className="text-danger"> · {whole(summary.total - summary.placed)} afară</span>}
            </dd>
          </div>
          <div>
            <dt>Volum</dt>
            <dd className="mono">{whole(summary.volume * 100)}%</dd>
          </div>
          <div>
            <dt>Greutate</dt>
            <dd className="mono">
              {whole(summary.kg)}
              {space.payload ? ` din ${whole(space.payload)}` : ''} kg
            </dd>
          </div>
          <div>
            <dt>Podea</dt>
            <dd className="mono">
              {metres(summary.floor)} din {metres(space.length ?? 0)} m
            </dd>
          </div>
          <div className="loadplan-balance">
            <dt>Centrul de greutate</dt>
            <dd>{summary.balance ? <BalanceText balance={summary.balance} /> : '—'}</dd>
          </div>
        </dl>
      </PlanScene>

      {deleting && (
        <ActionDialog
          title={`Ștergi simularea „${draft.name}”?`}
          submit="Șterge simularea"
          onClose={() => setDeleting(false)}
          onSubmit={async () => {
            autosave.stop()
            try {
              await remove({ id })
            } catch (error) {
              autosave.resume()
              throw error
            }
            toast('Simularea s-a șters.')
            void navigate({ to: '/load-plans' })
          }}
        >
          <p className="mb-0">Marfa și așezarea ei se pierd. Nu se poate anula.</p>
        </ActionDialog>
      )}
    </div>
  )
}

/** Simularea din adresă, cu spațiile standard (pentru „Valorile standard”); încărcate deja de rută. */
export function LoadPlanPage() {
  const { id } = route.useParams()
  const { data } = useGetApiLoadPlansIdSuspense(id)
  const { data: catalog } = useGetApiLoadPlansSpacesSuspense()
  return <Editor key={id} id={id} plan={data.plan} spaces={catalog.spaces} />
}
