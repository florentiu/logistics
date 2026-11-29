import { useQueryClient, useSuspenseQuery } from '@tanstack/react-query'
import { getRouteApi } from '@tanstack/react-router'
import { Suspense, lazy, useState, type FormEvent } from 'react'
import {
  getGetApiPlanQueryKey,
  useDeleteApiPlanMoves,
  usePostApiPlanConfirm,
  usePostApiPlanMoves,
  type PlanResponse,
  type PlannedOrderEntry,
} from '../api/generated.ts'
import { ButtonGroup } from '../components/ui/button-group.tsx'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { DateField } from '../ui/date-field.tsx'
import { count, dayOf, dayTimeOf, formatNumber, timeOf, today } from '../ui/format.ts'
import { Icon } from '../ui/icon.tsx'
import { useMediaQuery } from '../ui/media.ts'
import { toast } from '../ui/toast.ts'
import { firstGroup, laneOf, lanesOf, placeOf, type Lane } from './lanes.ts'
import { isToday, planQuery } from './plan-query.ts'
import { PlanningBoard } from './planning-board.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'

const route = getRouteApi('/_app/planning')

// harta (cu Leaflet) se încarcă abia când e aleasă: de obicei planul se lucrează pe coloane
const PlanMap = lazy(() => import('./plan-map.tsx').then(({ PlanMap }) => ({ default: PlanMap })))

const message = (error: unknown) => (error instanceof Error ? error.message : String(error))

/** „Mută”: destinația comenzii (o mașină, un transportator, Neplanificate sau înapoi la propunerea automată). */
function MoveDialog({ order, plan, lanes, onMove, onClose }: { order: PlannedOrderEntry; plan: PlanResponse; lanes: Lane[]; onMove: (target: string | null) => Promise<unknown>; onClose: () => void }) {
  const current = placeOf(order)
  const [target, setTarget] = useState(current)
  const carriers = lanes.filter((lane) => lane.carrier)
  const labelOf = (value: string) =>
    value.startsWith('vehicle:') ? (plan.fleet.find((vehicle) => `vehicle:${vehicle.id}` === value)?.plate ?? value) : laneOf(lanes, value).one

  return (
    <ActionDialog
      title={`Mută comanda ${order.id}`}
      submit="Mută comanda"
      ready={target !== current}
      onClose={onClose}
      onSubmit={async () => {
        await onMove(target || null)
        toast(target ? `${order.id} → ${labelOf(target)}` : `${order.id} revine la propunerea automată.`)
      }}
    >
      <p className="small text-body-secondary mb-3">
        {order.client} · {order.city}, {order.county}
      </p>
      <label className="form-label" htmlFor="planning-destination">
        Destinație
      </label>
      <NativeSelect id="planning-destination" value={target} onChange={(event) => setTarget(event.target.value)} data-autofocus="">
        {plan.fleet.length > 0 && (
          <optgroup label="Flotă proprie">
            {plan.fleet.map((vehicle) => (
              <option key={vehicle.id} value={`vehicle:${vehicle.id}`}>
                {vehicle.plate}
              </option>
            ))}
          </optgroup>
        )}
        {carriers.length > 0 && (
          <optgroup label="Transportatori">
            {carriers.map((carrier) => (
              <option key={carrier.id} value={carrier.id}>
                {carrier.one}
              </option>
            ))}
          </optgroup>
        )}
        <option value="neplanificat">Neplanificate</option>
        {order.manual && <option value="">Revino la propunerea automată</option>}
      </NativeSelect>
    </ActionDialog>
  )
}

/**
 * Planificare: fiecare comandă a zilei stă într-o coloană (transportul ei). Aplicația propune singură; dispecerul mută
 * ce trebuie (trasă între coloane, „Mută” sau toate deodată) și confirmă planul până la ora de sfârșit a planificării.
 * Planul se citește din nou la 30 de secunde. Altă zi (?date=) arată planul ei confirmat, doar de citit.
 */
export function PlanningPage() {
  const search = route.useSearch()
  const navigate = route.useNavigate()
  const live = isToday(search.date)
  const { data: plan } = useSuspenseQuery(planQuery(search.date)) // încărcat deja de rută
  const narrow = useMediaQuery('(max-width: 991.98px)')
  const client = useQueryClient()
  // planul primit după un pas se vede pe loc; apoi se citește din nou, ca după orice pas
  const show = (next: PlanResponse) => client.setQueryData(getGetApiPlanQueryKey(), next)
  const { mutateAsync: move } = usePostApiPlanMoves({ mutation: { onSuccess: show } })
  const { mutateAsync: clear } = useDeleteApiPlanMoves({ mutation: { onSuccess: show } })
  const { mutateAsync: confirm, isPending: confirming } = usePostApiPlanConfirm({ mutation: { onSuccess: show } })
  const [view, setView] = useState<'board' | 'map'>('board')
  const [group, setGroup] = useState<string | null>(null)
  const [moving, setMoving] = useState<string | null>(null)
  const [refusal, setRefusal] = useState('')
  const day = plan?.planDate ?? search.date ?? today()
  const lanes = plan ? lanesOf(plan.settings) : []

  function chooseDay(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const date = String(new FormData(event.currentTarget).get('date') ?? '')
    void navigate({ search: { date: isToday(date) ? undefined : date } })
  }

  const moveOrders = (orders: string[], target: string | null) => move({ data: { orders, target } })

  function moveTo(order: string, target: string | null) {
    const found = plan?.orders.find((each) => each.id === order)
    if (!found || target === placeOf(found)) return
    moveOrders([order], target).catch((error: unknown) => toast(message(error), 'danger'))
  }

  function moveAll(from: string, to: string) {
    const orders = plan!.orders.filter((order) => order.method === from).map((order) => order.id)
    const many = count(orders.length, 'comandă', 'comenzi')
    if (to === 'neplanificat') {
      const these = count(orders.length, 'comanda', 'comenzile')
      if (!window.confirm(`Trimiți înapoi în Neplanificate ${these} de la ${laneOf(lanes, from).label}?`)) return
    }
    moveOrders(orders, to)
      .then(() => toast(to === 'neplanificat' ? `Am trimis înapoi în Neplanificate ${many}.` : `Am mutat ${many} la ${laneOf(lanes, to).one}.`))
      .catch((error: unknown) => toast(message(error), 'danger'))
  }

  async function clearMoves() {
    try {
      await clear()
      toast('Am anulat mutările. Totul e din nou după propunerea automată.')
    } catch (error) {
      toast(message(error), 'danger')
    }
  }

  // serverul verifică să nu mai fie comenzi neplanificate sau mașini supraîncărcate
  async function confirmPlan() {
    setRefusal('')
    try {
      await confirm()
      toast('Planul e confirmat.')
    } catch (error) {
      setRefusal(message(error))
    }
  }

  const blocked = Boolean(plan && !plan.confirmedAt && (plan.totals.neplanificat?.count || plan.vehicles.some((vehicle) => vehicle.overM3)))
  const confirmLabel = plan?.confirmedAt ? `Plan confirmat la ${timeOf(plan.confirmedAt)}` : confirming ? 'Se confirmă…' : 'Confirmă planul'
  const readonly = plan?.confirmedAt ? `Confirmat pe ${dayTimeOf(plan.confirmedAt).replace(' ', ' la ')} · doar de citit` : 'Doar de citit'
  const shownGroup = plan && group && lanes.some((lane) => lane.id === group) ? group : plan ? firstGroup(plan, lanes) : 'neplanificat'
  const order = plan?.orders.find((each) => each.id === moving)

  return (
    <div className="board-page">
      <title>Planificare · Logistics</title>
      <TitleActions>
        <div className="board-actions">
          <form key={day} className="plan-day" onSubmit={chooseDay} aria-label="Ziua planului">
            <label id="planning-date-label" htmlFor="planning-date" className="visually-hidden">
              Ziua planului
            </label>
            <DateField id="planning-date" name="date" value={day} />
          </form>
          <ButtonGroup aria-label="Vizualizare">
            <Button
              type="button"
              variant="outline"
              size="sm"
              aria-pressed={view === 'board'}
              onClick={() => setView('board')}
            >
              <span className="d-none d-lg-inline">Coloane</span>
              <span className="d-lg-none">Grupuri</span>
            </Button>
            <Button
              type="button"
              variant="outline"
              size="sm"
              aria-pressed={view === 'map'}
              onClick={() => setView('map')}
            >
              Hartă
            </Button>
          </ButtonGroup>
          {live && plan ? (
            <>
              <Button type="button" variant="outline" size="sm" aria-label="Anulează mutările" disabled={plan.movesCount === 0} onClick={() => void clearMoves()}>
                <Icon name="arrow-back-up" className="d-sm-none" />
                <span className="d-none d-sm-inline">Anulează mutările</span>
              </Button>
              <Button
                type="button"
                // confirmat: verde plin, nu estompat ca un buton dezactivat oarecare
                variant={plan.confirmedAt ? 'success' : 'default'}
                size="sm"
                className={plan.confirmedAt ? 'tw:disabled:opacity-100' : undefined}
                aria-label={confirmLabel}
                aria-describedby="planning-error"
                disabled={confirming || Boolean(plan.confirmedAt) || blocked}
                onClick={() => void confirmPlan()}
              >
                <Icon name="list-check" className="d-sm-none" />
                <span className="d-none d-sm-inline">{confirmLabel}</span>
              </Button>
            </>
          ) : (
            <span className="plan-readonly">{readonly}</span>
          )}
        </div>
      </TitleActions>

      <p className="alert alert-danger board-confirm-error" id="planning-error" role="alert" hidden={!refusal}>
        {refusal}
      </p>

      {!plan ? (
        <p className="board-empty board-no-plan" role="status">
          Planul din {dayOf(day)} nu e confirmat. Alege altă zi.
        </p>
      ) : view === 'board' ? (
        <>
          <div className="board-group-picker list-filter d-lg-none">
            <label htmlFor="planning-group">Grup de transport</label>
            <NativeSelect size="sm" id="planning-group" aria-controls="planning-board" value={shownGroup} onChange={(event) => setGroup(event.target.value)}>
              {lanes.map((lane) => (
                <option key={lane.id} value={lane.id}>
                  {lane.label} · {formatNumber(plan.totals[lane.id]?.count ?? 0)}
                </option>
              ))}
            </NativeSelect>
          </div>
          <PlanningBoard
            plan={plan}
            lanes={lanes}
            shown={narrow ? [laneOf(lanes, shownGroup)] : lanes}
            narrow={narrow}
            actions={{ live, onDrop: moveTo, onOpenMove: setMoving, onMove: moveTo, onMoveAll: moveAll }}
          />
        </>
      ) : (
        <Suspense fallback={<div className="board-map" />}>
          <PlanMap className="board-map" plan={plan} onMove={live ? moveTo : undefined} />
        </Suspense>
      )}

      {order && plan && <MoveDialog order={order} plan={plan} lanes={lanes} onMove={(target) => moveOrders([order.id], target)} onClose={() => setMoving(null)} />}
    </div>
  )
}
