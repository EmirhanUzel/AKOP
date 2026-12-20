import { useEffect, useState } from 'react'
import AuthPhoto from './AuthPhoto'
import type { Department } from './departments'
import { relativeTime, type Candidate, type Category, type PoolReport } from './pool'
import {
  changeCategory,
  changeDepartment,
  fetchReviewTools,
  QUESTION_MAX_LENGTH,
  QUESTION_MIN_LENGTH,
  requestInfo,
  routingResult,
  type InfoRequest,
  type ReviewToolsData,
} from './review'
import { useAction } from './useAction'
import './ReviewPage.css'

type Props = { report: PoolReport; token: string; onReviewed: (message: string) => void }

/** İhbar ayrıntısındaki inceleme işlemleri: ek bilgi talebi, kategori ve birim değiştirme. */
export default function ReviewTools({ report: r, token, onReviewed }: Props) {
  const [data, setData] = useState<ReviewToolsData | null>(null)
  const [failed, setFailed] = useState(false)

  useEffect(() => {
    let active = true
    fetchReviewTools(token, r.id)
      .then((d) => active && setData(d))
      .catch(() => active && setFailed(true))
    return () => {
      active = false
    }
  }, [token, r.id])

  if (failed) return <p className="org-note review-tools">İnceleme işlemleri yüklenemedi.</p>
  if (!data) return null

  const { infoRequests, categories, departments } = data
  const open = r.status !== 'Resolved'
  if (!open && infoRequests.length === 0) return null

  const awaiting = infoRequests.some((i) => i.status === 'Open')
  const ownCandidate = r.candidate && (r.candidate.status === 'Proposed' || r.candidate.status === 'Accepted') ? r.candidate : null

  return (
    <div className="review-tools">
      {infoRequests.length > 0 && <InfoHistory items={infoRequests} token={token} />}

      {open && (
        <>
          <h3>İnceleme işlemleri</h3>
          {!awaiting && (
            <details>
              <summary>Vatandaştan ek bilgi iste</summary>
              <InfoForm
                onSend={async (question) => {
                  const created = await requestInfo(token, r.id, question)
                  setData({ ...data, infoRequests: [...infoRequests, created] })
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
          {ownCandidate && departments.some((d) => d.name !== ownCandidate.departmentName) && (
            <details>
              <summary>Birimi değiştir</summary>
              <DepartmentForm
                key={ownCandidate.departmentName}
                candidate={ownCandidate}
                departments={departments}
                onSave={async (department) => {
                  await changeDepartment(token, ownCandidate.id, department.id)
                  onReviewed(`İhbar ${department.name} birimine aktarıldı.`)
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
  candidate,
  departments,
  onSave,
}: {
  candidate: Candidate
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
        {departments
          .filter((d) => d.name !== candidate.departmentName)
          .map((d) => (
            <option key={d.id} value={d.id}>{d.name}</option>
          ))}
      </select>
      <span className="org-note">Şu anki birim: {candidate.departmentName}</span>
      <button type="button" className="org-primary" disabled={busy || !department} onClick={() => run(() => onSave(department!))}>
        {busy ? 'Kaydediliyor…' : 'Birimi kaydet'}
      </button>
    </div>
  )
}
