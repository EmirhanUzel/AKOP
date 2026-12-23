import L from 'leaflet'
import { useEffect, useRef } from 'react'
import { openTab } from '../../core/urlParams'
import { createMap, pinIcon } from './leaflet'
import { PRIORITY_LABEL, type PoolReport, type PriorityLevel } from './pool'

const COLOR: Record<PriorityLevel, string> = { Critical: '#DC2626', High: '#EB7B28', Medium: '#F5CF00', Low: '#64748B' }

/**
 * Havuzdaki bütün ihbarlar; iğneye basınca ihbar havuzda açılır.
 * shortcut: yakın iğneler gruplanmaz; harita okunmaz hâle gelirse (yüzlerce ihbar) kümeleme eklenmeli
 */
export default function SummaryMap({ reports }: { reports: PoolReport[] }) {
  const ref = useRef<HTMLDivElement>(null)
  const map = useRef<L.Map>(null)

  useEffect(() => {
    map.current = createMap(ref.current!)
    return () => {
      map.current!.remove()
      map.current = null
    }
  }, [])

  useEffect(() => {
    const m = map.current!
    const markers = reports.map((r) => {
      const open = () => openTab('pool', { ihbar: r.id })
      return L.marker([r.latitude, r.longitude], {
        icon: pinIcon(COLOR[r.priority.level]),
        title: `${PRIORITY_LABEL[r.priority.level]}: ${r.title}`,
        // Üst üste gelince öncelikli olan görünür
        zIndexOffset: r.priority.score * 1000,
      })
        .on('click', open)
        .on('keypress', (e) => {
          if ((e as L.LeafletKeyboardEvent).originalEvent.key === 'Enter') open()
        })
    })
    const layer = L.featureGroup(markers).addTo(m)
    // Yalnızca ilk açılışta; yenileme kullanıcının yakınlaştırmasını bozmasın
    if (!m.getZoom()) m.fitBounds(layer.getBounds(), { padding: [40, 40], maxZoom: 15 })
    return () => {
      layer.remove()
    }
  }, [reports])

  return (
    <section className="org-card summary-map-card" aria-labelledby="summary-map-title">
      <div className="summary-head">
        <h2 id="summary-map-title">İhbar haritası</h2>
        <ul className="summary-legend" aria-label="İğne renkleri">
          {(Object.keys(COLOR) as PriorityLevel[]).map((level) => (
            <li key={level}>
              <span style={{ backgroundColor: COLOR[level] }} aria-hidden="true" />
              {PRIORITY_LABEL[level]}
            </li>
          ))}
        </ul>
      </div>
      <div ref={ref} className="pool-map summary-map" />
    </section>
  )
}
