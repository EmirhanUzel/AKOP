import { useEffect, useMemo, useRef, useState } from 'react'
import { ApiError } from '../../core/api/http'
import {
  acceptCandidate,
  decisionError,
  fetchPool,
  POOL_IS_SAMPLE,
  PRIORITY_LABEL,
  rejectCandidate,
  REJECT_MIN_LENGTH,
  relativeTime,
  similarityPercent,
  STATUS_LABEL,
  type PoolReport,
  type PoolStatus,
  type PriorityLevel,
} from './pool'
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
  }, [token, onSignOut])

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

  return (
    <>
      {POOL_IS_SAMPLE && (
        <p className="pool-sample" role="note">
          Örnek veri gösteriliyor. İhbar havuzu servisi hazır olduğunda gerçek ihbarlar burada görünecek.
        </p>
      )}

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
              </button>
            </li>
          ))}
        </ul>
      </section>

      {selected && (
        <ReportDetail
          report={selected}
          token={token}
          onChange={(change) => update(selected.id, change)}
          onClose={() => setSelectedId(null)}
        />
      )}
    </>
  )
}

function PriorityBadge({ report: r }: { report: PoolReport }) {
  return (
    <span className={`pool-priority pool-priority-${r.priority.level}`} title={`Öncelik puanı: ${r.priority.score}`}>
      {r.priority.label}
    </span>
  )
}

function ReportDetail({
  report: r,
  token,
  onChange,
  onClose,
}: {
  report: PoolReport
  token: string
  onChange: (change: (r: PoolReport) => PoolReport) => void
  onClose: () => void
}) {
  const ref = useRef<HTMLElement>(null)
  // Ayrıntı listenin altında açılır; görünür alana kaydırılır (jsdom'da scrollIntoView yok)
  useEffect(() => {
    ref.current?.scrollIntoView?.({ behavior: 'smooth', block: 'start' })
  }, [r.id])

  return (
    <section ref={ref} className="org-card pool-detail" aria-labelledby="pool-detail-title">
      <div className="pool-detail-head">
        <h2 id="pool-detail-title">{r.title}</h2>
        <button type="button" className="org-secondary" onClick={onClose}>Kapat</button>
      </div>

      {r.imageUrls.length > 0 ? (
        <div className="pool-photos" aria-label="İhbar fotoğrafları" tabIndex={0}>
          {r.imageUrls.map((url, i) => (
            <img key={url} src={url} alt={`Fotoğraf ${i + 1}`} />
          ))}
        </div>
      ) : (
        <p className="pool-no-photo">Bu ihbarın fotoğrafı yok.</p>
      )}

      {r.relevant && r.relevanceReason && (
        <p className="pool-reason">Neden size gösteriliyor: {r.relevanceReason}</p>
      )}

      <div className="pool-why">
        <h3>
          Neden bu öncelik? <PriorityBadge report={r} /> <span className="pool-score">{r.priority.score} / 100</span>
        </h3>
        {r.priority.reasons.length > 0 ? (
          <ul>
            {r.priority.reasons.map((reason) => (
              <li key={reason}>{reason}</li>
            ))}
          </ul>
        ) : (
          <p className="org-note">Öncelik artıran bir durum bildirilmedi.</p>
        )}
      </div>

      {r.candidate && <Decision key={r.id} report={r} token={token} onChange={onChange} />}

      {r.similarReports.length > 0 && (
        <div className="pool-similar">
          <h3>Benzer ihbarlar ({r.similarReports.length})</h3>
          <p className="org-note">Yakın konumda, aynı soruna ait olabilecek ihbarlar.</p>
          <ul>
            {r.similarReports.map((s) => (
              <li key={s.id}>
                <span className="pool-similar-title">{s.title}</span>
                <span className="pool-similar-meta">
                  {Math.round(s.distanceMeters)} m uzakta · {relativeTime(s.createdAt)} · {STATUS_LABEL[s.status]}
                </span>
                <span className="pool-similar-score" title="Görsel ve konum benzerliği">{similarityPercent(s.similarity)} benzer</span>
              </li>
            ))}
          </ul>
        </div>
      )}

      <dl className="kurum-info">
        <dt>Durum</dt>
        <dd>{STATUS_LABEL[r.status]}</dd>
        {r.candidate && (
          <>
            <dt>Yönlendirilen birim</dt>
            <dd>{r.candidate.departmentName}</dd>
          </>
        )}
        <dt>Kategori</dt>
        <dd>{r.subcategoryName ? `${r.categoryName} · ${r.subcategoryName}` : r.categoryName}</dd>
        <dt>Konum</dt>
        <dd>{r.locationText}, {r.district ? `${r.district}, ` : ''}{r.city}</dd>
        <dt>Bildirilme</dt>
        <dd>{new Date(r.createdAt).toLocaleString('tr-TR')} ({relativeTime(r.createdAt)})</dd>
        <dt>Açıklama</dt>
        <dd>{r.description}</dd>
      </dl>
    </section>
  )
}

/** Kuruma önerilen ihbar için karar alanı: Üstlen / Reddet, ya da verilmiş kararın sonucu. */
function Decision({
  report: r,
  token,
  onChange,
}: {
  report: PoolReport
  token: string
  onChange: (change: (r: PoolReport) => PoolReport) => void
}) {
  const candidate = r.candidate!
  const [rejecting, setRejecting] = useState(false)
  const [reason, setReason] = useState('')
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const reasonOk = reason.trim().length >= REJECT_MIN_LENGTH

  async function decide(action: () => Promise<void>, change: (r: PoolReport) => PoolReport) {
    setBusy(true)
    setError('')
    try {
      await action()
      onChange(change)
    } catch (err) {
      setError(decisionError(err))
    } finally {
      setBusy(false)
    }
  }

  const accept = () =>
    decide(
      () => acceptCandidate(token, candidate.id),
      // Kabulden sonra ReportService ihbarı "Devam eden" yapar (Pending → InProgress)
      (x) => ({ ...x, status: x.status === 'Pending' ? 'InProgress' : x.status, candidate: { ...candidate, status: 'Accepted' } }),
    )
  const reject = () =>
    decide(
      () => rejectCandidate(token, candidate.id, reason.trim()),
      (x) => ({ ...x, candidate: { ...candidate, status: 'Rejected' } }),
    )

  if (candidate.status === 'Accepted') return <p className="pool-decision pool-decision-ok" role="status">Kurumunuz bu ihbarı üstlendi.</p>
  if (candidate.status === 'Rejected') return <p className="pool-decision" role="status">Bu ihbarı reddettiniz.</p>
  if (candidate.status === 'Closed') {
    return (
      <p className="pool-decision" role="status">
        {candidate.acceptedByOrganizationName ? `${candidate.acceptedByOrganizationName} üstlendi.` : 'Bu ihbarı başka bir kurum üstlendi.'}
      </p>
    )
  }

  return (
    <div className="pool-decide">
      {error && <p className="org-form-error" role="alert">{error}</p>}
      {rejecting ? (
        <div className="org-field">
          <label htmlFor="reject-reason">Ret gerekçesi</label>
          <textarea
            id="reject-reason"
            value={reason}
            onChange={(e) => setReason(e.target.value)}
            aria-describedby="reject-hint"
          />
          <span id="reject-hint" className="org-note">En az {REJECT_MIN_LENGTH} karakter. Gerekçe vatandaşa gösterilmez.</span>
          <div className="org-actions">
            <button type="button" className="org-primary" disabled={!reasonOk || busy} onClick={reject}>
              {busy ? 'Gönderiliyor…' : 'Reddet'}
            </button>
            <button type="button" className="org-secondary" disabled={busy} onClick={() => setRejecting(false)}>
              Vazgeç
            </button>
          </div>
        </div>
      ) : (
        <div className="org-actions">
          <button type="button" className="org-primary" disabled={busy} onClick={accept}>
            {busy ? 'Gönderiliyor…' : 'Üstlen'}
          </button>
          <button type="button" className="org-secondary" disabled={busy} onClick={() => setRejecting(true)}>
            Reddet…
          </button>
        </div>
      )}
    </div>
  )
}
