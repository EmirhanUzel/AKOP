import { useEffect, useState } from 'react'
import { ApiError } from '../../core/api/http'
import { decisionError, relativeTime } from './pool'
import ReportDetail, { PriorityBadge } from './ReportDetail'
import {
  CANDIDATE_LABEL,
  fetchReviewQueue,
  mergeReport,
  REASON_LABEL,
  rerouteReport,
  routingResult,
  unlinkReport,
  type PossibleDuplicate,
  type ReviewReasonCode,
  type ReviewReport,
} from './review'
import ReviewToast from './ReviewToast'
import { useAction } from './useAction'
import './ReviewPage.css'

type Notice = { message: string; undo?: () => void }

const has = (r: ReviewReport, code: ReviewReasonCode) => r.reasons.some((x) => x.code === code)

/** Manuel inceleme: sistemin tek başına sonuçlandıramadığı ihbarlar, nedenleri ve yapılabilecek işlemler. */
export default function ReviewPage({ token, onSignOut }: { token: string; onSignOut?: () => void }) {
  const [reports, setReports] = useState<ReviewReport[] | null>(null)
  const [error, setError] = useState('')
  const [reason, setReason] = useState<ReviewReasonCode | null>(null)
  const [selectedId, setSelectedId] = useState<string | null>(null)
  const [notice, setNotice] = useState<Notice | null>(null)
  const [version, setVersion] = useState(0)

  useEffect(() => {
    let active = true
    fetchReviewQueue(token)
      .then((list) => {
        if (!active) return
        setReports(list)
        setError('')
      })
      .catch((err) => {
        if (!active) return
        if (err instanceof ApiError && err.status === 401) onSignOut?.()
        setError(decisionError(err))
      })
    return () => {
      active = false
    }
  }, [token, onSignOut, version])

  const codes = (Object.keys(REASON_LABEL) as ReviewReasonCode[]).filter((code) => reports?.some((r) => has(r, code)))
  // Süzülen nedenin son ihbarı da sonuçlandıysa liste boş kalmaz, tümü gösterilir
  const filter = reason && codes.includes(reason) ? reason : null
  const shown = (reports ?? []).filter((r) => !filter || has(r, filter))
  const selected = reports?.find((r) => r.id === selectedId) ?? null

  // Her işlem inceleme nedenini değiştirebilir: kuyruk sunucudan tazelenir, nedeni kalmayan ihbar listeden düşer
  function reviewed(next: Notice) {
    setNotice(next)
    setVersion((v) => v + 1)
  }

  async function undoMerge(id: string) {
    try {
      await unlinkReport(token, id)
      setSelectedId(id)
      reviewed({ message: 'Birleştirme geri alındı; ihbar yeniden yönlendirildi.' })
    } catch (err) {
      setNotice({ message: decisionError(err) })
    }
  }

  return (
    <>
      <section className="org-card" aria-labelledby="review-title">
        <h2 id="review-title">İnceleme bekleyen ihbarlar</h2>
        {error && <p className="org-form-error" role="alert">{error}</p>}
        {!reports && !error && <p className="org-note">Yükleniyor…</p>}
        {reports?.length === 0 && <p className="org-note">İnceleme bekleyen ihbar yok.</p>}

        {reports && codes.length > 0 && (
          <div className="review-filters" role="group" aria-label="İnceleme nedeni">
            <button type="button" aria-pressed={!filter} onClick={() => setReason(null)}>Tümü ({reports.length})</button>
            {codes.map((code) => (
              <button key={code} type="button" aria-pressed={filter === code} onClick={() => setReason(code)}>
                {REASON_LABEL[code]} ({reports.filter((r) => has(r, code)).length})
              </button>
            ))}
          </div>
        )}

        <ul className="pool-list">
          {shown.map((r) => (
            <li key={r.id}>
              <button
                type="button"
                className="pool-item"
                aria-current={r.id === selectedId ? 'true' : undefined}
                onClick={() => setSelectedId(r.id)}
              >
                <span className="pool-item-head">
                  <PriorityBadge report={r} />
                  <span className="pool-item-title">{r.title}</span>
                </span>
                <span className="pool-item-meta">
                  {r.categoryName} · {r.district ? `${r.district}, ` : ''}{r.city} · {relativeTime(r.createdAt)}
                </span>
                <Reasons report={r} />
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
          onChange={() => reviewed({ message: 'Kararınız kaydedildi.' })}
          onReviewed={(message) => reviewed({ message })}
          onClose={() => setSelectedId(null)}
        >
          <ReviewSummary
            report={selected}
            token={token}
            onRerouted={(message) => reviewed({ message })}
            onMerged={(rootId, count) => {
              setSelectedId(rootId)
              reviewed({ message: `İhbarlar birleştirildi; bu sorunu artık ${count} ihbar bildiriyor.`, undo: () => undoMerge(selected.id) })
            }}
          />
        </ReportDetail>
      )}

      {notice && <ReviewToast message={notice.message} onUndo={notice.undo} onClose={() => setNotice(null)} />}
    </>
  )
}

function Reasons({ report: r }: { report: ReviewReport }) {
  return (
    <span className="review-reasons">
      {r.reasons.map((x) => (
        <span key={x.code} className={`review-reason review-reason-${x.code}`}>{x.label}</span>
      ))}
    </span>
  )
}

/** Neden incelemede, kurumların kararları, yeniden yönlendirme ve birleştirme önerileri. */
function ReviewSummary({
  report: r,
  token,
  onRerouted,
  onMerged,
}: {
  report: ReviewReport
  token: string
  onRerouted: (message: string) => void
  onMerged: (rootId: string, count: number) => void
}) {
  const { busy, error, run } = useAction()

  const merge = (target: PossibleDuplicate) =>
    run(async () => {
      const group = await mergeReport(token, r.id, target.id)
      onMerged(group.rootReportId, group.reportCount)
    })

  return (
    <div className="review-summary">
      <h3>Neden incelemede?</h3>
      <Reasons report={r} />
      {error && <p className="org-form-error" role="alert">{error}</p>}

      {r.routing && r.routing.organizations.length > 0 && (
        <ul className="review-orgs" aria-label="Kurumların kararları">
          {r.routing.organizations.map((o) => (
            <li key={o.name}>
              <span>{o.name} · {o.departmentName}</span>
              <strong>{CANDIDATE_LABEL[o.status]}</strong>
            </li>
          ))}
        </ul>
      )}

      {has(r, 'AllRejected') && (
        <p className="org-note">Kategori yanlışsa aşağıdan düzeltin; ihbar yeni sorumlu kurumlara yönlendirilir.</p>
      )}
      {has(r, 'Unrouted') && (
        <div>
          <p className="org-note">Sorumlu birim sonradan eklendiyse yeniden deneyin; kategori yanlışsa aşağıdan düzeltin.</p>
          <button
            type="button"
            className="org-secondary"
            disabled={busy}
            onClick={() => run(async () => onRerouted(routingResult(await rerouteReport(token, r.id))))}
          >
            Yeniden yönlendir
          </button>
        </div>
      )}

      {r.possibleDuplicates.length > 0 && (
        <div className="pool-similar">
          <h3>Aynı sorun olabilir</h3>
          <p className="org-note">Aynı sorunsa birleştirin: bu ihbar seçtiğiniz ihbara bağlanır, kurumlar tek kayıt görür.</p>
          <ul>
            {r.possibleDuplicates.map((d) => (
              <li key={d.id}>
                <span className="pool-similar-title">{d.title || r.categoryName}</span>
                <span className="pool-similar-meta">{d.distanceMeters} m uzakta · {relativeTime(d.createdAt)}</span>
                <button type="button" className="org-secondary review-merge" disabled={busy} onClick={() => merge(d)}>
                  Birleştir
                </button>
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  )
}
