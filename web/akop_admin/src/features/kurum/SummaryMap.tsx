import L from 'leaflet'
import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { openTab } from '../../core/urlParams'
import { useLive } from '../../core/api/useLive'
import { createMap, noteIcon, pinIcon } from './leaflet'
import { deleteNote, fetchNotes, NOTE_MAX, saveNote, type MapNote } from './mapNotes'
import { PRIORITY_LABEL, relativeTime, STATUS_LABEL, type PoolReport, type PriorityLevel } from './pool'
import { useAction } from './useAction'

const COLOR: Record<PriorityLevel, string> = { Critical: '#DC2626', High: '#EB7B28', Medium: '#F5CF00', Low: '#64748B' }
const LEVELS = Object.keys(COLOR) as PriorityLevel[]

/** İğnenin üstüne gelince çıkan bilgi. İhbar metni vatandaştan gelir, bu yüzden HTML olarak değil metin olarak eklenir. */
function pinInfo(r: PoolReport) {
  const box = document.createElement('div')
  const line = (tag: 'strong' | 'span', text: string) => {
    const el = document.createElement(tag)
    el.textContent = text
    box.append(el)
  }
  line('strong', r.title)
  line('span', r.categoryName)
  line('span', `${STATUS_LABEL[r.status]} · Öncelik: ${PRIORITY_LABEL[r.priority.level]}`)
  line('span', r.candidate ? `Birim: ${r.candidate.departmentName}` : 'Kurumunuza yönlendirilmedi')
  if (r.candidate?.acceptedByOrganizationName) line('span', `Üstlenen: ${r.candidate.acceptedByOrganizationName}`)
  line('span', `${r.reporterCount} kişi bildirdi · ${relativeTime(r.createdAt)}`)
  return box
}

/** Leaflet simge iğnelere ad vermez; ekran okuyucu için eklenir. */
const named = (marker: L.Marker, name: string) => marker.on('add', () => marker.getElement()!.setAttribute('aria-label', name))

const onPress = (marker: L.Marker, action: () => void) =>
  marker.on('click', action).on('keypress', (e) => {
    if ((e as L.LeafletKeyboardEvent).originalEvent.key === 'Enter') action()
  })

/**
 * Havuzdaki bütün ihbarlar; iğneye basınca ihbar havuzda açılır.
 * shortcut: yakın iğneler gruplanmaz; harita okunmaz hâle gelirse (yüzlerce ihbar) kümeleme eklenmeli
 */
export default function SummaryMap({ reports, token }: { reports: PoolReport[]; token: string }) {
  const [map, setMap] = useState<L.Map | null>(null)
  const touched = useRef(false)
  const [full, setFull] = useState(false)
  const [hidden, setHidden] = useState<PriorityLevel[]>([])
  const shown = useMemo(() => reports.filter((r) => !hidden.includes(r.priority.level)), [reports, hidden])

  const container = useCallback((element: HTMLDivElement) => {
    const m = createMap(element)
    setMap(m)
    return () => {
      m.remove()
      setMap(null)
    }
  }, [])

  useEffect(() => {
    if (!map) return
    const markers = shown.map((r) => {
      const marker = L.marker([r.latitude, r.longitude], {
        icon: pinIcon(COLOR[r.priority.level]),
        // Üst üste gelince öncelikli olan görünür
        zIndexOffset: r.priority.score * 1000,
      }).bindTooltip(() => pinInfo(r), { direction: 'top', offset: [0, -36], className: 'map-info' })
      named(marker, `${PRIORITY_LABEL[r.priority.level]}: ${r.title}`)
      return onPress(marker, () => openTab('pool', { ihbar: r.id }))
    })
    const layer = L.layerGroup(markers).addTo(map)
    // Yalnızca ilk açılışta; yenileme kullanıcının yakınlaştırmasını bozmasın
    if (!map.getZoom()) fit(map, shown)
    return () => {
      layer.remove()
    }
  }, [map, shown])

  // Harita kutusu sonradan boy değiştirir (birimler yüklenir, not formu açılır, tam ekran)
  useEffect(() => {
    if (!map) return
    const observer = new ResizeObserver(() => {
      map.invalidateSize()
      if (!touched.current) fit(map, reports)
    })
    observer.observe(map.getContainer())
    return () => observer.disconnect()
  }, [map, reports])

  useEffect(() => {
    if (!map || !full) return
    // Tam ekranda kaydırılacak sayfa yok, tekerlek haritayı yakınlaştırabilir
    map.scrollWheelZoom.enable()
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setFull(false)
    }
    window.addEventListener('keydown', onKey)
    return () => {
      map.scrollWheelZoom.disable()
      window.removeEventListener('keydown', onKey)
    }
  }, [map, full])

  const toggle = (level: PriorityLevel) =>
    setHidden((list) => (list.includes(level) ? list.filter((l) => l !== level) : [...list, level]))

  return (
    <section className={`org-card summary-map-card${full ? ' summary-map-full' : ''}`} aria-labelledby="summary-map-title">
      <div className="summary-head">
        <h2 id="summary-map-title">İhbar haritası</h2>
        <ul className="summary-legend" aria-label="Önceliğe göre göster">
          {LEVELS.map((level) => (
            <li key={level}>
              <button type="button" aria-pressed={!hidden.includes(level)} onClick={() => toggle(level)}>
                <span style={{ backgroundColor: COLOR[level] }} aria-hidden="true" />
                {PRIORITY_LABEL[level]}
              </button>
            </li>
          ))}
        </ul>
        <div className="summary-map-actions">
          <button type="button" className="org-secondary" disabled={shown.length === 0} onClick={() => fit(map!, shown)}>
            Hepsini sığdır
          </button>
          <button type="button" className="org-secondary" onClick={() => setFull(!full)}>
            {full ? 'Tam ekrandan çık' : 'Tam ekran'}
          </button>
        </div>
      </div>
      {map && <MapNotes token={token} map={map} />}
      <div
        ref={container}
        className="pool-map summary-map"
        onPointerDownCapture={() => (touched.current = true)}
        onWheelCapture={() => (touched.current = true)}
        onKeyDownCapture={() => (touched.current = true)}
      />
    </section>
  )
}

function fit(map: L.Map, reports: PoolReport[]) {
  if (reports.length === 0) return
  map.fitBounds(L.latLngBounds(reports.map((r) => [r.latitude, r.longitude])), { padding: [40, 40], maxZoom: 15 })
}

/** Haritadaki notlar: yeni not ortada açılır, haritaya basınca ya da sürükleyince yeri değişir. */
function MapNotes({ token, map }: { token: string; map: L.Map }) {
  const { data, error: loadError, setData } = useLive(['map-notes'], () => fetchNotes(token))
  const notes = useMemo(() => data ?? [], [data])
  const [draft, setDraft] = useState<MapNote | null>(null)
  const { busy, error, run } = useAction()
  const draftId = draft?.id

  useEffect(() => {
    const markers = notes
      .filter((n) => n.id !== draftId)
      .map((n) => {
        const text = document.createElement('div')
        text.textContent = n.text
        const marker = L.marker([n.latitude, n.longitude], { icon: noteIcon }).bindTooltip(text, { direction: 'top', offset: [0, -14], className: 'map-info' })
        return onPress(named(marker, `Not: ${n.text}`), () => setDraft(n))
      })
    const layer = L.layerGroup(markers).addTo(map)
    return () => {
      layer.remove()
    }
  }, [notes, draftId, map])

  const latitude = draft?.latitude
  const longitude = draft?.longitude
  useEffect(() => {
    if (latitude === undefined || longitude === undefined) return
    const move = ({ lat, lng }: L.LatLng) => setDraft((d) => d && { ...d, latitude: lat, longitude: lng })
    const onClick = (e: L.LeafletMouseEvent) => move(e.latlng)
    const marker = L.marker([latitude, longitude], { icon: noteIcon, draggable: true, zIndexOffset: 1e6 }).addTo(map)
    marker.on('dragend', () => move(marker.getLatLng()))
    map.on('click', onClick)
    return () => {
      marker.remove()
      map.off('click', onClick)
    }
  }, [latitude, longitude, map])

  function start() {
    const { lat, lng } = map.getCenter()
    setDraft({ id: '', latitude: lat, longitude: lng, text: '' })
  }

  const others = (list: MapNote[]) => list.filter((n) => n.id !== draftId)

  const save = (note: MapNote) =>
    run(async () => {
      const saved = await saveNote(token, note)
      await setData((list) => [...others(list), saved])
      setDraft(null)
    })

  const remove = (id: string) =>
    run(async () => {
      await deleteNote(token, id)
      await setData(others)
      setDraft(null)
    })

  if (!draft) {
    return (
      <div className="map-note-bar">
        <button type="button" className="org-secondary" disabled={!data} onClick={start}>Not ekle</button>
        {loadError && !data && <span className="org-note">Harita notları yüklenemedi.</span>}
        {notes.length > 0 && <span className="org-note">Haritada {notes.length} not var. Kurumunuzdaki herkes görür.</span>}
      </div>
    )
  }

  const text = draft.text.trim()
  return (
    <form
      className="map-note-form"
      onSubmit={(e) => {
        e.preventDefault()
        if (text) void save({ ...draft, text })
      }}
    >
      <div className="org-field">
        <label htmlFor="map-note">Not</label>
        <textarea id="map-note" rows={2} maxLength={NOTE_MAX} autoFocus value={draft.text} onChange={(e) => setDraft({ ...draft, text: e.target.value })} />
      </div>
      <p className="org-note">Yerini değiştirmek için haritaya basın ya da notu sürükleyin. Kurumunuzdaki herkes görür.</p>
      {error && <p className="org-error" role="alert">{error}</p>}
      <div className="map-note-bar">
        <button type="submit" className="org-primary" disabled={!text || busy}>Notu kaydet</button>
        <button type="button" className="org-secondary" onClick={() => setDraft(null)}>Vazgeç</button>
        {draft.id && (
          <button type="button" className="org-secondary" disabled={busy} onClick={() => remove(draft.id)}>Notu sil</button>
        )}
      </div>
    </form>
  )
}
