import { useState } from 'react'
import { useLive } from '../../core/api/useLive'
import { setUrlParam, useUrlParam } from '../../core/urlParams'
import LoadError from '../../shared/components/LoadError'
import { decisionError, relativeTime } from './pool'
import ReportDetail from './ReportDetail'
import ReportItem from './ReportItem'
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
import { inUnit } from './units'
import { useAction } from './useAction'
import './ReviewPage.css'

type Notice = { message: string; undo?: () => void }

const has = (r: ReviewReport, code: ReviewReasonCode) => r.reasons.some((x) => x.code === code)

/**
 * Manuel inceleme: sistemin tek başına sonuçlandıramadığı ihbarlar, nedenleri ve yapılabilecek işlemler.
 * [unit] verilirse birim hesabıdır, kendi ihbarlarını inceler. Verilmezse kurum hesabıdır: bütün kuyruğu görür,
 * yönlendirilemeyen ya da reddedilen ihbarı bir birime atar.
 */
export default function ReviewPage({ token, unit, onSignOut }: { token: string; unit?: string; onSignOut?: () => void }) {
  const { data: queue, error, refetch } = useLive(['review'], () => fetchReviewQueue(token), onSignOut)
  const reports = unit ? queue?.filter((r) => inUnit(r, unit)) : queue
  const reason = useUrlParam('neden')
  const selectedId = useUrlParam('ihbar')
  const [notice, setNotice] = useState<Notice | null>(null)

  const codes = (Object.keys(REASON_LABEL) as ReviewReasonCode[]).filter((code) => reports?.some((r) => has(r, code)))
  // Süzülen nedenin son ihbarı da sonuçlandıysa liste boş kalmaz, tümü gösterilir
  const filter = codes.find((code) => code === reason) ?? null
  const shown = (reports ?? []).filter((r) => !filter || has(r, filter))
  const selected = reports?.find((r) => r.id === selectedId) ?? null

  // Her işlem inceleme nedenini değiştirebilir: kuyruk sunucudan tazelenir, nedeni kalmayan ihbar listeden düşer
  function reviewed(next: Notice) {
    setNotice(next)
    void refetch()
  }

  async function undoMerge(id: string) {
    try {
      await unlinkReport(token, id)
      setUrlParam('ihbar', id)
      reviewed({ message: 'Birleştirme geri alındı; ihbar yeniden yönlendirildi.' })
    } catch (err) {
      setNotice({ message: decisionError(err) })
    }
  }

  return (
    <>
      <section className="org-card pool-bar" aria-label="Filtreler">
        {error && <LoadError message={decisionError(error)} onRetry={refetch} />}
        {!reports && !error && <p className="org-note">Yükleniyor…</p>}
        {reports?.length === 0 && <p className="org-note">İnceleme bekleyen ihbar yok.</p>}

        {reports && codes.length > 0 && (
          <div className="review-filters" role="group" aria-label="İnceleme nedeni">
            <button type="button" aria-pressed={!filter} onClick={() => setUrlParam('neden', '')}>Tümü ({reports.length})</button>
            {codes.map((code) => (
              <button key={code} type="button" aria-pressed={filter === code} onClick={() => setUrlParam('neden', code)}>
                {REASON_LABEL[code]} ({reports.filter((r) => has(r, code)).length})
              </button>
            ))}
          </div>
        )}
      </section>

      {reports && reports.length > 0 && (
        <div className={selected ? 'pool-split pool-split-open' : 'pool-split'}>
          <ul className="pool-list">
            {shown.map((r) => (
              <ReportItem key={r.id} report={r} token={token} selected={r.id === selectedId} onOpen={() => setUrlParam('ihbar', r.id)}>
                <Reasons report={r} />
              </ReportItem>
            ))}
          </ul>
          {selected ? (
            <ReportDetail
              key={selected.id}
              report={selected}
              token={token}
              oversight={!unit}
              onChange={() => reviewed({ message: 'Kararınız kaydedildi.' })}
              onReviewed={(message) => reviewed({ message })}
              onClose={() => setUrlParam('ihbar', '')}
            >
              <ReviewSummary
                report={selected}
                token={token}
                oversight={!unit}
                onRerouted={(message) => reviewed({ message })}
                onMerged={(rootId, count) => {
                  setUrlParam('ihbar', rootId)
                  reviewed({ message: `İhbarlar birleştirildi; bu sorunu artık ${count} ihbar bildiriyor.`, undo: () => undoMerge(selected.id) })
                }}
              />
            </ReportDetail>
          ) : (
            <p className="pool-none">Ayrıntısını görmek için listeden bir ihbar seçin.</p>
          )}
        </div>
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
  oversight,
  onRerouted,
  onMerged,
}: {
  report: ReviewReport
  token: string
  oversight: boolean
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
        <p className="org-note">
          {oversight ? 'İhbarı uygun bir birime atayın. Kategorisi yanlışsa o birim düzeltir.' : 'Kurum hesabı bu ihbarı başka bir birime atayabilir.'}
        </p>
      )}
      {oversight && has(r, 'Unrouted') && (
        <div>
          <p className="org-note">Sorumlu birim sonradan eklendiyse yeniden yönlendirin ya da ihbarı bir biriminize atayın.</p>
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
          <p className="org-note">
            {oversight
              ? 'Birleştirmeye ihbarın birimi karar verir.'
              : 'Aynı sorunsa birleştirin: bu ihbar seçtiğiniz ihbara bağlanır, kurumlar tek kayıt görür. Hiçbir ihbar silinmez, birleştirme geri alınabilir.'}
          </p>
          <ul>
            {r.possibleDuplicates.map((d) => (
              <li key={d.id}>
                <span className="pool-similar-title">{d.title || r.categoryName}</span>
                <span className="pool-similar-meta">{d.distanceMeters} m uzakta · {relativeTime(d.createdAt)}</span>
                {!oversight && (
                  <button type="button" className="org-secondary review-merge" disabled={busy} onClick={() => merge(d)}>
                    Birleştir
                  </button>
                )}
              </li>
            ))}
          </ul>
        </div>
      )}
    </div>
  )
}
