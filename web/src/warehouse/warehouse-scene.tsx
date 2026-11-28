import { useEffect, useEffectEvent, useRef, useState, useSyncExternalStore, type PointerEvent as ReactPointerEvent, type ReactNode } from 'react'
import type { WarehouseLayout } from '../api/generated.ts'
import type { FrameSummary } from '../three/frame-stats.ts'
import type { CameraPresets } from '../three/warehouse/navigation/camera.ts'
import type { WalkAction } from '../three/warehouse/navigation/walk.ts'
import { createWarehouseView, type Hit, type StockState, type WarehouseView } from '../three/warehouse/view.ts'
import { count, formatDecimal, formatNumber } from '../ui/format.ts'
import { Icon } from '../ui/icon.tsx'
import { toast } from '../ui/toast.ts'

// Depozitul în 3D (three/warehouse/view.ts), cu stocul pe locații: componenta deține vederea (o face la apariție, o
// eliberează la plecare) și o ține la zi cu ce primește — configurația, stocul, ce s-a găsit, activitatea, locația
// sau rândul ales. Unghiul, straturile, plimbarea, ajutorul, ecranul complet și contorul de cadre sunt ale ei; ce se
// alege cu un clic spune paginii. Ce stă lângă desen (children) primește vederea, după ce e făcută, și pleacă odată
// cu ea: simularea culegerii își pune piesele în scenă și le eliberează singură.

type Perspective = keyof CameraPresets

const perspectives: { value: Perspective; label: string }[] = [
  { value: 'overview', label: 'Ansamblu' },
  { value: 'top', label: 'Plan' },
  { value: 'racks', label: 'Rafturi' },
  { value: 'dock', label: 'Rampe' },
]

/** Ce se vede: hala, etichetele, texturile și harta de căldură, cel mult una (ocuparea sau activitatea). */
type Shown = { structure: boolean; labels: boolean; textures: boolean; heat: 'occupancy' | 'activity' | null }

const layerButtons: { layer: 'structure' | 'labels' | 'textures'; label: string }[] = [
  { layer: 'structure', label: 'Hala' },
  { layer: 'labels', label: 'Etichete' },
  { layer: 'textures', label: 'Texturi' },
]

/** Butoanele de mers, pe tabletă (pe un ecran cu mouse se ascund: acolo sunt tastele). */
const walkPad: { action: WalkAction; label: string; symbol: string }[] = [
  { action: 'turnLeft', label: 'Întoarce la stânga', symbol: '⟲' },
  { action: 'forward', label: 'Înainte', symbol: '▲' },
  { action: 'turnRight', label: 'Întoarce la dreapta', symbol: '⟳' },
  { action: 'left', label: 'Pas la stânga', symbol: '◀' },
  { action: 'back', label: 'Înapoi', symbol: '▼' },
  { action: 'right', label: 'Pas la dreapta', symbol: '▶' },
]

const pressed = (on: boolean, base = 'btn btn-outline-secondary') => (on ? `${base} active` : base)

type Props = {
  layout: WarehouseLayout
  stock: StockState
  /** Codurile găsite de căutare: doar ele rămân pline, cu săgeți deasupra; null: fără căutare. */
  matches: string[] | null
  /** Activitatea pe rafturi (id → 0…1), pentru stratul „Activitate”, și din câte zile e. */
  activity: Map<string, number>
  activityDays: number
  /** Locația aleasă (codul) și rândul ales (id-ul raftului); cel mult unul. */
  selected: string | null
  rack: string | null
  /** O cerere de a apropia camera de o locație: un obiect nou la fiecare cerere; null: niciuna. */
  focus: { code: string } | null
  onSelect: (hit: Hit | null) => void
  /** Contorul de cadre peste desen (?perf=1). */
  measure: boolean
  /** Ce stă lângă desen, cu vederea (null: încă nu e, sau fără WebGL). */
  children: (view: WarehouseView | null) => ReactNode
}

/** Vederea pe elementul dat, sau „unavailable” fără WebGL (panoul se vede oricum). */
function openView(container: HTMLElement, measure: boolean, onSelect: (hit: Hit | null) => void): WarehouseView | 'unavailable' {
  try {
    return createWarehouseView(container, { onSelect, keyboard: true, measure })
  } catch {
    return 'unavailable'
  }
}

/** Cum se folosesc desenul și plimbarea: tastele și mouse-ul. */
function HelpText() {
  return (
    <>
      <h3>Desenul</h3>
      <ul>
        <li>
          <kbd>W</kbd> <kbd>A</kbd> <kbd>S</kbd> <kbd>D</kbd> sau săgețile: te miști peste depozit; <kbd>Shift</kbd>: mai repede.
        </li>
        <li>
          <kbd>Q</kbd> <kbd>E</kbd>: rotești; <kbd>R</kbd> <kbd>F</kbd> (sau <kbd>+</kbd> <kbd>−</kbd>): te apropii, te depărtezi.
        </li>
        <li>Trage cu mouse-ul: rotești depozitul; cu butonul din dreapta: îl muți pe podea.</li>
        <li>Rotița: te apropii sau te depărtezi.</li>
        <li>Clic pe o locație: o alegi (în panoul din dreapta).</li>
        <li>Clic pe plăcuța de sus a unui rând: tot rândul, în față, cu datele lui.</li>
      </ul>
      <h3>Plimbarea</h3>
      <ul>
        <li>
          <kbd>W</kbd> <kbd>S</kbd> sau <kbd>↑</kbd> <kbd>↓</kbd>: mergi înainte, înapoi.
        </li>
        <li>
          <kbd>A</kbd> <kbd>D</kbd>: un pas în lături; <kbd>←</kbd> <kbd>→</kbd> sau <kbd>Q</kbd> <kbd>E</kbd>: te întorci.
        </li>
        <li>
          <kbd>Shift</kbd>: alergi. Trage cu mouse-ul: privești în jur.
        </li>
        <li>Rotița înainte: mărești; înapoi: micșorezi, apoi urci deasupra locului unde ești, în vederea obișnuită.</li>
        <li>
          <kbd>Esc</kbd>: ieși din plimbare (și din ecranul complet).
        </li>
      </ul>
    </>
  )
}

/** Ce scrie contorul: cadrele pe secundă, cât durează unul și cât lucrează procesorul, ce se desenează și câți pixeli. */
function frameText(stats: FrameSummary | null | 'idle', view: WarehouseView) {
  if (stats === 'idle') return 'În repaus: nu se desenează nimic.'
  if (!stats) return 'Se măsoară: rotește camera câteva secunde…'
  const { width, height } = view.pixels
  return [
    // sub 10 cadre pe secundă, cu o zecimală: „0,3”, nu „0”
    `${formatDecimal(stats.fps, stats.fps < 10 ? 1 : 0)} cadre/s · ${formatDecimal(stats.frameMs, 1)} ms pe cadru`,
    `procesorul: ${formatDecimal(stats.cpuMs, 1)} ms pe cadru`,
    `${formatNumber(stats.triangles)} triunghiuri · ${formatNumber(stats.calls)} apeluri`,
    `${formatNumber(width)} × ${formatNumber(height)} px · calitate ${view.quality === 'low' ? 'redusă' : 'înaltă'}`,
  ].join('\n')
}

/**
 * Contorul de cadre (?perf=1), sus în stânga, peste desen, schimbat cel mult o dată pe secundă. Scena se desenează
 * doar când se schimbă ceva: în repaus spune asta, iar cadrele pe secundă se măsoară cât se desenează încontinuu.
 * Cu procesorul puțin ocupat și totuși cadre puține, placa video nu ține pasul.
 */
function FrameCounter({ view }: { view: WarehouseView }) {
  const [text, setText] = useState(() => frameText(null, view))
  useEffect(() => {
    let shown: FrameSummary | null | 'idle' = null
    return view.onTick(() => {
      const stats = view.drawing ? view.stats : 'idle'
      if (stats === shown) return
      shown = stats
      setText(frameText(stats, view))
    })
  }, [view])
  return (
    <p className="locations-perf" aria-hidden="true">
      {text}
    </p>
  )
}

const subscribeFullscreen = (changed: () => void) => {
  document.addEventListener('fullscreenchange', changed)
  return () => document.removeEventListener('fullscreenchange', changed)
}

/** Ecranul complet: toată fereastra aplicației (mesajele și ferestrele rămân), fără barele ei (_warehouse.scss). */
function FullscreenButton() {
  const on = useSyncExternalStore(subscribeFullscreen, () => document.fullscreenElement === document.documentElement)
  if (!document.fullscreenEnabled) return null // pe unele telefoane nu se poate
  function toggle() {
    if (document.fullscreenElement) void document.exitFullscreen()
    else document.documentElement.requestFullscreen().catch(() => toast('Browserul n-a dat voie la ecran complet.', 'warning'))
  }
  return (
    <button
      type="button"
      className={pressed(on, 'btn btn-sm btn-outline-secondary locations-icon')}
      aria-pressed={on}
      aria-label={on ? 'Ieși din ecran complet' : 'Ecran complet'}
      title={on ? 'Ieși din ecran complet (Esc)' : 'Ecran complet: desenul și panoul pe tot ecranul (Esc iese)'}
      onClick={toggle}
    >
      <Icon name="maximize" className="when-off" />
      <Icon name="minimize" className="when-on" />
    </button>
  )
}

export function WarehouseScene({ layout, stock, matches, activity, activityDays, selected, rack, focus, onSelect, measure, children }: Props) {
  const container = useRef<HTMLDivElement>(null)
  const helpBox = useRef<HTMLDivElement>(null)
  const helpButton = useRef<HTMLButtonElement>(null)
  const [opened, setOpened] = useState<WarehouseView | 'unavailable' | null>(null)
  const view = opened === 'unavailable' ? null : opened
  const [perspective, setPerspective] = useState<Perspective | null>('overview')
  const [shown, setShown] = useState<Shown>({ structure: true, labels: true, textures: false, heat: null })
  const [walking, setWalking] = useState(false)
  const [help, setHelp] = useState(false)
  const selectFromView = useEffectEvent((hit: Hit | null) => onSelect(hit))

  // vederea: cât stă componenta pe ecran (fără WebGL, doar mesajul)
  useEffect(() => {
    const created = openView(container.current!, measure, (hit) => selectFromView(hit))
    setOpened(created)
    return () => {
      if (created !== 'unavailable') created.dispose()
    }
  }, [measure])

  // configurația se desenează din nou doar când s-a schimbat: o căutare sau o blocare o citesc și ele, aceeași
  const drawn = useRef<{ view: WarehouseView; content: string } | null>(null)
  useEffect(() => {
    if (!view) return
    const content = JSON.stringify(layout)
    if (drawn.current?.view === view && drawn.current.content === content) return
    drawn.current = { view, content }
    view.setLayout(layout)
  }, [view, layout])
  useEffect(() => {
    view?.setStock(stock)
  }, [view, stock])
  useEffect(() => {
    view?.setFilter(matches)
    view?.point(matches)
  }, [view, matches])
  useEffect(() => {
    view?.setLayers({ structure: shown.structure, labels: shown.labels, textures: shown.textures })
  }, [view, shown.structure, shown.labels, shown.textures])
  // harta de căldură se face din nou cu configurația (ocuparea, din stocul de acum)
  useEffect(() => {
    if (!view) return
    if (shown.heat === 'activity') {
      view.showHeat(activity)
    } else {
      view.showHeat(null)
      view.setLayers({ heat: shown.heat === 'occupancy' })
    }
  }, [view, layout, activity, shown.heat])
  useEffect(() => {
    view?.select(selected)
  }, [view, selected])
  useEffect(() => {
    view?.selectRack(rack)
  }, [view, rack])
  useEffect(() => {
    if (view && focus) view.focus(focus.code)
  }, [view, focus])

  // ajutorul se închide la un clic în afara lui și la Esc (atunci Esc nu iese și din plimbare)
  useEffect(() => {
    if (!help) return
    const outside = (event: PointerEvent) => {
      if (!helpBox.current?.contains(event.target as Node)) setHelp(false)
    }
    const escape = (event: KeyboardEvent) => {
      if (event.key !== 'Escape') return
      event.stopPropagation()
      setHelp(false)
      helpButton.current?.focus()
    }
    document.addEventListener('pointerdown', outside)
    document.addEventListener('keydown', escape)
    return () => {
      document.removeEventListener('pointerdown', outside)
      document.removeEventListener('keydown', escape)
    }
  }, [help])

  function look(value: Perspective) {
    setPerspective(value)
    view?.setPerspective(value) // o plimbare se oprește (onExit)
  }

  function walk() {
    if (!view) return
    if (walking) {
      view.walk(false)
      setWalking(false)
      return
    }
    // din fața locației alese, sau de unde privește camera; Esc, rotița sau o configurație nouă o încheie
    view.walk(true, { onExit: () => setWalking(false) })
    setWalking(true)
    setPerspective(null)
  }

  const hold = (action: WalkAction, on: boolean) => (event: ReactPointerEvent) => {
    event.preventDefault()
    view?.walkPress(action, on)
  }

  // unghiurile care există (cameraPresets): rafturile și rampele, doar dacă sunt
  const available = (value: Perspective) =>
    value === 'racks' ? (layout.racks?.length ?? 0) > 0 : value === 'dock' ? (layout.docks?.length ?? 0) > 0 : true

  return (
    <>
      <section className="app-card locations-scene" aria-labelledby="locations-scene-title">
        <h2 className="visually-hidden" id="locations-scene-title">
          Depozitul în 3D
        </h2>
        {/* în stânga unghiurile, la mijloc ce se vede, în dreapta ajutorul și plimbarea: plutesc sus, peste desen */}
        <div className="locations-camera">
          <div className="btn-group btn-group-sm" role="group" aria-label="Unghiul de vizualizare">
            {perspectives
              .filter(({ value }) => available(value))
              .map(({ value, label }) => (
                <button
                  key={value}
                  type="button"
                  className={pressed(perspective === value)}
                  aria-pressed={perspective === value}
                  disabled={!view}
                  onClick={() => look(value)}
                >
                  {label}
                </button>
              ))}
          </div>
          <div className="btn-group btn-group-sm" role="group" aria-label="Ce se vede">
            {layerButtons.map(({ layer, label }) => (
              <button
                key={layer}
                type="button"
                className={pressed(shown[layer])}
                aria-pressed={shown[layer]}
                disabled={!view}
                onClick={() => setShown((now) => ({ ...now, [layer]: !now[layer] }))}
              >
                {label}
              </button>
            ))}
            <button
              type="button"
              className={pressed(shown.heat === 'occupancy')}
              aria-pressed={shown.heat === 'occupancy'}
              disabled={!view}
              onClick={() => setShown((now) => ({ ...now, heat: now.heat === 'occupancy' ? null : 'occupancy' }))}
            >
              Ocupare
            </button>
            <button
              type="button"
              className={pressed(shown.heat === 'activity')}
              aria-pressed={shown.heat === 'activity'}
              disabled={!view}
              title={`Culegerile din ultimele ${count(activityDays, 'zi', 'zile')}, pe rânduri`}
              onClick={() => setShown((now) => ({ ...now, heat: now.heat === 'activity' ? null : 'activity' }))}
            >
              Activitate
            </button>
          </div>
          <div className="locations-camera-actions">
            <div className="locations-help" ref={helpBox}>
              <button
                type="button"
                ref={helpButton}
                className={pressed(help, 'btn btn-sm btn-outline-secondary locations-icon')}
                aria-expanded={help}
                aria-controls="locations-help"
                aria-label="Cum se folosește"
                title="Cum se folosește"
                onClick={() => setHelp(!help)}
              >
                <Icon name="info-circle" />
              </button>
              <div className="locations-help-panel" id="locations-help" hidden={!help}>
                <HelpText />
              </div>
            </div>
            <button
              type="button"
              className={pressed(walking, 'btn btn-sm btn-outline-secondary locations-icon')}
              aria-pressed={walking}
              aria-label="Plimbare"
              title="Plimbare prin depozit, la ochii unui om"
              disabled={!view}
              onClick={walk}
            >
              <Icon name="walk" />
            </button>
            <FullscreenButton />
          </div>
        </div>
        <div className="viewport" ref={container}>
          {!view && (
            <p className="locations-3d-message" role="status">
              {opened === 'unavailable'
                ? 'Vederea 3D are nevoie de WebGL, pe care browserul nu-l are. Folosește harta rafturilor.'
                : 'Se pregătește vederea 3D…'}
            </p>
          )}
          {view && measure && <FrameCounter view={view} />}
          {walking && (
            <div className="walk-help">
              <div className="walk-pad" role="group" aria-label="Mersul">
                {walkPad.map(({ action, label, symbol }) => (
                  <button
                    key={action}
                    type="button"
                    className="btn btn-light"
                    aria-label={label}
                    onPointerDown={hold(action, true)}
                    onPointerUp={hold(action, false)}
                    onPointerLeave={hold(action, false)}
                    onPointerCancel={hold(action, false)}
                  >
                    {symbol}
                  </button>
                ))}
              </div>
            </div>
          )}
        </div>
      </section>
      {children(view)}
    </>
  )
}
