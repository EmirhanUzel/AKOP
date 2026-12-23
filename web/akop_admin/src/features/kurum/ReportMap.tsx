import L from 'leaflet'
import 'leaflet/dist/leaflet.css'
import { useEffect, useRef } from 'react'

const PIN = L.divIcon({
  className: 'pool-pin',
  iconSize: [30, 38],
  iconAnchor: [15, 38],
  html: '<svg viewBox="0 0 30 38" width="30" height="38"><path d="M15 38C6 26 1 21 1 14a14 14 0 0 1 28 0c0 7-5 12-14 24Z" fill="#C2410C" stroke="#fff" stroke-width="2"/><circle cx="15" cy="14" r="5" fill="#fff"/></svg>',
})

/** İhbarın konumu. Karolar mobil uygulamadaki gibi OpenStreetMap'ten gelir. */
export default function ReportMap({ latitude, longitude }: { latitude: number; longitude: number }) {
  const ref = useRef<HTMLDivElement>(null)

  useEffect(() => {
    // Ayrıntı kaydırılırken tekerlek haritayı yakınlaştırmasın
    const map = L.map(ref.current!, { center: [latitude, longitude], zoom: 16, scrollWheelZoom: false })
    L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
      maxZoom: 19,
      attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
    }).addTo(map)
    L.marker([latitude, longitude], { icon: PIN, keyboard: false, interactive: false }).addTo(map)
    return () => {
      map.remove()
    }
  }, [latitude, longitude])

  return <div ref={ref} className="pool-map" role="region" aria-label="İhbarın konumu" />
}
