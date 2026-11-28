import { useEffect, useRef, useState } from 'react'
import { usePostApiPicksIdRoute, type OpenPickEntry, type PickLineEntry } from '../api/generated.ts'
import { createPickSimulation, type PickSimulation as Simulation, type SimulationState } from '../three/warehouse/pick-sim.ts'
import type { WarehouseView } from '../three/warehouse/view.ts'
import { count, formatNumber } from '../ui/format.ts'
import { Icon } from '../ui/icon.tsx'
import { StepButton } from '../ui/step-button.tsx'
import type { Layout, Slot } from './layout.ts'
import { FORKLIFT, lineOrder, planRoute, type Phase, type PlanName, type Route, type Skipped } from './pick-route.ts'

// Simularea culegerii în Locații 3D (?pick=id): traseul stivuitorului pentru o listă de cules, în ordinea listei și în
// cea mai scurtă (pick-route.ts), cu distanța, timpul estimat și opririle; stivuitorul merge pe el în desen
// (three/warehouse/pick-sim.ts), pornit, oprit, grăbit, urmărit de cameră. Traseul scurt se poate pune pe listă: în
// Culegere, rândurile apar apoi în ordinea lui. Simularea merge cât stă componenta pe ecran, și cât panoul arată o
// locație sau un rând (hidden).

const SPEEDS = [1, 5, 20]
const PLANS: { name: PlanName; label: string }[] = [
  { name: 'short', label: 'Traseul scurt' },
  { name: 'list', label: 'Ordinea listei' },
]
const PHASES: Record<Exclude<Phase, 'done'>, string> = {
  drive: 'merge',
  turn: 'se întoarce spre raft',
  lift: 'ridică furcile',
  handle: 'ia marfa',
  lower: 'coboară furcile',
  back: 'pleacă mai departe',
}
const SKIPPED: Record<Skipped['reason'], string> = { missing: 'fără stoc', 'off-plan': 'nu e pe plan', unreachable: 'stivuitorul nu ajunge acolo' }

/** Camera care urmărește stivuitorul: de sus, peste rafturi (altfel ar intra în ele, pe culoarele înguste). */
const FOLLOW = { offset: { x: 2.5, y: 11, z: 6.5 } }

/** mm:ss */
function clock(seconds: number) {
  const s = Math.max(0, Math.round(seconds))
  return `${String(Math.floor(s / 60)).padStart(2, '0')}:${String(s % 60).padStart(2, '0')}`
}

/** „45 s”, „12 min”, „1 h 05 min” */
function minutes(seconds: number) {
  if (seconds < 90) return `${Math.round(seconds)} s`
  const m = Math.round(seconds / 60)
  return m < 60 ? `${m} min` : `${Math.floor(m / 60)} h ${String(m % 60).padStart(2, '0')} min`
}

const meters = (m: number) => `${formatNumber(Math.round(m))} m`
const positions = (total: number) => count(total, 'poziție', 'poziții')

/** Alegerea unei liste de cules, pentru simulare (în panoul depozitului și în cel al simulării). */
export function PickChooser({ picks, selected = null, onPick }: { picks: OpenPickEntry[]; selected?: number | null; onPick: (id: number) => void }) {
  if (picks.length === 0) return <p className="locations-note">Nicio listă de cules acum: se fac din comenzi, în Culegere.</p>
  return (
    <div className="pick-sim-choose">
      <label className="visually-hidden" htmlFor="pick-sim-choose">
        Lista de cules
      </label>
      <select
        id="pick-sim-choose"
        className="form-select form-select-sm"
        value={selected ?? ''}
        onChange={(event) => event.target.value && onPick(Number(event.target.value))}
      >
        {selected === null && <option value="">Alege o listă de cules…</option>}
        {picks.map((pick) => (
          <option key={pick.id} value={pick.id}>
            {pick.order} · {pick.client} · {positions(pick.lines.length)}
          </option>
        ))}
      </select>
    </div>
  )
}

/** Ce face stivuitorul acum, într-o propoziție. */
function nowText(state: SimulationState<PickLineEntry>, route: Route<PickLineEntry>) {
  const { time, pose } = state
  if (pose.phase === 'done') return time > 0 ? `Gata: ${count(pose.done, 'oprire', 'opriri')}, înapoi la ${route.start.name.toLowerCase()}.` : ''
  if (pose.stop) return `Oprirea ${pose.number}: ${pose.stop.code}, ${PHASES[pose.phase]}.`
  if (time > 0) return `Stivuitorul ${PHASES.drive}${pose.done ? `, după ${count(pose.done, 'oprire', 'opriri')}` : ''}.`
  return 'Gata de plecare.'
}

type Props = {
  view: WarehouseView | null
  layout: Layout
  slots: Slot[]
  /** Lista de simulat și toate listele deschise (de ales alta). */
  pick: OpenPickEntry
  picks: OpenPickEntry[]
  /** Panoul arată acum o locație sau un rând: simularea merge mai departe, fără panoul ei. */
  hidden: boolean
  onPick: (id: number) => void
  onClose: () => void
}

export function PickSimulation({ view, layout, slots, pick, picks, hidden, onPick, onClose }: Props) {
  const [route, setRoute] = useState<Route<PickLineEntry> | 'failed' | null>(null)
  const sim = useRef<Simulation<PickLineEntry> | null>(null) // piesele simulării, cât e vederea
  const [state, setState] = useState<SimulationState<PickLineEntry> | null>(null)
  const [planName, setPlanName] = useState<PlanName>('short')
  const [speed, setSpeed] = useState(5)
  const [following, setFollowing] = useState(false)
  const saveRoute = usePostApiPicksIdRoute()

  // traseul, în afara desenării panoului: întâi se vede „Se calculează traseul…” (la hale mari durează puțin)
  useEffect(() => {
    const timer = setTimeout(() => {
      try {
        setRoute(planRoute(layout, slots, pick.lines))
      } catch (error) {
        console.error(error)
        setRoute('failed')
      }
    })
    return () => clearTimeout(timer)
  }, [layout, slots, pick.lines])

  // piesele simulării, în scena vederii; panoul se schimbă cel mult de 10 ori pe secundă, dar imediat la alt plan, la
  // o oprire nouă și la pornit sau oprit
  useEffect(() => {
    if (!view) return
    let shown: { at: number; timeline: SimulationState['timeline']; stop: string | null; playing: boolean } | null = null
    const created = createPickSimulation<PickLineEntry>(view, {
      onChange: (next) => {
        const at = performance.now()
        const stop = next.pose.stop?.code ?? null
        if (shown && at - shown.at < 100 && next.timeline === shown.timeline && stop === shown.stop && next.playing === shown.playing) return
        shown = { at, timeline: next.timeline, stop, playing: next.playing }
        setState(next)
      },
    })
    sim.current = created
    return () => {
      created.dispose()
      sim.current = null
    }
  }, [view])

  const ready = route !== null && route !== 'failed' && route.stops.length > 0 ? route : null
  // după simulare (ea se face din nou cu vederea): planul arătat, viteza și camera care urmărește
  useEffect(() => {
    if (ready) sim.current?.show(ready, ready.plans[planName])
  }, [view, ready, planName])
  useEffect(() => {
    sim.current?.setSpeed(speed)
  }, [view, speed])
  useEffect(() => {
    const forklift = sim.current?.forklift
    if (!view || !forklift || !following) return
    view.follow(forklift, FOLLOW)
    return () => view.follow(null)
  }, [view, following])

  if (hidden) return null

  const head = (
    <>
      <PickChooser picks={picks} selected={pick.id} onPick={onPick} />
      <p className="locations-note">
        {pick.client} · {positions(pick.lines.length)}
        {pick.routed ? ' · în ordinea traseului' : ''}
      </p>
    </>
  )
  const close = (
    <button type="button" className="btn btn-sm btn-outline-secondary" onClick={onClose}>
      Închide simularea
    </button>
  )
  const skipped = route && route !== 'failed' && route.skipped.length > 0 && (
    <p className="locations-note text-danger">
      În afara traseului: {route.skipped.map(({ line, reason }) => `${line.location ?? line.name} (${SKIPPED[reason]})`).join(', ')}.
    </p>
  )

  if (!view) {
    return (
      <>
        {head}
        <p className="locations-note">Simularea are nevoie de desenul 3D.</p>
        <div className="locations-actions">{close}</div>
      </>
    )
  }
  if (route === null || route === 'failed' || !ready) {
    return (
      <>
        {head}
        {route === null ? (
          <p className="locations-hint">Se calculează traseul…</p>
        ) : route === 'failed' ? (
          <p className="locations-note text-danger">Traseul nu s-a putut calcula.</p>
        ) : (
          <p className="locations-note">Nicio locație de pe plan de cules în lista asta.</p>
        )}
        {skipped}
        <div className="locations-actions">{close}</div>
      </>
    )
  }

  const { list, short } = ready.plans
  const plan = ready.plans[planName]
  const saved = list.distance - short.distance
  const share = list.distance > 0 ? Math.round((100 * saved) / list.distance) : 0
  const steps = (state?.timeline.steps ?? []).filter((step) => step.kind === 'stop')
  const playing = state?.playing ?? false
  const time = state?.time ?? 0
  const duration = state?.timeline.duration ?? 0
  const pose = state?.pose

  return (
    <>
      {head}
      <div className="btn-group btn-group-sm pick-sim-plans" role="group" aria-label="Ordinea opririlor">
        {PLANS.map(({ name, label }) => (
          <button
            key={name}
            type="button"
            className={name === planName ? 'btn btn-outline-secondary active' : 'btn btn-outline-secondary'}
            aria-pressed={name === planName}
            onClick={() => setPlanName(name)}
          >
            {label}
          </button>
        ))}
      </div>
      <dl className="locations-figures">
        <div>
          <dt>Distanță</dt>
          <dd>{meters(plan.distance)}</dd>
        </div>
        <div>
          <dt>Timp estimat</dt>
          <dd>{minutes(plan.time)}</dd>
        </div>
        <div>
          <dt>Opriri</dt>
          <dd>{formatNumber(ready.stops.length)}</dd>
        </div>
        <div>
          <dt>{planName === 'short' ? 'Ordinea listei' : 'Traseul scurt'}</dt>
          <dd>{meters(planName === 'short' ? list.distance : short.distance)}</dd>
        </div>
      </dl>
      {saved > 0.5 ? (
        <p className="pick-sim-saving">
          Traseul scurt are cu <strong>{meters(saved)}</strong> mai puțin ({share}%) și durează cu ~{minutes(list.time - short.time)} mai puțin decât
          ordinea listei.
        </p>
      ) : (
        <p className="pick-sim-saving is-same">
          {pick.routed ? 'Lista e deja în ordinea traseului scurt.' : 'Ordinea listei e deja cea mai scurtă.'}
        </p>
      )}

      <div className="pick-sim-player">
        <button
          type="button"
          className="btn btn-sm btn-primary locations-icon"
          aria-pressed={playing}
          aria-label="Pornește sau oprește stivuitorul"
          title={playing ? 'Oprește' : 'Pornește'}
          onClick={() => (sim.current?.playing ? sim.current.pause() : sim.current?.play())}
        >
          <Icon name="player-play" className="when-off" />
          <Icon name="player-pause" className="when-on" />
        </button>
        <button
          type="button"
          className="btn btn-sm btn-outline-secondary locations-icon"
          aria-label="De la început"
          title="De la început"
          onClick={() => sim.current?.restart()}
        >
          <Icon name="player-skip-back" />
        </button>
        <div className="btn-group btn-group-sm" role="group" aria-label="Viteza">
          {SPEEDS.map((value) => (
            <button
              key={value}
              type="button"
              className={value === speed ? 'btn btn-outline-secondary active' : 'btn btn-outline-secondary'}
              aria-pressed={value === speed}
              onClick={() => setSpeed(value)}
            >
              ×{value}
            </button>
          ))}
        </div>
        <button
          type="button"
          className={following ? 'btn btn-sm btn-outline-secondary locations-icon active' : 'btn btn-sm btn-outline-secondary locations-icon'}
          aria-pressed={following}
          aria-label="Camera urmărește stivuitorul"
          title="Camera urmărește stivuitorul"
          onClick={() => setFollowing(!following)}
        >
          <Icon name="current-location" />
        </button>
      </div>
      <div className="pick-sim-progress">
        <div className="progress" role="presentation">
          <div className="progress-bar" style={{ width: `${duration ? (100 * time) / duration : 0}%` }} />
        </div>
        <span className="mono">
          {clock(time)} / {clock(duration)}
        </span>
      </div>
      <p className="pick-sim-now" role="status">
        {state ? nowText(state, ready) : 'Gata de plecare.'}
      </p>

      <ol className="pick-sim-stops" aria-label="Opririle">
        {steps.map((step) => {
          const current = pose?.number === step.number
          const done = !current && (pose?.done ?? 0) >= step.number
          return (
            <li key={step.number} className={current ? 'is-current' : done ? 'is-done' : undefined}>
              <button type="button" className="pick-sim-stop" title={`Sari la oprirea ${step.number}`} onClick={() => sim.current?.seek(step.start)}>
                <span className="pick-sim-number">{step.number}</span>
                <span className="pick-sim-what">
                  <span className="mono">{step.stop.code}</span>
                  {step.stop.lines.map((line) => (
                    <span key={line.index} className="pick-sim-line">
                      {line.name} · {formatNumber(line.quantity)} {line.unit}
                    </span>
                  ))}
                </span>
                <span className="mono pick-sim-eta">{clock(step.start)}</span>
              </button>
            </li>
          )
        })}
      </ol>
      {skipped}

      <div className="locations-actions">
        {saved > 0.5 && (
          <StepButton
            className="btn btn-sm btn-primary"
            onRun={async () => {
              await saveRoute.mutateAsync({
                id: pick.id,
                data: { order: lineOrder(pick.lines, ready, short), version: pick.version, meters: Math.round(short.distance) },
              })
              return `Lista ${pick.order} e acum în ordinea traseului scurt (${meters(short.distance)}).`
            }}
          >
            Pune traseul scurt pe listă
          </StepButton>
        )}
        {close}
      </div>
      <p className="locations-note">
        Estimare: stivuitorul merge cu {formatNumber(FORKLIFT.speed)} m/s, furcile urcă cu {formatNumber(FORKLIFT.lift)} m/s, {FORKLIFT.handle} s
        pentru fiecare produs luat și {FORKLIFT.turn} s pentru întors la fiecare raft. Pleacă de la {ready.start.name.toLowerCase()} și se întoarce
        acolo.
      </p>
    </>
  )
}
