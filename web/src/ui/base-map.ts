import L from 'leaflet'
import 'leaflet/dist/leaflet.css'

// Harta de bază a aplicației: Leaflet, cu plăcile OpenStreetMap. Doar aici se încarcă Leaflet; hărțile paginilor
// (containerele, apoi cursele) îl iau de aici, cu tot cu ce desenează pe hartă.

export { L }

/** O hartă în `element`, cu plăcile OpenStreetMap și sursa datelor paginii în atribuire. */
export function baseMap(element: HTMLElement, { attribution = '', ...options }: L.MapOptions & { attribution?: string } = {}) {
  const map = L.map(element, { zoomSnap: 0.5, ...options })
  L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
    maxZoom: 18,
    attribution: `&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>${attribution ? ` · ${attribution}` : ''}`,
  }).addTo(map)
  return map
}

/** Un element al unei ferestre de pe hartă, cu clasa și copiii lui: textele (de la clienți, de la surse) intră ca text, nu ca HTML. */
export function element(tag: string, className: string, ...children: (Node | string)[]) {
  const node = document.createElement(tag)
  node.className = className
  node.append(...children)
  return node
}
