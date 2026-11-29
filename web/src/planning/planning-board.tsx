import { Link } from '@tanstack/react-router'
import { useRef, useState, type DragEvent } from 'react'
import type { PlanResponse, PlannedOrderEntry, TripEntry } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { count, formatDecimal } from '../ui/format.ts'
import { Icon } from '../ui/icon.tsx'
import { type Lane } from './lanes.ts'

const km = (value: number) => `${formatDecimal(value, 0)} km`
const m3 = (value: number) => `${formatDecimal(value, 1)} m³`
const lei = (value: number) => `${formatDecimal(value, 0)} lei`

type Actions = {
  /** Planul se poate schimba (azi): mutările, butoanele. */
  live: boolean
  /** Comanda trasă dintr-un loc în altul (pe ecran lat): unde („vehicle:v1”, o coloană). */
  onDrop: (order: string, target: string) => void
  /** „Mută”: fereastra cu destinațiile comenzii. */
  onOpenMove: (order: string) => void
  onMove: (order: string, target: string) => void
  /** Toate comenzile unei coloane, într-o altă coloană. */
  onMoveAll: (from: string, to: string) => void
}

/** O bară de umplere: galbenă de la 90%, roșie peste 100%. */
function Bar({ label, ratio }: { label: string; ratio: number }) {
  const percent = Math.max(0, Math.min(100, ratio * 100))
  const tone = ratio > 1 ? ' bg-danger' : ratio >= 0.9 ? ' bg-warning' : ''
  return (
    <div className="bar">
      <div className="bar-label">
        <span>{label}</span>
        <span>{formatDecimal(ratio * 100, 0)}%</span>
      </div>
      <div className="progress" role="progressbar" aria-label={label} aria-valuenow={Math.round(percent)} aria-valuemin={0} aria-valuemax={100}>
        <div className={`progress-bar${tone}`} style={{ width: `${percent}%` }} />
      </div>
    </div>
  )
}

/** Comanda: oprirea, numărul, ora, etichetele (mare, pe drum), clientul, coletele, locul, costul și de ce pleacă așa. */
function Card({ order, showReason, draggable, dragging, actions }: { order: PlannedOrderEntry; showReason: boolean; draggable: boolean; dragging: boolean; actions: Actions }) {
  return (
    <article className={dragging ? 'order-card is-dragging' : 'order-card'} draggable={draggable} data-order={order.id}>
      <div className="order-card-top">
        <div className="order-identity">
          {order.stop && (
            <span className="order-stop" title={`Oprirea ${order.stop}`}>
              {order.stop}
            </span>
          )}
          <span className="order-id">{order.id}</span>
          <span className="order-time">{order.time}</span>
          {order.big && <span className="order-tag is-big">mare</span>}
          {order.onTheWay && (
            <span className="order-tag is-way" title={order.reason}>
              pe drum
            </span>
          )}
        </div>
        {actions.live && (
          <div className="order-actions">
            {order.method !== 'neplanificat' && (
              <Button
                type="button"
                variant="ghost"
                size="sm"
                className="order-back d-none d-lg-inline-flex"
                title="Trimite înapoi în Neplanificate"
                aria-label={`Trimite ${order.id} înapoi în Neplanificate`}
                onClick={() => actions.onMove(order.id, 'neplanificat')}
              >
                <Icon name="arrow-back-up" />
              </Button>
            )}
            <Button
              type="button"
              variant="outline"
              size="sm"
              className="order-move"
              aria-haspopup="dialog"
              aria-label={`Mută comanda ${order.id}`}
              onClick={() => actions.onOpenMove(order.id)}
            >
              Mută
            </Button>
          </div>
        )}
      </div>
      <div className="order-client">
        <span>{order.client}</span>
        <span className="order-qty">
          {count(order.parcels, 'colet', 'colete')} · {m3(order.m3)}
        </span>
      </div>
      <div className="order-meta">
        {order.city}, {order.county} · {km(order.km)}
        {order.cost ? ` · ~${lei(order.cost)}` : ''}
      </div>
      {order.manual ? (
        <div className="order-reason is-manual">Mutată manual</div>
      ) : (
        showReason && order.reason && <div className="order-reason">{order.reason}</div>
      )}
    </article>
  )
}

type Drag = { order: string | null; over: string | null; draggable: boolean }

/**
 * O mașină a flotei: numărul, unde merge, încărcarea ei 3D (după confirmarea planului), cât e de plină, opririle (cu km
 * și cost) și comenzile, în ordinea opririlor.
 */
function Vehicle({ vehicle, plan, drag, actions }: { vehicle: TripEntry; plan: PlanResponse; drag: Drag; actions: Actions }) {
  const zone = `vehicle:${vehicle.id}`
  const route = vehicle.orders.length
    ? `${count(vehicle.orders.length, 'oprire', 'opriri')} · ${km(vehicle.km)} dus-întors${vehicle.overKm ? ` (peste ${km(plan.settings.maxRouteKm)})` : ''} · ~${lei(vehicle.cost)}`
    : 'Fără comenzi'
  const classes = ['board-vehicle', vehicle.overM3 && 'is-overloaded', drag.over === zone && 'is-drop-target'].filter(Boolean).join(' ')
  return (
    <div className={classes} data-drop={zone}>
      <div className="board-vehicle-head">
        <strong>{vehicle.plate}</strong>
        <span className="board-vehicle-type">{vehicle.destination ? `→ ${vehicle.destination}` : vehicle.type}</span>
        {plan.confirmedAt && (
          <Link to="/warehouse/loading/$vehicle" params={{ vehicle: vehicle.id }} search={{ date: plan.planDate }}>
            Încărcare 3D
          </Link>
        )}
      </div>
      <div className="board-vehicle-meters">
        <Bar label="Volum" ratio={vehicle.capacityM3 ? vehicle.m3 / vehicle.capacityM3 : 0} />
      </div>
      {vehicle.overM3 && (
        <div className="board-vehicle-overload">
          <Icon name="alert-triangle" /> Supraîncărcat · {m3(vehicle.m3)} / {m3(vehicle.capacityM3)}
        </div>
      )}
      <div className={vehicle.overKm ? 'board-vehicle-route is-warning' : 'board-vehicle-route'}>{route}</div>
      {vehicle.orders.length ? (
        vehicle.orders.map((order) => (
          <Card key={order.id} order={order} showReason={false} draggable={drag.draggable} dragging={drag.order === order.id} actions={actions} />
        ))
      ) : (
        <div className="board-empty">Nicio comandă alocată.</div>
      )}
    </div>
  )
}

/** Comenzile unei coloane pe zone, în ordinea în care apar zonele. */
function byZone(orders: PlannedOrderEntry[]) {
  const groups = new Map<string, PlannedOrderEntry[]>()
  for (const order of orders) groups.set(order.zone, [...(groups.get(order.zone) ?? []), order])
  return [...groups]
}

/** O coloană: titlul, câte are, totalurile, mutările ei deodată și comenzile (la flotă, pe mașini; la ceilalți, pe zone). */
function Column({ lane, lanes, plan, drag, actions }: { lane: Lane; lanes: Lane[]; plan: PlanResponse; drag: Drag; actions: Actions }) {
  const orders = plan.orders.filter((order) => order.method === lane.id)
  const totals = plan.totals[lane.id]
  const unplanned = lane.id === 'neplanificat'
  const carriers = lanes.filter((each) => each.carrier)
  const meta = unplanned ? (orders.length ? 'Au nevoie de decizia ta' : '') : orders.length && totals ? `${count(totals.parcels, 'colet', 'colete')} · ${m3(totals.m3)} · ~${lei(totals.cost)}` : ''
  const card = (order: PlannedOrderEntry) => (
    <Card key={order.id} order={order} showReason={unplanned} draggable={drag.draggable} dragging={drag.order === order.id} actions={actions} />
  )

  let body
  if (lane.id === 'flota') {
    body = plan.vehicles.length ? (
      plan.vehicles.map((vehicle) => <Vehicle key={vehicle.id} vehicle={vehicle} plan={plan} drag={drag} actions={actions} />)
    ) : (
      <p className="board-empty">Flota nu are vehicule disponibile.</p>
    )
  } else if (!orders.length) {
    body = <div className="board-empty">{unplanned ? 'Nicio excepție. Toate comenzile au transport.' : 'Nicio comandă.'}</div>
  } else if (unplanned) {
    body = orders.map(card)
  } else {
    body = byZone(orders).map(([zone, items]) => (
      <div key={zone}>
        <div className="board-group-head">
          <span>{plan.zones[zone] ?? zone}</span>
          <span>
            {items.length} · {m3(items.reduce((sum, order) => sum + order.m3, 0))}
          </span>
        </div>
        {items.map(card)}
      </div>
    ))
  }

  return (
    <section className={`board-col lane-${lane.color}${drag.over === lane.id ? ' is-drop-target' : ''}`} data-drop={lane.id}>
      <header className="board-col-head">
        <div className="board-col-title">
          <span className={`method-dot lane-${lane.color}`} />
          <h2 tabIndex={-1}>{lane.label}</h2>
          <span className="board-col-count">{orders.length}</span>
        </div>
        {meta && <div className="board-col-meta">{meta}</div>}
        {actions.live && unplanned && orders.length > 0 && carriers.length > 0 && (
          <div className="board-col-actions">
            <div className="dropdown">
              <Button type="button" variant="outline" className="dropdown-toggle" data-bs-toggle="dropdown" aria-expanded="false">
                Toate la …
              </Button>
              <ul className="dropdown-menu">
                {carriers.map((carrier) => (
                  <li key={carrier.id}>
                    <button type="button" className="dropdown-item d-flex align-items-center gap-2" onClick={() => actions.onMoveAll(lane.id, carrier.id)}>
                      <span className={`method-dot lane-${carrier.color}`} /> {carrier.one}
                    </button>
                  </li>
                ))}
              </ul>
            </div>
          </div>
        )}
        {actions.live && !unplanned && orders.length > 0 && (
          <div className="board-col-actions">
            <Button type="button" variant="outline" onClick={() => actions.onMoveAll(lane.id, 'neplanificat')}>
              <Icon name="arrow-back-up" /> Toate → Neplanificate
            </Button>
          </div>
        )}
      </header>
      <div className="board-col-body">{body}</div>
    </section>
  )
}

/** Unde s-ar lăsa comanda trasă: coloana sau mașina de sub mouse. */
const dropZoneOf = (event: DragEvent) => (event.target as Element).closest<HTMLElement>('[data-drop]')?.dataset.drop ?? null

/**
 * Tabla planului: câte o coloană pe transport (pe ecran îngust, doar cea aleasă). Pe ecran lat, o comandă se
 * trage dintr-o coloană sau de pe o mașină în alta.
 */
export function PlanningBoard({ plan, lanes, shown, narrow, actions }: { plan: PlanResponse; lanes: Lane[]; shown: Lane[]; narrow: boolean; actions: Actions }) {
  const dragged = useRef<string | null>(null)
  // cardul tras se estompează abia de la prima trecere peste tablă: imaginea lui de sub mouse e deja făcută
  const [moving, setMoving] = useState<string | null>(null)
  const [over, setOver] = useState<string | null>(null)
  const drag: Drag = { order: moving, over, draggable: actions.live && !narrow }

  function end() {
    dragged.current = null
    setMoving(null)
    setOver(null)
  }

  return (
    <div
      className="board"
      id="planning-board"
      onDragStart={(event) => {
        const card = (event.target as Element).closest<HTMLElement>('[data-order]')
        if (!card || !drag.draggable) return
        event.dataTransfer.effectAllowed = 'move'
        event.dataTransfer.setData('text/plain', card.dataset.order!)
        dragged.current = card.dataset.order!
      }}
      onDragOver={(event) => {
        if (!dragged.current) return
        setMoving(dragged.current)
        const zone = dropZoneOf(event)
        setOver(zone)
        if (!zone) return
        event.preventDefault()
        event.dataTransfer.dropEffect = 'move'
      }}
      onDragLeave={(event) => {
        if (!event.currentTarget.contains(event.relatedTarget as Node | null)) setOver(null)
      }}
      onDrop={(event) => {
        const zone = dropZoneOf(event)
        const order = dragged.current
        if (!zone || !order) return
        event.preventDefault()
        actions.onDrop(order, zone)
        end()
      }}
      onDragEnd={end}
    >
      {shown.map((lane) => (
        <Column key={lane.id} lane={lane} lanes={lanes} plan={plan} drag={drag} actions={actions} />
      ))}
    </div>
  )
}
