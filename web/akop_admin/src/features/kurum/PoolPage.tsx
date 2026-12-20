import { useEffect, useMemo, useState } from 'react'
import { ApiError } from '../../core/api/http'
import {
  fetchPool,
  PRIORITY_LABEL,
  relativeTime,
  STATUS_LABEL,
  type PoolReport,
  type PoolStatus,
  type PriorityLevel,
} from './pool'
import ReportDetail, { PriorityBadge } from './ReportDetail'
import ReviewToast from './ReviewToast'
import './PoolPage.css'

/** Kurumun ihbar havuzu: öncelik sırasında ihbarlar, kuruma yönlendirilenler için bildirim, ayrıntı ve Üstlen/Reddet. */
export default function PoolPage({ token, onSignOut }: { token: string; onSignOut?: () => void }) {
  const [reports, setReports] = useState<PoolReport[] | null>(null)
  const [error, setError] = useState('')
  const [onlyRelevant, setOnlyRelevant] = useState(false)
  const [category, setCategory] = useState('')
  const [status, setStatus] = useState<PoolStatus | ''>('')
  const [level, setLevel] = useState<PriorityLevel | ''>('')
  const [query, setQuery] = useState('')
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [notice, setNotice] = useState('')
  const [version, setVersion] = useState(0)
  const [seen, setSeen] = useState<Set<string>>(new Set())

  useEffect(() => {
    let active = true
    fetchPool(token)
      .then((list) => active && setReports(list))
      .catch((err) => {
        if (!active) return
        if (err instanceof ApiError && err.status === 401) onSignOut?.()
        setError('İhbarlar yüklenemedi.')
      })
    return () => {
      active = false
    }
  }, [token, onSignOut, version])

  const categories = useMemo(() => {
    const map = new Map<string, string>()
    for (const r of reports ?? []) map.set(r.categoryCode, r.categoryName)
    return [...map]
  }, [reports])

  const shown = useMemo(() => {
    const q = query.trim().toLocaleLowerCase('tr')
    return (reports ?? [])
      .filter((r) => !onlyRelevant || r.relevant)
      .filter((r) => !category || r.categoryCode === category)
      .filter((r) => !status || r.status === status)
      .filter((r) => !level || r.priority.level === level)
      .filter((r) => !q || `${r.title} ${r.description} ${r.locationText} ${r.district ?? ''}`.toLocaleLowerCase('tr').includes(q))
  }, [reports, onlyRelevant, category, status, level, query])

  const unseen = (reports ?? []).filter((r) => r.relevant && r.status === 'Pending' && !seen.has(r.id))
  const selected = reports?.find((r) => r.id === selectedId) ?? null

  function open(r: PoolReport) {
    setSelectedId(r.id)
    setSeen((s) => new Set(s).add(r.id))
  }

  // Karar sonrası liste yeniden çekilmez; yalnız o ihbar güncellenir
  function update(id: string, change: (r: PoolReport) => PoolReport) {
    setReports((list) => list && list.map((r) => (r.id === id ? change(r) : r)))
  }

  // Kategori ya da birim değişince yönlendirme de değişir; liste sunucudan tazelenir
  function reviewed(message: string) {
    setNotice(message)
    setVersion((v) => v + 1)
  }

  return (
    <>
      {unseen.length > 0 && (
        <div className="pool-alert" role="status">
          <span className="pool-alert-dot" aria-hidden="true" />
          <p>
            <strong>{unseen.length} yeni ihbar</strong> kurumunuzla ilgili olabilir.
          </p>
          <button type="button" onClick={() => setOnlyRelevant(true)}>Göster</button>
        </div>
      )}

      <section className="org-card" aria-labelledby="pool-title">
        <h2 id="pool-title">İhbar havuzu</h2>

        <div className="pool-filters">
          <input
            type="search"
            aria-label="İhbarlarda ara"
            placeholder="Başlık, açıklama ya da konum ara"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
          />
          <select aria-label="Kategori" value={category} onChange={(e) => setCategory(e.target.value)}>
            <option value="">Tüm kategoriler</option>
            {categories.map(([code, name]) => (
              <option key={code} value={code}>{name}</option>
            ))}
          </select>
          <select aria-label="Durum" value={status} onChange={(e) => setStatus(e.target.value as PoolStatus | '')}>
            <option value="">Tüm durumlar</option>
            {Object.entries(STATUS_LABEL).map(([value, label]) => (
              <option key={value} value={value}>{label}</option>
            ))}
          </select>
          <select aria-label="Öncelik" value={level} onChange={(e) => setLevel(e.target.value as PriorityLevel | '')}>
            <option value="">Tüm öncelikler</option>
            {Object.entries(PRIORITY_LABEL).map(([value, label]) => (
              <option key={value} value={value}>{label}</option>
            ))}
          </select>
          <label className="pool-toggle">
            <input type="checkbox" checked={onlyRelevant} onChange={(e) => setOnlyRelevant(e.target.checked)} />
            Yalnızca kurumumla ilgili olabilecekler
          </label>
        </div>

        {error && <p className="org-form-error" role="alert">{error}</p>}
        {!reports && !error && <p className="org-note">Yükleniyor…</p>}
        {reports && shown.length === 0 && <p className="org-note">Bu filtrelere uyan ihbar yok.</p>}

        <ul className="pool-list">
          {shown.map((r) => (
            <li key={r.id}>
              <button
                type="button"
                className="pool-item"
                aria-current={r.id === selectedId ? 'true' : undefined}
                onClick={() => open(r)}
              >
                <span className="pool-item-head">
                  <PriorityBadge report={r} />
                  <span className="pool-item-title">{r.title}</span>
                  <span className={`pool-status pool-status-${r.status}`}>{STATUS_LABEL[r.status]}</span>
                </span>
                <span className="pool-item-meta">
                  {r.categoryName} · {r.district ? `${r.district}, ` : ''}{r.city} · {relativeTime(r.createdAt)}
                </span>
                {r.relevant && <span className="pool-relevant">Kurumunuza yönlendirildi</span>}
                {r.duplicateCount > 0 && <span className="pool-dup-badge">+{r.duplicateCount} benzer ihbar</span>}
                {r.awaitingInfo && <span className="pool-awaiting">Ek bilgi bekleniyor</span>}
              </button>
            </li>
          ))}
        </ul>
      </section>

      {selected && (
        <ReportDetail
          key={selected.id}
          report={selected}
          token={token}
          onChange={(change) => update(selected.id, change)}
          onReviewed={reviewed}
          onClose={() => setSelectedId(null)}
        />
      )}

      {notice && <ReviewToast message={notice} onClose={() => setNotice('')} />}
    </>
  )
}
