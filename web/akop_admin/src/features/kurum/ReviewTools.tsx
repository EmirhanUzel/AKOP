import { useState } from 'react'
import { useLive } from '../../core/api/useLive'
import LoadError from '../../shared/components/LoadError'
import AuthPhoto from './AuthPhoto'
import type { Department } from './departments'
import { relativeTime, type Category, type PoolReport } from './pool'
import {
  assignReport,
  changeCategory,
  changeDepartment,
  fetchReviewTools,
  QUESTION_MAX_LENGTH,
  QUESTION_MIN_LENGTH,
  requestInfo,
  routingResult,
  type InfoRequest,
} from './review'
import { useAction } from './useAction'
import './ReviewPage.css'

type Props = { report: PoolReport; token: string; oversight?: boolean; onReviewed: (message: string) => void }

/** İhbar ayrıntısındaki inceleme işlemleri. Birim ek bilgi ister ve kategoriyi düzeltir; kurum hesabı ([oversight]) ihbarı birime dağıtır. */
export default function ReviewTools({ report: r, token, oversight = false, onReviewed }: Props) {
  const { data, error, refetch, setData } = useLive(['review-tools', r.id], () => fetchReviewTools(token, r.id))

  if (!data) return error && <LoadError message="İnceleme işlemleri yüklenemedi." onRetry={refetch} />

  const { infoRequests, categories, departments } = data
  const open = r.status !== 'Resolved'
  if (!open && infoRequests.length === 0) return null

  const awaiting = infoRequests.some((i) => i.status === 'Open')
  const ownCandidate = r.candidate && (r.candidate.status === 'Proposed' || r.candidate.status === 'Accepted') ? r.candidate : null

  if (oversight) {
    // Başka kurum üstlendiyse (Closed) ihbar artık dağıtılamaz
    const assignable = !ownCandidate && r.status === 'Pending' && r.candidate?.status !== 'Closed'
    const choices = departments.filter((d) => d.name !== ownCandidate?.departmentName)
    return (
      <div className="review-tools review-route">
        {open && (ownCandidate || assignable) && choices.length > 0 && (
          <>
            <h3>{ownCandidate ? 'Birime yönlendir' : 'Birime ata'}</h3>
            <DepartmentForm
              key={ownCandidate?.departmentName}
              current={ownCandidate?.departmentName}
              departments={choices}
              onSave={async (department) => {
                if (ownCandidate) await changeDepartment(token, ownCandidate.id, department.id)
                else await assignReport(token, r.id, department.id)
                onReviewed(`İhbar ${department.name} birimine ${ownCandidate ? 'aktarıldı' : 'atandı'}.`)
              }}
            />
          </>
        )}
        {infoRequests.length > 0 && <InfoHistory items={infoRequests} token={token} />}
      </div>
    )
  }

  return (
    <div className="review-tools">
      {infoRequests.length > 0 && <InfoHistory items={infoRequests} token={token} />}

      {/* Reddeden birim ihbar üzerinde artık işlem yapamaz */}
      {open && ownCandidate && (
        <>
          <h3>İnceleme işlemleri</h3>
          {!awaiting && (
            <details>
              <summary>Vatandaştan ek bilgi iste</summary>
              <InfoForm
                onSend={async (question) => {
                  const created = await requestInfo(token, r.id, question)
                  await setData((d) => ({ ...d, infoRequests: [...d.infoRequests, created] }))
                  onReviewed('Ek bilgi talebi vatandaşa iletildi.')
                }}
              />
            </details>
          )}
          {r.status === 'Pending' && (
            <details>
              <summary>Kategoriyi değiştir</summary>
              <CategoryForm
                key={`${r.categoryCode}/${r.subcategoryCode}`}
                report={r}
                categories={categories}
                onSave={async (category, subcategoryCode) => {
                  const { routing } = await changeCategory(token, r.id, category.code, subcategoryCode)
                  onReviewed(`Kategori "${category.name}" olarak kaydedildi. ${routingResult(routing)}`)
                }}
              />
            </details>
          )}
        </>
      )}
    </div>
  )
}

function InfoHistory({ items, token }: { items: InfoRequest[]; token: string }) {
  return (
    <section aria-labelledby="info-title">
      <h3 id="info-title">Ek bilgi talepleri</h3>
      <ul className="review-info">
        {items.map((i) => (
          <li key={i.id}>
            <p><strong>{i.organizationName}:</strong> {i.question}</p>
            {i.answer === null ? (
              <p className="review-info-open">Vatandaşın yanıtı bekleniyor · {relativeTime(i.createdAt)}</p>
            ) : (
              <p><strong>Vatandaş:</strong> {i.answer}</p>
            )}
            {i.answerImageUrls.length > 0 && (
              <div className="pool-photos" aria-label="Yanıt fotoğrafları" tabIndex={0}>
                {i.answerImageUrls.map((url, n) => (
                  <AuthPhoto key={url} path={url} token={token} alt={`Yanıt fotoğrafı ${n + 1}`} />
                ))}
              </div>
            )}
          </li>
        ))}
      </ul>
    </section>
  )
}

function InfoForm({ onSend }: { onSend: (question: string) => Promise<void> }) {
  const [question, setQuestion] = useState('')
  const { busy, error, run } = useAction()

  return (
    <div className="org-field">
      {error && <p className="org-form-error" role="alert">{error}</p>}
      <label htmlFor="info-question">Soru</label>
      <textarea
        id="info-question"
        placeholder="Örn. Çukurun yakından bir fotoğrafını ekler misiniz?"
        maxLength={QUESTION_MAX_LENGTH}
        value={question}
        onChange={(e) => setQuestion(e.target.value)}
        aria-describedby="info-hint"
      />
      <span id="info-hint" className="org-note">En az {QUESTION_MIN_LENGTH} karakter. Vatandaş soruyu olduğu gibi görür.</span>
      <button
        type="button"
        className="org-primary"
        disabled={busy || question.trim().length < QUESTION_MIN_LENGTH}
        onClick={() => run(() => onSend(question.trim()))}
      >
        {busy ? 'Gönderiliyor…' : 'Talebi gönder'}
      </button>
    </div>
  )
}

function CategoryForm({
  report: r,
  categories,
  onSave,
}: {
  report: PoolReport
  categories: Category[]
  onSave: (category: Category, subcategoryCode: string | null) => Promise<void>
}) {
  const [code, setCode] = useState(r.categoryCode)
  const [sub, setSub] = useState(r.subcategoryCode ?? '')
  const { busy, error, run } = useAction()
  const category = categories.find((c) => c.code === code)
  const unchanged = code === r.categoryCode && sub === (r.subcategoryCode ?? '')

  return (
    <div className="org-form">
      {error && <p className="org-form-error" role="alert">{error}</p>}
      <div className="org-field">
        <label htmlFor="review-category">Yeni kategori</label>
        <select
          id="review-category"
          value={code}
          onChange={(e) => {
            setCode(e.target.value)
            setSub('')
          }}
        >
          {!category && <option value={code}>Kategori seçin</option>}
          {categories.map((c) => (
            <option key={c.code} value={c.code}>{c.name}</option>
          ))}
        </select>
      </div>
      <div className="org-field review-half">
        <label htmlFor="review-subcategory">Alt kategori</label>
        <select id="review-subcategory" value={sub} onChange={(e) => setSub(e.target.value)}>
          <option value="">Belirtilmedi</option>
          {category?.subcategories?.map((s) => (
            <option key={s.code} value={s.code}>{s.name}</option>
          ))}
        </select>
      </div>
      <p className="org-note review-wide">
        İhbar yeni kategoriden sorumlu kurumlara yeniden yönlendirilir. Bağlı benzer ihbarların kategorisi de değişir.
      </p>
      <button
        type="button"
        className="org-primary"
        disabled={busy || unchanged || !category}
        onClick={() => run(() => onSave(category!, sub || null))}
      >
        {busy ? 'Kaydediliyor…' : 'Kategoriyi kaydet'}
      </button>
    </div>
  )
}

function DepartmentForm({
  current,
  departments,
  onSave,
}: {
  /** İhbarın şu anki birimi; hiçbir birimde değilse yok. */
  current?: string
  departments: Department[]
  onSave: (department: Department) => Promise<void>
}) {
  const [id, setId] = useState('')
  const { busy, error, run } = useAction()
  const department = departments.find((d) => d.id === id)

  return (
    <div className="org-field">
      {error && <p className="org-form-error" role="alert">{error}</p>}
      <label htmlFor="review-department">Yeni birim</label>
      <select id="review-department" value={id} onChange={(e) => setId(e.target.value)}>
        <option value="">Birim seçin</option>
        {departments.map((d) => (
          <option key={d.id} value={d.id}>{d.name}</option>
        ))}
      </select>
      <span className="org-note">{current ? `Şu anki birim: ${current}` : 'Bu ihbar şu an hiçbir biriminizde değil.'}</span>
      <button type="button" className="org-primary" disabled={busy || !department} onClick={() => run(() => onSave(department!))}>
        {busy ? 'Kaydediliyor…' : current ? 'Yönlendir' : 'Ata'}
      </button>
    </div>
  )
}
