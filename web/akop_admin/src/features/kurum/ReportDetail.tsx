import { useEffect, useRef, useState, type ReactNode } from 'react'
import AuthPhoto from './AuthPhoto'
import {
  acceptCandidate,
  decisionError,
  rejectCandidate,
  REJECT_MIN_LENGTH,
  relativeTime,
  resolveReport,
  similarityPercent,
  STATUS_LABEL,
  type PoolReport,
} from './pool'
import ReportMap from './ReportMap'
import ReportWorkOrder from '../work_orders/ReportWorkOrder'
import ReviewTools from './ReviewTools'
import './PoolPage.css'

export function PriorityBadge({ report: r }: { report: PoolReport }) {
  return (
    <span className={`pool-priority pool-priority-${r.priority.level}`} title={`Öncelik puanı: ${r.priority.score}`}>
      {r.priority.label}
    </span>
  )
}

/** İhbar ayrıntısı: havuz ve inceleme ekranı aynı bileşeni kullanır; ihbar değişince sıfırlansın diye key={report.id} verilir.
 * [children] inceleme kuyruğuna özel bölümdür. */
export default function ReportDetail({
  report: r,
  token,
  oversight = false,
  onChange,
  onReviewed,
  onClose,
  children,
}: {
  report: PoolReport
  token: string
  /** Kurum hesabı: karar ve düzeltme birimindir, burada yalnızca birime dağıtılır. */
  oversight?: boolean
  /** Üstlen/Reddet sonrası ihbarın yeni hâli. */
  onChange: (change: (r: PoolReport) => PoolReport) => void
  /** Kategori/birim değişikliği ya da ek bilgi talebi sonrası gösterilecek sonuç; liste yeniden çekilir. */
  onReviewed: (message: string) => void
  onClose: () => void
  children?: ReactNode
}) {
  const ref = useRef<HTMLElement>(null)
  // Klavye ve ekran okuyucu ayrıntıdan devam eder; dar ekranda liste yerine ayrıntı açıldığından başa kaydırır
  useEffect(() => {
    ref.current?.focus()
  }, [r.id])

  return (
    <section ref={ref} tabIndex={-1} className="org-card pool-detail" aria-labelledby="pool-detail-title">
      <div className="pool-detail-head">
        <div>
          <h2 id="pool-detail-title">{r.title}</h2>
          <p className="pool-item-meta">
            {r.categoryName} · {r.district ? `${r.district}, ` : ''}{r.city} · {relativeTime(r.createdAt)}
          </p>
        </div>
        <span className={`pool-status pool-status-${r.status}`}>{STATUS_LABEL[r.status]}</span>
        <button type="button" className="org-secondary" onClick={onClose}>Kapat</button>
      </div>

      {r.relevant && r.relevanceReason && (
        <p className="pool-reason">Neden size gösteriliyor: {r.relevanceReason}</p>
      )}

      {r.candidate && <Decision report={r} token={token} oversight={oversight} onChange={onChange} />}
      {oversight && <ReviewTools report={r} token={token} oversight onReviewed={onReviewed} />}

      <div className="pool-media">
        {r.imageUrls.length > 0 ? (
          <div className="pool-photos" aria-label="İhbar fotoğrafları" tabIndex={0}>
            {r.imageUrls.map((url, i) => (
              <AuthPhoto key={url} path={url} token={token} alt={`Fotoğraf ${i + 1}`} />
            ))}
          </div>
        ) : (
          <p className="pool-photo-empty">Bu ihbarın fotoğrafı yok.</p>
        )}
        <ReportMap latitude={r.latitude} longitude={r.longitude} />
      </div>

      {children}

      <div className="pool-facts">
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
        {r.answers.length > 0 && (
          <div className="pool-why">
            <h3>Vatandaşın cevapları</h3>
            <dl className="pool-answers">
              {r.answers.map((a) => (
                <div key={a.question}>
                  <dt>{a.question}</dt>
                  <dd>{a.answer}</dd>
                </div>
              ))}
            </dl>
          </div>
        )}
      </div>

      {r.similarReports.length > 0 && (
        <div className="pool-similar">
          <h3>Benzer ihbarlar ({r.similarReports.length})</h3>
          <p className="org-note">Bu ihbara bağlanan ihbarlar. Silinmezler, kayıtları durur.</p>
          <ul>
            {r.similarReports.map((s) => (
              <li key={s.id}>
                <span className="pool-similar-title">{s.title}</span>
                <span className="pool-similar-meta">
                  {Math.round(s.distanceMeters)} m uzakta · {relativeTime(s.createdAt)} · {STATUS_LABEL[s.status]}
                </span>
                {s.similarity !== null && <span className="pool-similar-score" title="Fotoğraf benzerliği">{similarityPercent(s.similarity)} benzer</span>}
              </li>
            ))}
          </ul>
        </div>
      )}

      {/* İnceleme kuyruğu bağlı ihbarların yalnızca sayısını döner */}
      {r.duplicateCount > 0 && r.similarReports.length === 0 && (
        <p className="pool-merged">Bu ihbara {r.duplicateCount} ihbar daha bağlı. Bağlanan ihbarlar silinmez, kayıtları durur.</p>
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
        <dd>{[r.locationText, r.district, r.city].filter(Boolean).join(', ')}</dd>
        <dt>Bildirilme</dt>
        <dd>{new Date(r.createdAt).toLocaleString('tr-TR')} ({relativeTime(r.createdAt)})</dd>
        <dt>Açıklama</dt>
        <dd>{r.description}</dd>
      </dl>

      {!oversight && <ReviewTools report={r} token={token} onReviewed={onReviewed} />}
    </section>
  )
}

/** Kuruma önerilen ihbar için karar alanı: Üstlen / Reddet, ya da verilmiş kararın sonucu. */
function Decision({
  report: r,
  token,
  oversight,
  onChange,
}: {
  report: PoolReport
  token: string
  oversight: boolean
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

  const resolve = () => decide(() => resolveReport(token, r.id), (x) => ({ ...x, status: 'Resolved' }))

  const who = oversight ? candidate.departmentName : 'Biriminiz'
  if (candidate.status === 'Accepted') {
    return (
      <div className="pool-decide">
        <p className="pool-decision pool-decision-ok" role="status">{who} bu ihbarı {r.status === 'Resolved' ? 'çözdü' : 'üstlendi'}.</p>
        {!oversight && <ReportWorkOrder report={r} token={token} />}
        {error && <p className="org-form-error" role="alert">{error}</p>}
        {!oversight && r.status === 'InProgress' && (
          <button type="button" className="org-primary" disabled={busy} onClick={resolve}>{busy ? 'Gönderiliyor…' : 'Çözüldü'}</button>
        )}
      </div>
    )
  }
  if (candidate.status === 'Rejected') return <p className="pool-decision" role="status">{who} bu ihbarı reddetti.</p>
  if (candidate.status === 'Withdrawn') {
    return <p className="pool-decision" role="status">Bu ihbar artık kurumunuza yönlendirilmiyor (kategorisi düzeltildi).</p>
  }
  if (candidate.status === 'Closed') {
    return (
      <p className="pool-decision" role="status">
        {candidate.acceptedByOrganizationName ? `${candidate.acceptedByOrganizationName} üstlendi.` : 'Bu ihbarı başka bir kurum üstlendi.'}
      </p>
    )
  }

  if (oversight) return <p className="pool-decision" role="status">{candidate.departmentName} biriminin kararı bekleniyor.</p>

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
