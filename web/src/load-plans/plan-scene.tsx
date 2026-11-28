import { useEffect, useEffectEvent, useRef, useState, type ReactNode } from 'react'
import { createPlanView, type BalanceLevel, type HoldSpace, type Perspective, type PlanView, type PlanViewEvents } from '../three/load-plan-view.ts'
import type { Unit } from './load-plan-editor.ts'
import type { Box } from './packing.ts'

// Containerul sau remorca în 3D (three/load-plan-view.ts), cu marfa așezată: componenta deține vederea (o face la
// apariție, o eliberează la plecare) și o ține la zi cu ce primește. Unghiul, zoomul și pereții închiși sunt ai ei;
// mutarea unei bucăți o hotărăște pagina (onDrag spune ce se desenează în timpul tragerii, onDrop ce rămâne).

const perspectives: { value: Perspective; label: string }[] = [
  { value: 'overview', label: 'Ansamblu' },
  { value: 'top', label: 'De sus' },
  { value: 'side', label: 'Lateral' },
  { value: 'doors', label: 'Dinspre uși' },
]

type Props = {
  /** Spațiul de desenat (null: interiorul nu e scris încă) și dacă e un camion (eticheta din față: „Cabină”). */
  space: HoldSpace | null
  truck: boolean
  boxes: Box<Unit>[]
  colorOf: (item: Unit) => string
  selected: number | null
  /** Centrul de greutate (mm) și cât de departe e de mijloc; bands: benzile Codului CTU pe podea (la container). */
  balance: { centre: { x: number; y: number; z: number } | null; level: BalanceLevel | undefined; bands: boolean }
  onSelect: (index: number | null) => void
  /** Bucata trasă cu colțul la `corner` (mm): unde se desenează și dacă poate sta acolo; null: nu se mută. */
  onDrag: (index: number, corner: { x: number; z: number }) => { box: Box<Unit>; allowed: boolean } | null
  /** Bucata lăsată: unde se desenează la loc, dacă pagina n-o păstrează acolo (null: o păstrează). */
  onDrop: (index: number) => Box<Unit> | null
  /** Butoanele paginii de lângă unghiuri (rotirea, anularea, așezarea automată). */
  tools: ReactNode
  /** Ce stă sub scenă (ce se mută acum, rezumatul). */
  children: ReactNode
}

/** Vederea pe elementul dat, sau „unavailable” fără WebGL (marfa și cifrele se calculează oricum). */
function openView(container: HTMLElement, labels: [HTMLElement, HTMLElement], events: PlanViewEvents): PlanView<Unit> | 'unavailable' {
  try {
    return createPlanView<Unit>(container, labels, events)
  } catch {
    return 'unavailable'
  }
}

export function PlanScene({ space, truck, boxes, colorOf, selected, balance, onSelect, onDrag, onDrop, tools, children }: Props) {
  const container = useRef<HTMLDivElement>(null)
  const front = useRef<HTMLSpanElement>(null)
  const doors = useRef<HTMLSpanElement>(null)
  const [opened, setOpened] = useState<PlanView<Unit> | 'unavailable' | null>(null)
  const view = opened === 'unavailable' ? null : opened
  const [perspective, setPerspective] = useState<Perspective>('overview')
  const [closed, setClosed] = useState(false)
  const selectFromView = useEffectEvent((index: number | null) => onSelect(index))
  const dragFromView = useEffectEvent((index: number, corner: { x: number; z: number }) => {
    const shown = onDrag(index, corner)
    if (shown) view?.updateBox(index, shown.box, shown.allowed)
  })
  const dropFromView = useEffectEvent((index: number) => {
    const back = onDrop(index)
    if (back) view?.updateBox(index, back, true)
  })

  // vederea: cât stă componenta pe ecran (fără WebGL, doar mesajul)
  useEffect(() => {
    const created = openView(container.current!, [front.current!, doors.current!], {
      onSelect: (index) => selectFromView(index),
      onDrag: (index, corner) => dragFromView(index, corner),
      onDrop: (index) => dropFromView(index),
    })
    setOpened(created)
    return () => {
      if (created !== 'unavailable') created.dispose()
    }
  }, [])

  // întâi spațiul (marfa se desenează în măsurile lui), apoi marfa, alegerea și echilibrul
  useEffect(() => {
    if (view && space) view.setSpace(space)
  }, [view, space])
  useEffect(() => {
    view?.setBoxes(boxes, colorOf)
  }, [view, space, boxes, colorOf])
  useEffect(() => {
    view?.select(selected)
  }, [view, boxes, selected])
  useEffect(() => {
    view?.setBalance(balance.centre, { level: balance.level, bands: balance.bands })
  }, [view, space, balance.centre, balance.level, balance.bands])
  useEffect(() => {
    view?.setPerspective(perspective)
  }, [view, perspective])
  useEffect(() => {
    view?.setClosed(closed)
  }, [view, closed])

  return (
    <section className="app-card loadplan-scene" aria-labelledby="loadplan-scene-title">
      <header className="app-card-head">
        <h2 id="loadplan-scene-title">Încărcare 3D</h2>
        <div className="loadplan-tools">
          <div className="btn-group btn-group-sm" role="group" aria-label="Unghiul de vizualizare">
            {perspectives.map((each) => (
              <button
                key={each.value}
                type="button"
                className={perspective === each.value ? 'btn btn-outline-secondary active' : 'btn btn-outline-secondary'}
                aria-pressed={perspective === each.value}
                disabled={!view}
                onClick={() => setPerspective(each.value)}
              >
                {each.label}
              </button>
            ))}
          </div>
          <div className="btn-group btn-group-sm" role="group" aria-label="Zoom">
            <button type="button" className="btn btn-outline-secondary" data-zoom="out" aria-label="Micșorează modelul" disabled={!view} onClick={() => view?.zoom(1.25)}>
              −
            </button>
            <button type="button" className="btn btn-outline-secondary" data-zoom="in" aria-label="Mărește modelul" disabled={!view} onClick={() => view?.zoom(0.8)}>
              +
            </button>
          </div>
          <button
            type="button"
            className={closed ? 'btn btn-sm btn-outline-secondary active' : 'btn btn-sm btn-outline-secondary'}
            aria-pressed={closed}
            disabled={!view}
            title="Arată și peretele dinspre tine și acoperișul"
            onClick={() => setClosed(!closed)}
          >
            Închis
          </button>
          {tools}
        </div>
      </header>
      <div className="viewport loadplan-viewport" ref={container}>
        {!view && (
          <p className="loadplan-empty" role="status">
            {opened === 'unavailable' ? 'Vederea 3D necesită WebGL. Marfa și cifrele de mai jos se calculează oricum.' : 'Se pregătește vederea 3D…'}
          </p>
        )}
        {/* etichetele de la capete: le arată și le mută vederea */}
        <span className="load3d-landmark" ref={front} hidden>
          {truck ? 'Cabină' : 'Capăt'}
        </span>
        <span className="load3d-landmark" ref={doors} hidden>
          Uși
        </span>
      </div>
      {children}
    </section>
  )
}
