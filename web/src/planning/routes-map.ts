import { getApiRoutes, type PlanResponse, type PlannedOrderEntry, type RoadRouteResponse } from '../api/generated.ts'
import { L, baseMap, element } from '../ui/base-map.ts'
import { count, formatDecimal } from '../ui/format.ts'
import { stopColor, token } from '../ui/tokens.ts'
import { laneOf, lanesOf, placeOf, tripIndex, type Lane } from './lanes.ts'

// Harta curselor: cursele flotei pe drumurile reale, opririle numerotate în culoarea cursei, celelalte comenzi în
// culoarea transportului și depozitul. Drumurile le dă serverul nostru (/api/routes), din serverul de rutare local:
// adresele clienților nu pleacă în afară. Până răspunde, sau dacă nu răspunde, cursa se desenează dreaptă.

/** Culoarea cursei a i-a (0, 1, 2 …): aceleași culori ca opririle. */
export const routeColor = (index: number) => stopColor(index + 1)

/** O mutare din fereastra unei comenzi: comanda și unde („vehicle:v1”, o coloană; null: înapoi la propunerea automată). */
export type MoveTo = (order: string, target: string | null) => void

export type RoutesMap = {
  /** Desenează planul; cu `highlight`, cursa acelei mașini, iar celelalte se estompează. */
  update: (plan: PlanResponse, highlight: string | null) => void
  /** Încadrează cursa mașinii (sau tot planul, fără ea). */
  focus: (vehicleId: string | null) => void
  destroy: () => void
}

type Point = { lat: number; lng: number }

const latLng = ({ lat, lng }: Point): L.LatLngTuple => [lat, lng]

const roads = new Map<string, Promise<RoadRouteResponse | null>>()

/** Drumul real printre puncte, ținut minte cât merge aplicația; null dacă serverul de rutare nu răspunde. */
function roadRoute(points: Point[]) {
  const key = points.map(({ lat, lng }) => `${lng.toFixed(5)},${lat.toFixed(5)}`).join(';')
  let route = roads.get(key)
  if (!route) {
    route = getApiRoutes({ p: key }).catch(() => null)
    roads.set(key, route)
  }
  return route
}

const km = (value: number) => `${formatDecimal(value, 0)} km`
const m3 = (value: number) => `${formatDecimal(value, 1)} m³`
const dot = (lane: Lane) => element('span', `method-dot lane-${lane.color}`)

const stopIcon = (stop: number | null, color: string, dim: boolean) =>
  L.divIcon({
    className: '',
    html: `<span class="map-stop${dim ? ' is-dim' : ''}" style="--stop-color:${color}">${stop ?? ''}</span>`,
    iconSize: [22, 22],
    iconAnchor: [11, 11],
  })

const depotIcon = L.divIcon({ className: '', html: '<span class="map-depot">D</span>', iconSize: [24, 24], iconAnchor: [12, 12] })

/** Fereastra unei comenzi: datele ei și, dacă planul se poate schimba (`move`), cu ce pleacă. */
function orderPopup(order: PlannedOrderEntry, plan: PlanResponse, lanes: Lane[], move: MoveTo | undefined, close: () => void) {
  const lane = laneOf(lanes, order.method)
  const top = element('div', 'order-card-top', element('span', 'order-id', order.id), ' ', element('span', `badge method-badge lane-${lane.color}`, lane.one))
  if (order.stop) top.append(' ', element('span', 'order-time', `oprirea ${order.stop}`))
  const popup = element(
    'div',
    'map-popup',
    top,
    element('div', 'order-client', order.client),
    element('div', 'order-meta', `${order.city}, ${order.county} · ${count(order.parcels, 'colet', 'colete')} · ${m3(order.m3)} · ${km(order.km)}`),
    element('div', 'order-meta', order.reason),
  )
  if (!move) return popup

  const where = placeOf(order)
  const button = (target: string, marker: Node, label: string, note = '') => {
    const node = element('button', `map-assign-btn${target.startsWith('vehicle:') ? ' is-van' : ''}${where === target ? ' is-active' : ''}`, marker, element('span', '', label))
    if (note) node.append(element('small', '', note))
    node.setAttribute('type', 'button')
    node.addEventListener('click', () => {
      close()
      move(order.id, target)
    })
    return node
  }
  const vans = plan.vehicles.map((vehicle, index) => {
    const marker = element('span', 'method-dot')
    marker.style.background = routeColor(index)
    return button(`vehicle:${vehicle.id}`, marker, vehicle.plate, vehicle.destination ? `→ ${vehicle.destination}` : 'fără cursă')
  })
  const carriers = lanes.filter((each) => each.carrier).map((each) => button(each.id, dot(each), each.one))
  popup.append(
    element('div', 'map-assign-title', 'Trimite cu'),
    element('div', 'map-assign', ...vans, ...carriers, button('neplanificat', dot(laneOf(lanes, 'neplanificat')), 'Neplanificat')),
  )
  if (order.manual) {
    const back = element('button', 'btn btn-link btn-sm p-0 mt-1', 'Revino la propunerea automată')
    back.setAttribute('type', 'button')
    back.addEventListener('click', () => {
      close()
      move(order.id, null)
    })
    popup.append(back)
  }
  return popup
}

/** Harta în `host`; cu `move`, fereastra unei comenzi o poate trimite cu altă mașină sau alt transportator. */
export function createRoutesMap(host: HTMLElement, move?: MoveTo): RoutesMap {
  const map = baseMap(host, { attribution: 'rute OSRM' })
  const routes = L.layerGroup().addTo(map)
  const markers = L.layerGroup().addTo(map)
  const legendBox = L.DomUtil.create('div', 'map-legend')
  const legend = new L.Control({ position: 'topright' })
  legend.onAdd = () => legendBox
  legend.addTo(map)

  let version = 0 // un drum venit după o altă desenare nu se mai pune
  let fitted = false
  let last: PlanResponse | null = null

  function drawLegend(lanes: Lane[]) {
    const stop = element('span', 'map-stop is-legend', '1')
    stop.style.setProperty('--stop-color', routeColor(0))
    legendBox.replaceChildren(
      element('div', '', stop, ' Oprire mașină proprie'),
      ...[...lanes.filter((lane) => lane.carrier), laneOf(lanes, 'neplanificat')].map((lane) => {
        const marker = dot(lane)
        marker.style.borderRadius = '50%' // punctele de pe hartă sunt rotunde
        return element('div', '', marker, ` ${lane.label}`)
      }),
      element('div', '', element('span', 'map-depot is-legend', 'D'), ' Depozit'),
    )
  }

  function update(plan: PlanResponse, highlight: string | null) {
    const current = ++version
    last = plan
    const lanes = lanesOf(plan.settings)
    const { depot } = plan
    routes.clearLayers()
    markers.clearLayers()
    drawLegend(lanes)

    plan.vehicles.forEach((vehicle, index) => {
      if (!vehicle.orders.length) return
      const dim = highlight !== null && highlight !== vehicle.id
      const points: Point[] = [depot, ...vehicle.orders, depot]
      const line = L.polyline(
        points.map(latLng),
        { color: routeColor(index), weight: 4, opacity: dim ? 0.15 : 0.45, dashArray: '6 8' },
      )
        .bindTooltip(element('span', '', `${vehicle.plate} → ${vehicle.destination ?? ''} · ${km(vehicle.km)}`), { sticky: true })
        .addTo(routes)
      void roadRoute(points).then((road) => {
        if (!road || current !== version) return
        line.setLatLngs(road.coords.map(([lat, lng]) => latLng({ lat: lat!, lng: lng! })))
        line.setStyle({ dashArray: undefined, opacity: dim ? 0.2 : 0.85 })
      })
    })

    for (const order of plan.orders) {
      const onTrip = order.method === 'flota' && order.vehicleId
      const dim = highlight !== null && highlight !== order.vehicleId
      const marker = onTrip
        ? L.marker([order.lat, order.lng], {
            icon: stopIcon(order.stop, routeColor(tripIndex(plan, order.vehicleId)), dim),
            title: `${order.id} · ${order.city}`,
            zIndexOffset: dim ? 300 : 500,
          })
        : L.circleMarker([order.lat, order.lng], {
            radius: order.big ? 7 : 5,
            color: '#fff',
            weight: 1.5,
            fillColor: token(laneOf(lanes, order.method).color),
            fillOpacity: highlight ? 0.35 : 0.95,
          })
      marker
        .bindPopup(() => orderPopup(order, plan, lanes, move, () => map.closePopup()), { minWidth: 280, maxWidth: 320, keepInView: true })
        .addTo(markers)
    }

    L.marker([depot.lat, depot.lng], { icon: depotIcon, zIndexOffset: 1000 })
      .bindTooltip(element('span', '', `Depozit · ${depot.name}`))
      .addTo(markers)

    map.invalidateSize()
    if (fitted) return
    if (plan.orders.length) {
      map.fitBounds(L.latLngBounds([...plan.orders, depot].map(latLng)), { padding: [30, 30] })
      fitted = true
    } else if (current === 1) {
      map.setView([depot.lat, depot.lng], 11)
    }
  }

  function focus(vehicleId: string | null) {
    if (!last) return
    const vehicle = last.vehicles.find((each) => each.id === vehicleId)
    const points: Point[] = vehicle ? [last.depot, ...vehicle.orders] : [last.depot, ...last.orders]
    if (points.length > 1) map.fitBounds(L.latLngBounds(points.map(latLng)), { padding: [40, 40], animate: false })
    else map.setView([last.depot.lat, last.depot.lng], 11, { animate: false })
  }

  return {
    update,
    focus,
    destroy: () => {
      version += 1
      map.remove()
    },
  }
}
