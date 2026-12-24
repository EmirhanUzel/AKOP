import L from 'leaflet'
import 'leaflet/dist/leaflet.css'

export const pinIcon = (color: string) =>
  L.divIcon({
    className: 'pool-pin',
    iconSize: [30, 38],
    iconAnchor: [15, 38],
    html: `<svg viewBox="0 0 30 38" width="30" height="38" aria-hidden="true"><path d="M15 38C6 26 1 21 1 14a14 14 0 0 1 28 0c0 7-5 12-14 24Z" fill="${color}" stroke="#fff" stroke-width="2"/><circle cx="15" cy="14" r="5" fill="#fff"/></svg>`,
  })

export const noteIcon = L.divIcon({
  className: 'pool-pin',
  iconSize: [28, 28],
  iconAnchor: [14, 14],
  html: '<svg viewBox="0 0 28 28" width="28" height="28" aria-hidden="true"><path d="M3 3h22v15l-7 7H3Z" fill="#FFE75E" stroke="#3B3200" stroke-width="1.5"/><path d="M8 10h12M8 15h8" stroke="#3B3200" stroke-width="1.8" stroke-linecap="round"/></svg>',
})

/** Karolar mobil uygulamadaki gibi OpenStreetMap'ten gelir. */
export function createMap(element: HTMLElement, options?: L.MapOptions) {
  // Sayfa kaydırılırken tekerlek haritayı yakınlaştırmasın
  const map = L.map(element, { scrollWheelZoom: false, ...options })
  L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
    maxZoom: 19,
    attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
  }).addTo(map)
  return map
}
