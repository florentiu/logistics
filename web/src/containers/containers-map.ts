import type { ContainersMapResponse, MapContainer, MapPoint } from '../api/generated.ts'
import { L, baseMap } from '../ui/base-map.ts'
import { dayTimeOf } from '../ui/format.ts'

// Harta containerelor: drumul parcurs (linie plină), cel rămas până la destinație (întreruptă), porturile
// (destinațiile, mai mari) și containerele, unde sunt acum, colorate după stare. Clic pe un container: unde e,
// nava, drumul, ETA-ul și legătura spre pagina lui. Textele de la surse intră în hartă doar ca text, nu ca HTML.

const CONSTANTA: L.LatLngTuple = [44.17, 28.65]

const tone = (name: string) => (name ? ` is-${name}` : '')
const latLng = ({ lat, lng }: MapPoint): L.LatLngTuple => [lat, lng]
const ship = (state: string, extra = '') =>
  `<span class="map-ship${tone(state)}${extra}"><svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><use href="/icons/tabler.svg#ship"/></svg></span>`

/** Un element cu clasă și copii (text sau alte elemente). */
function element(tag: string, className: string, ...children: (Node | string)[]) {
  const node = document.createElement(tag)
  node.className = className
  node.append(...children)
  return node
}

/** Fereastra unui container; legătura spre pagina lui trece prin `open` (navigarea aplicației, nu o pagină nouă). */
function popup(container: MapContainer, open: (number: string) => void) {
  const link = element('a', 'mono fw-medium', container.number)
  link.setAttribute('href', `/containers/${encodeURIComponent(container.number)}`)
  link.addEventListener('click', (event) => {
    if (event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return
    event.preventDefault()
    open(container.number)
  })
  const chip = element('span', `status-chip${tone(container.tone)}`, element('span', 'statusbar-dot'), container.statusTitle)
  const eta = `ETA ${container.eta ? dayTimeOf(container.eta) : '—'}${container.etaPassed ? ', a trecut' : ''}${container.atSea ? ' · loc estimat pe drum' : ''}`
  return element(
    'div',
    'map-popup',
    element('div', 'order-card-top', link, chip),
    element('div', '', container.text),
    element('div', 'order-meta', `${container.origin ?? '—'} → ${container.destination ?? '—'}${container.vessel ? ` · ${container.vessel}` : ''}`),
    element('div', `order-meta${container.etaPassed ? ' text-danger' : ''}`, eta),
  )
}

export type ContainersMap = { draw: (data: ContainersMapResponse) => void; destroy: () => void }

/** Harta în `element`; `draw` o desenează din nou, `destroy` o închide. */
export function createContainersMap(host: HTMLElement, open: (number: string) => void): ContainersMap {
  // harta lumii, cu zoom întreg: la jumătăți de zoom plăcile se măresc și se văd marginile lor pe mare
  const map = baseMap(host, { attribution: 'drumuri pe mare: Eurostat SeaRoute', zoomSnap: 1 })
  const routes = L.layerGroup().addTo(map)
  const ports = L.layerGroup().addTo(map)
  const ships = L.layerGroup().addTo(map)

  const legend = new L.Control({ position: 'topright' })
  legend.onAdd = () => {
    const div = L.DomUtil.create('div', 'map-legend')
    div.innerHTML = [
      `<div>${ship('accent', ' is-legend')} Pe drum</div>`,
      `<div>${ship('success', ' is-legend')} Ajuns</div>`,
      `<div>${ship('', ' is-legend')} La plecare</div>`,
      '<div><span class="map-legend-line is-traveled"></span> Parcurs</div>',
      '<div><span class="map-legend-line is-remaining"></span> De parcurs</div>',
    ].join('')
    return div
  }
  legend.addTo(map)

  function draw(data: ContainersMapResponse) {
    routes.clearLayers()
    ports.clearLayers()
    ships.clearLayers()
    const bounds: L.LatLngTuple[] = []
    for (const route of data.routes) {
      const line = route.line.map(latLng)
      L.polyline(line, { className: `map-sea-route is-${route.kind}`, interactive: false }).addTo(routes)
      bounds.push(...line)
    }
    for (const port of data.ports) {
      L.circleMarker(latLng(port.location), { radius: port.destination ? 6 : 4, className: `map-port${port.destination ? ' is-destination' : ''}` })
        .bindTooltip(element('span', '', port.code ? `${port.name} (${port.code})` : port.name))
        .addTo(ports)
    }
    for (const container of data.containers) {
      const icon = L.divIcon({ className: '', html: ship(container.tone), iconSize: [30, 30], iconAnchor: [15, 15], popupAnchor: [0, -14] })
      L.marker(latLng(container.position), { icon, title: container.number, alt: container.number })
        .bindPopup(() => popup(container, open))
        .addTo(ships)
      bounds.push(latLng(container.position))
    }
    if (bounds.length) map.fitBounds(L.latLngBounds(bounds), { padding: [30, 30], maxZoom: 7 })
    else map.setView(CONSTANTA, 5)
  }

  return { draw, destroy: () => map.remove() }
}
