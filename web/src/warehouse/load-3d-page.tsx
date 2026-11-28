import { Link, getRouteApi } from '@tanstack/react-router'
import { useEffect, useMemo, useRef, useState, type CSSProperties, type ReactNode, type RefObject } from 'react'
import { useGetApiLoadsVehiclesVehicleSuspense, type LoadEntry, type LoadSceneResponse, type LoadsResponse } from '../api/generated.ts'
import type { Packed } from '../load-plans/packing.ts'
import { TitleActions } from '../shell/title-actions.tsx'
import { createLoadView, type LoadPerspective, type LoadView } from '../three/load-view.ts'
import { count, dayOf, dayTimeOf, formatDecimal } from '../ui/format.ts'
import { useMediaQuery } from '../ui/media.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { stopColor } from '../ui/tokens.ts'
import { LoadActivity } from './load-activity.tsx'
import { packedVan, vanSummary, type VanParcel } from './load-3d.ts'

const route = getRouteApi('/_app/warehouse/loading/$vehicle')

const orders = (total: number) => (total === 1 ? 'o comandă' : count(total, 'comandă', 'comenzi'))
const parcels = (total: number) => (total === 1 ? 'un colet' : count(total, 'colet', 'colete'))
const percent = (ratio: number) => `${formatDecimal(ratio * 100, 0)}%`
const colorOf = (parcel: VanParcel) => stopColor(parcel.stop)

const perspectives: { value: LoadPerspective; label: string }[] = [
  { value: 'overview', label: 'Ansamblu' },
  { value: 'top', label: 'De sus' },
  { value: 'rear', label: 'Dinspre uși' },
]

/** O încărcătură a unei mașini din flotă (are mașina ei). */
type FleetLoad = LoadEntry & { vehicleId: string }

const isFleet = (load: LoadEntry): load is FleetLoad => load.fleet && load.vehicleId !== null

/** Cât din volumul mașinii ocupă: bara, peste volum roșie, de la 90% galbenă. */
function Meter({ load }: { load: FleetLoad }) {
  const shown = Math.max(0, Math.min(100, load.fill * 100))
  const tone = load.fill > 1 ? ' bg-danger' : load.fill >= 0.9 ? ' bg-warning' : ''
  return (
    <div className="load3d-meter">
      <div>
        <span>Volum</span>
        <strong>{percent(load.fill)}</strong>
      </div>
      <div className="progress" role="progressbar" aria-label={`Volum ${load.title}`} aria-valuenow={Math.round(shown)} aria-valuemin={0} aria-valuemax={100}>
        <div className={`progress-bar${tone}`} style={{ width: `${shown}%` }} />
      </div>
    </div>
  )
}

/** Mașinile planului, fiecare cu comenzile, coletele, starea și volumul; cea deschisă e marcată. */
function Fleet({ fleet, date }: { fleet: FleetLoad[]; date: string }) {
  return (
    <section className="app-card load3d-fleet" aria-labelledby="load3d-fleet-title">
      <header className="app-card-head">
        <h2 id="load3d-fleet-title">Mașinile planului</h2>
      </header>
      {fleet.length > 0 ? (
        <nav className="load3d-list" aria-labelledby="load3d-fleet-title">
          {fleet.map((load) => (
            <Link
              key={load.key}
              to="/warehouse/loading/$vehicle"
              params={{ vehicle: load.vehicleId }}
              search={{ date }}
              activeOptions={{ includeSearch: false }}
              className="load3d-item"
            >
              <div className="load3d-item-head">
                <div>
                  <strong className="load3d-plate">{load.title}</strong>
                  <span className="load3d-meta">
                    {orders(load.orders)} · {parcels(load.parcels)}
                  </span>
                </div>
                <StatusChip title={load.statusTitle} tone={load.tone} />
              </div>
              <Meter load={load} />
            </Link>
          ))}
        </nav>
      ) : (
        <p className="load3d-empty">Planul nu are curse ale flotei.</p>
      )}
    </section>
  )
}

/** Vederea pe elementul dat, sau „unavailable” fără WebGL (ordinea se vede oricum în lista opririlor). */
function openView(container: HTMLElement, labels: [HTMLElement, HTMLElement]): LoadView | 'unavailable' {
  try {
    return createLoadView(container, labels)
  } catch {
    return 'unavailable'
  }
}

type SceneProps = {
  scene: LoadSceneResponse
  layout: Packed<VanParcel>
  /** Comanda scoasă în evidență; null: toate. */
  selected: string | null
  /** Elementul desenului (al paginii: pe telefon, alegerea unei opriri îl aduce pe ecran). */
  viewport: RefObject<HTMLDivElement | null>
  /** Ce stă sub dubă (câte colete, oprirea aleasă). */
  children: ReactNode
}

/**
 * Duba în 3D (three/load-view.ts), cu coletele așezate: componenta deține vederea (o face la apariție, o eliberează
 * la plecare) și o ține la zi cu ce primește. Unghiul și zoomul sunt ai ei.
 */
function VanScene({ scene, layout, selected, viewport, children }: SceneProps) {
  const cab = useRef<HTMLSpanElement>(null)
  const doors = useRef<HTMLSpanElement>(null)
  const [opened, setOpened] = useState<LoadView | 'unavailable' | null>(null)
  const view = opened === 'unavailable' ? null : opened
  const [perspective, setPerspective] = useState<LoadPerspective>('overview')
  const { plate, cargo } = scene.vehicle
  const { l, w, h } = cargo

  // vederea: cât stă componenta pe ecran (fără WebGL, doar mesajul)
  useEffect(() => {
    const created = openView(viewport.current!, [cab.current!, doors.current!])
    setOpened(created)
    return () => {
      if (created !== 'unavailable') created.dispose()
    }
  }, [viewport])

  // întâi duba (coletele se desenează în spațiul ei), apoi coletele și comanda aleasă
  useEffect(() => {
    view?.setVehicle({ plate, cargo: { l, w, h } }, scene.company)
  }, [view, plate, l, w, h, scene.company])
  useEffect(() => {
    view?.setParcels(layout.placed, colorOf)
  }, [view, l, w, h, layout])
  useEffect(() => {
    view?.highlight(selected)
  }, [view, layout, selected])
  useEffect(() => {
    view?.setPerspective(perspective)
  }, [view, perspective])

  return (
    <section className="load3d-scene app-card" aria-labelledby="load3d-scene-title">
      <header className="app-card-head">
        <h2 id="load3d-scene-title">Încărcare 3D</h2>
      </header>
      <div className="load3d-camera">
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
        <div className="btn-group btn-group-sm ms-auto" role="group" aria-label="Zoom">
          <button type="button" className="btn btn-outline-secondary" data-zoom="out" aria-label="Micșorează modelul" disabled={!view} onClick={() => view?.zoom(1.25)}>
            −
          </button>
          <button type="button" className="btn btn-outline-secondary" data-zoom="in" aria-label="Mărește modelul" disabled={!view} onClick={() => view?.zoom(0.8)}>
            +
          </button>
        </div>
      </div>
      <div className="viewport" ref={viewport}>
        {!view && (
          <p className="load3d-empty" role="status">
            {opened === 'unavailable' ? 'Vederea 3D necesită WebGL. Poți consulta ordinea din lista opririlor.' : 'Se pregătește vederea 3D…'}
          </p>
        )}
        {/* etichetele de la capete: le arată și le mută vederea */}
        <span className="load3d-landmark" ref={cab} hidden>
          Cabină
        </span>
        <span className="load3d-landmark" ref={doors} hidden>
          Uși spate
        </span>
      </div>
      {children}
    </section>
  )
}

/** Fără dimensiunile mașinii (scoasă din flotă), duba nu se poate desena; opririle și încărcarea rămân. */
function NoVan({ title }: { title: string }) {
  return (
    <section className="load3d-scene app-card" aria-labelledby="load3d-scene-title">
      <header className="app-card-head">
        <h2 id="load3d-scene-title">Încărcare 3D</h2>
      </header>
      <div className="viewport">
        <p className="load3d-empty" role="status">
          {title} nu mai e în flotă: fără dimensiunile ei, duba nu se poate desena.
        </p>
      </div>
    </section>
  )
}

type StopsProps = { load: LoadEntry; date: string; selected: string | null; onSelect: (order: string) => void }

/** Butonul unei opriri din listă (comanda ei). */
const stopId = (order: string) => `load3d-stop-${order}`

/** Opririle, în ordinea încărcării sau a livrării (întoarsă: prima oprire intră ultima), și „Confirmă încărcarea”. */
function Stops({ load, date, selected, onSelect }: StopsProps) {
  const list = useRef<HTMLOListElement>(null)
  const [delivery, setDelivery] = useState(false)
  const rows = delivery ? [...load.rows].reverse() : load.rows

  function order(byDelivery: boolean) {
    setDelivery(byDelivery)
    if (list.current) list.current.scrollTop = 0
  }

  return (
    <section className="app-card load3d-stops" aria-labelledby="load3d-stops-title">
      <header className="app-card-head">
        <h2 id="load3d-stops-title">Opriri</h2>
        <div className="btn-group btn-group-sm ms-auto" role="group" aria-label="Ordinea opririlor">
          {[false, true].map((byDelivery) => (
            <button
              key={String(byDelivery)}
              type="button"
              className={delivery === byDelivery ? 'btn btn-outline-secondary active' : 'btn btn-outline-secondary'}
              aria-pressed={delivery === byDelivery}
              onClick={() => order(byDelivery)}
            >
              {byDelivery ? 'Livrare' : 'Încărcare'}
            </button>
          ))}
        </div>
      </header>
      <ol className="load3d-stops-list" role="list" aria-labelledby="load3d-stops-title" ref={list}>
        {rows.map((row) => (
          <li key={row.number}>
            <button type="button" className="load3d-stop" id={stopId(row.number)} aria-pressed={selected === row.number} onClick={() => onSelect(row.number)}>
              <span className="load3d-stop-num mono" style={{ '--stop-color': stopColor(row.stop ?? 0) } as CSSProperties}>
                {row.stop ?? 0}
              </span>
              <span className="load3d-stop-info">
                <span className="load3d-stop-city">
                  {row.city} <span className="load3d-stop-code mono">{row.number}</span>
                </span>
                <span className="load3d-stop-meta">
                  {row.client} · {parcels(row.parcels)} · {formatDecimal(row.m3, 1)} m³
                </span>
                <span className="load3d-stop-state">
                  <StatusChip title={row.state} tone={row.tone} />
                  {row.incomplete && <span className="text-danger">Lipsuri la culegere</span>}
                </span>
              </span>
            </button>
          </li>
        ))}
      </ol>
      <div className="load3d-foot">
        <p className="load3d-hint">Prima oprire se încarcă ultima, spre uși.</p>
        <LoadActivity load={load} date={date} />
      </div>
    </section>
  )
}

type VehicleLoadProps = { vehicle: string; title: string; plan: LoadsResponse; date: string; scene: LoadSceneResponse | null }

/** Planul unei zile pentru o mașină: mașinile planului, duba cu coletele și opririle ei. */
function VehicleLoad({ vehicle, title, plan, date, scene }: VehicleLoadProps) {
  const navigate = route.useNavigate()
  const phone = useMediaQuery('(max-width: 767.98px)')
  const viewport = useRef<HTMLDivElement>(null)
  const [selected, setSelected] = useState<string | null>(null)
  const fleet = plan.loads.filter(isFleet)
  const load = fleet.find((each) => each.vehicleId === vehicle) ?? null
  const layout = useMemo(() => (scene ? packedVan(scene) : null), [scene])
  const stop = load?.rows.find((row) => row.number === selected)

  function select(order: string) {
    const next = selected === order ? null : order
    setSelected(next)
    if (next && phone) viewport.current?.scrollIntoView({ block: 'nearest' })
  }

  // toate opririle: focusul se întoarce la oprirea care era aleasă (butonul de aici dispare)
  function showAll() {
    const last = selected
    setSelected(null)
    if (last) document.getElementById(stopId(last))?.focus({ preventScroll: true })
  }

  return (
    <div className="load3d">
      <Fleet fleet={fleet} date={date} />

      <div className="load3d-picker list-filter">
        <label htmlFor="load3d-picker">Mașina</label>
        <select
          className="form-select form-select-sm"
          id="load3d-picker"
          value={load ? vehicle : ''}
          onChange={(event) => void navigate({ to: '/warehouse/loading/$vehicle', params: { vehicle: event.target.value }, search: { date } })}
        >
          {!load && (
            <option value="" disabled>
              {title} · fără încărcătură
            </option>
          )}
          {fleet.map((each) => (
            <option key={each.key} value={each.vehicleId}>
              {each.title} · {each.statusTitle} · {percent(each.fill)} volum
            </option>
          ))}
        </select>
      </div>

      {load ? (
        <>
          <section className="load3d-main" aria-label="Încărcătura mașinii">
            {scene && layout ? (
              <VanScene scene={scene} layout={layout} selected={selected} viewport={viewport}>
                <div className="load3d-selection">
                  <div className="load3d-status" role="status">
                    {stop && (
                      <strong>
                        Oprirea {stop.stop ?? 0} · {stop.city}
                      </strong>
                    )}
                    <span>{vanSummary(layout, selected)}</span>
                  </div>
                  {stop && (
                    <button type="button" className="btn btn-sm btn-outline-secondary" onClick={showAll}>
                      Toate opririle
                    </button>
                  )}
                </div>
              </VanScene>
            ) : (
              <NoVan title={title} />
            )}
          </section>
          <Stops load={load} date={date} selected={selected} onSelect={select} />
        </>
      ) : (
        <div className="app-card load3d-none">
          <p className="load3d-empty">{plan.confirmedAt ? `${title} nu are încărcătură în planul din ${dayOf(date)}.` : `Planul din ${dayOf(date)} nu e confirmat.`}</p>
        </div>
      )}
    </div>
  )
}

/**
 * Încărcarea 3D a unei mașini din planul confirmat (?date=, ca lista Încărcare): în stânga mașinile planului (pe ecran
 * îngust, alese din listă), în mijloc duba cu coletele așezate, în culoarea opririi lor, și în dreapta opririle, în
 * ordinea încărcării sau a livrării, cu „Confirmă încărcarea”. O oprire aleasă își scoate coletele în evidență.
 */
export function Load3dPage() {
  const { vehicle } = route.useParams()
  const search = route.useSearch()
  const { data } = useGetApiLoadsVehiclesVehicleSuspense(vehicle, { date: search.date }) // încărcată deja de rută
  const { plan, title } = data

  return (
    <>
      <title>{`Încărcare ${title} · Logistics`}</title>
      <TitleActions>
        <div className="load3d-actions">
          {plan.date && plan.confirmedAt && (
            <span className="small text-body-secondary">
              Planul din {dayOf(plan.date)} · confirmat la {dayTimeOf(plan.confirmedAt)}
            </span>
          )}
          {/* exact: altfel lista, părintele acestei adrese, ar fi „activă” (apăsată) */}
          <Link to="/warehouse/loading" search={{ date: plan.date ?? undefined }} activeOptions={{ exact: true }} className="btn btn-sm btn-outline-secondary">
            Toate încărcăturile
          </Link>
        </div>
      </TitleActions>
      {plan.date ? (
        <VehicleLoad key={`${vehicle} ${plan.date}`} vehicle={vehicle} title={title} plan={plan} date={plan.date} scene={data.scene} />
      ) : (
        <div className="app-card text-center cell-muted py-5">Niciun plan confirmat încă. Încărcăturile apar după confirmarea planului (Planificare).</div>
      )}
    </>
  )
}
