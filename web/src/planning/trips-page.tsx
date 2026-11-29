import { useQueryClient, useSuspenseQuery } from '@tanstack/react-query'
import { Link, getRouteApi } from '@tanstack/react-router'
import { Suspense, lazy, useState, type CSSProperties, type FormEvent } from 'react'
import { getGetApiPlanQueryKey, usePostApiPlanMoves, type PlanResponse, type TripEntry } from '../api/generated.ts'
import { ButtonGroup } from '../components/ui/button-group.tsx'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { DateField } from '../ui/date-field.tsx'
import { count, dayOf, dayTimeOf, formatDecimal, formatNumber, today } from '../ui/format.ts'
import { Icon } from '../ui/icon.tsx'
import { useMediaQuery } from '../ui/media.ts'
import { toast } from '../ui/toast.ts'
import { routeColor } from '../ui/tokens.ts'
import { laneOf, lanesOf } from './lanes.ts'
import { isToday, planQuery } from './plan-query.ts'

const route = getRouteApi('/_app/trips')

const PlanMap = lazy(() => import('./plan-map.tsx').then(({ PlanMap }) => ({ default: PlanMap })))

const km = (value: number) => `${formatDecimal(value, 0)} km`
const m3 = (value: number) => `${formatDecimal(value, 1)} m³`
const message = (error: unknown) => (error instanceof Error ? error.message : String(error))

/** „2 h 05 min”, „45 min”. */
function hours(minutes: number) {
  const rounded = Math.round(minutes)
  const whole = Math.floor(rounded / 60)
  const rest = rounded % 60
  return whole ? `${whole} h ${String(rest).padStart(2, '0')} min` : `${rest} min`
}

/**
 * Opririle cursei, în ordine, cu ce e de dus la fiecare; sus, mașina, timpul la volan, cât e de plină, azi foile
 * coletelor ei (se fac din planul de azi) și, după confirmarea planului, încărcarea ei 3D.
 */
function Details({ vehicle, color, plan, live }: { vehicle: TripEntry; color: string; plan: PlanResponse; live: boolean }) {
  const onTheWay = vehicle.orders.filter((order) => order.onTheWay).length
  const ratio = vehicle.capacityM3 ? vehicle.m3 / vehicle.capacityM3 : 0
  const percent = Math.max(0, Math.min(100, ratio * 100))
  const tone = ratio > 1 ? ' bg-danger' : ratio >= 0.9 ? ' bg-warning' : ''
  return (
    <section className="trips-detail app-card" id="trips-details" aria-labelledby="trips-detail-title">
      <header className="app-card-head">
        <h2 id="trips-detail-title">
          Opriri · <span className="mono">{vehicle.plate}</span>
        </h2>
        <span className="ms-auto small text-body-secondary">{count(vehicle.orders.length, 'oprire', 'opriri')}</span>
      </header>
      <div className="trip-details-meta">
        <div>
          {vehicle.type} · ~{hours(vehicle.minutes)} la volan
          {onTheWay > 0 && ` · ${count(onTheWay, 'colet mic luat', 'colete mici luate')} pe drum`}
          {vehicle.overKm && (
            <>
              {' · '}
              <span className="text-danger fw-semibold">peste {km(plan.settings.maxRouteKm)}</span>
            </>
          )}
        </div>
        <div className="trip-load">
          <span>
            {m3(vehicle.m3)} / {m3(vehicle.capacityM3)}
          </span>
          <div className="progress" role="progressbar" aria-label={`Volum ${vehicle.plate}`} aria-valuenow={Math.round(percent)} aria-valuemin={0} aria-valuemax={100}>
            <div className={`progress-bar${tone}`} style={{ width: `${percent}%` }} />
          </div>
        </div>
        {(live || plan.confirmedAt) && (
          <div className="trip-actions">
            {live && (
              <Button asChild variant="outline" size="sm">
                <Link to="/labels" search={{ trip: vehicle.id }}>
                  <Icon name="tag" /> Foi colete
                </Link>
              </Button>
            )}
            {/* încărcarea e a planului confirmat: înainte de confirmare nu e nimic de încărcat */}
            {plan.confirmedAt && (
              <Button asChild variant="outline" size="sm">
                <Link to="/warehouse/loading/$vehicle" params={{ vehicle: vehicle.id }} search={{ date: plan.planDate }}>
                  <Icon name="truck-loading" /> Încărcare 3D
                </Link>
              </Button>
            )}
          </div>
        )}
      </div>
      <ol className="trip-stops" aria-label="Opriri în ordinea traseului" tabIndex={0} style={{ '--trip-color': color } as CSSProperties}>
        {vehicle.orders.map((order) => (
          <li key={order.id}>
            <span className="trip-stop-num">{order.stop}</span>
            <div className="trip-stop-info">
              <div>
                <strong>{order.city}</strong> <span className="trip-stop-code mono">{order.id}</span>
              </div>
              <div className="trip-stop-meta">
                {order.client} · {count(order.parcels, 'colet', 'colete')} · {m3(order.m3)}
              </div>
              {order.onTheWay && <span className="order-tag is-way">pe drum{order.detour ? ` +${km(order.detour)}` : ''}</span>}
              {order.big && <span className="order-tag is-big">mare</span>}
            </div>
          </li>
        ))}
      </ol>
    </section>
  )
}

/**
 * Curse: mașinile flotei cu cursă (fiecare în culoarea ei), cu opririle celei alese, și harta lor; cea aleasă rămâne
 * în adresă (?v=), deci un link copiat deschide aceeași cursă. Pe ecran îngust, lista sau harta. Azi, planul în
 * lucru (din fereastra unei comenzi de pe hartă se poate muta); altă zi (?date=), planul ei confirmat, doar de citit.
 */
export function TripsPage() {
  const search = route.useSearch()
  const navigate = route.useNavigate()
  const live = isToday(search.date)
  const { data: plan } = useSuspenseQuery(planQuery(search.date)) // încărcat deja de rută
  const desktop = useMediaQuery('(min-width: 992px)')
  const [showMap, setShowMap] = useState(false)
  const client = useQueryClient()
  const { mutateAsync: move } = usePostApiPlanMoves({ mutation: { onSuccess: (next: PlanResponse) => client.setQueryData(getGetApiPlanQueryKey(), next) } })
  const day = plan?.planDate ?? search.date ?? today()
  const routes = plan?.vehicles.filter((vehicle) => vehicle.orders.length) ?? []
  const idle = plan?.vehicles.filter((vehicle) => !vehicle.orders.length) ?? []
  const selected = routes.some((vehicle) => vehicle.id === search.v) ? search.v! : null
  const index = plan ? plan.vehicles.findIndex((vehicle) => vehicle.id === selected) : -1
  const mapShown = desktop || showMap

  function chooseDay(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const date = String(new FormData(event.currentTarget).get('date') ?? '')
    void navigate({ search: { date: isToday(date) ? undefined : date } })
  }

  function select(vehicle: string) {
    void navigate({ search: (previous) => ({ ...previous, v: selected === vehicle ? undefined : vehicle }), replace: true })
  }

  async function moveFromMap(order: string, target: string | null) {
    try {
      const next = await move({ data: { orders: [order], target } })
      const item = next.orders.find((each) => each.id === order)
      const vehicle = next.vehicles.find((each) => each.id === item?.vehicleId)
      toast(vehicle ? `${order} → ${vehicle.plate}, oprirea ${item!.stop}` : `${order} → ${item ? laneOf(lanesOf(next.settings), item.method).one : 'propunerea automată'}`)
    } catch (error) {
      toast(message(error), 'danger')
    }
  }

  const view = (map: boolean, label: string, controls: string) => (
    <Button
      type="button"
      variant="outline"
      size="sm"
      aria-pressed={showMap === map}
      aria-controls={controls}
      onClick={() => setShowMap(map)}
    >
      {label}
    </Button>
  )

  return (
    <div className="trips-page">
      <title>Curse · Logistics</title>
      <TitleActions>
        <div className="board-actions">
          <form key={day} className="plan-day" onSubmit={chooseDay} aria-label="Ziua curselor">
            <label id="trips-date-label" htmlFor="trips-date" className="visually-hidden">
              Ziua curselor
            </label>
            <DateField id="trips-date" name="date" value={day} />
          </form>
          {!live && <span className="plan-readonly">{plan?.confirmedAt ? `Confirmat pe ${dayTimeOf(plan.confirmedAt).replace(' ', ' la ')} · doar de citit` : 'Doar de citit'}</span>}
        </div>
      </TitleActions>

      <ButtonGroup className="trips-views d-lg-none" aria-label="Vizualizare curse">
        {view(false, 'Listă', 'trips-vehicles')}
        {view(true, 'Hartă', 'trips-map-panel')}
      </ButtonGroup>

      <div className="trips-layout">
        <div className="trips-panel" id="trips-vehicles" hidden={!desktop && showMap}>
          <section className="trips-index app-card" aria-labelledby="trips-vehicles-title">
            <header className="app-card-head">
              <h2 id="trips-vehicles-title">Vehicule</h2>
            </header>
            <div className="trips-list">
              {!plan ? (
                <p className="trips-empty" role="status">
                  Planul din {dayOf(day)} nu e confirmat. Alege altă zi.
                </p>
              ) : (
                <>
                  {routes.length ? (
                    <ul className="trips-routes" aria-label="Vehicule cu cursă">
                      {routes.map((vehicle) => (
                        <li key={vehicle.id}>
                          <button
                            type="button"
                            className="trip-row"
                            aria-controls="trips-details"
                            aria-pressed={selected === vehicle.id}
                            style={{ '--trip-color': routeColor(plan.vehicles.indexOf(vehicle)) } as CSSProperties}
                            onClick={() => select(vehicle.id)}
                          >
                            <span className="trip-swatch" aria-hidden="true" />
                            <span className="trip-row-main">
                              <strong className="mono">{vehicle.plate}</strong>
                              <span>
                                {vehicle.destination} · {count(vehicle.orders.length, 'oprire', 'opriri')}
                              </span>
                            </span>
                            <span className={vehicle.overKm ? 'trip-row-km num text-danger' : 'trip-row-km num'}>{km(vehicle.km)}</span>
                            <Icon name="chevron-right" />
                          </button>
                        </li>
                      ))}
                    </ul>
                  ) : (
                    <p className="trips-empty">{live ? 'Nu sunt curse planificate pentru azi.' : `Planul din ${dayOf(day)} nu are curse ale flotei.`}</p>
                  )}
                  {idle.length > 0 && (
                    <details className="trips-idle-group" open={idle.some((vehicle) => vehicle.id === search.v)}>
                      <summary>
                        Fără cursă <span className="num">{formatNumber(idle.length)}</span>
                      </summary>
                      <ul className="trips-idle">
                        {idle.map((vehicle) => (
                          <li key={vehicle.id} aria-current={vehicle.id === search.v ? 'true' : undefined}>
                            <strong className="mono">{vehicle.plate}</strong>
                            <span>{vehicle.type}</span>
                          </li>
                        ))}
                      </ul>
                    </details>
                  )}
                </>
              )}
            </div>
          </section>
          {plan && index >= 0 && <Details vehicle={plan.vehicles[index]!} color={routeColor(index)} plan={plan} live={live} />}
        </div>

        <section className="trips-map-panel app-card" id="trips-map-panel" aria-label="Harta curselor" hidden={!mapShown}>
          {mapShown && plan && (
            <Suspense fallback={<div className="trips-map" />}>
              <PlanMap className="trips-map" plan={plan} highlight={selected} onMove={live ? (order, target) => void moveFromMap(order, target) : undefined} />
            </Suspense>
          )}
        </section>
      </div>
    </div>
  )
}
