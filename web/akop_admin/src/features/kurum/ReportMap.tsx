import L from 'leaflet'
import { useEffect, useRef } from 'react'
import { createMap, pinIcon } from './leaflet'

const PIN = pinIcon('#C2410C')

/** İhbarın konumu. */
export default function ReportMap({ latitude, longitude }: { latitude: number; longitude: number }) {
  const ref = useRef<HTMLDivElement>(null)

  useEffect(() => {
    const map = createMap(ref.current!, { center: [latitude, longitude], zoom: 16 })
    L.marker([latitude, longitude], { icon: PIN, keyboard: false, interactive: false }).addTo(map)
    return () => {
      map.remove()
    }
  }, [latitude, longitude])

  return <div ref={ref} className="pool-map" role="region" aria-label="İhbarın konumu" />
}
