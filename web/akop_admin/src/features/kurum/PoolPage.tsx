import { useMemo, useState } from 'react'
import { useLive } from '../../core/api/useLive'
import { setUrlParam, useUrlParam } from '../../core/urlParams'
import LoadError from '../../shared/components/LoadError'
import {
  fetchPool,
  PRIORITY_LABEL,
  relativeTime,
  STATUS_LABEL,
  type PoolReport,
} from './pool'
import ReportDetail, { PriorityBadge } from './ReportDetail'
import ReviewToast from './ReviewToast'
import './PoolPage.css'

/** Adresten gelen değer [labels] anahtarlarından biri değilse süzgeç boş sayılır. */
const oneOf = <K extends string>(labels: Record<K, string>, value: string) => (Object.keys(labels) as K[]).find((k) => k === value) ?? ''

/** Kurumun ihbar havuzu: öncelik sırasında ihbarlar, kuruma yönlendirilenler için bildirim, ayrıntı ve Üstlen/Reddet. */
export default function PoolPage({ token, onSignOut }: { token: string; onSignOut?: () => void }) {
  const { data: reports, error, refetch, setData } = useLive(['pool'], () => fetchPool(token), onSignOut)
  const onlyRelevant = useUrlParam('ilgili') === '1'
  const categoryParam = useUrlParam('kategori')
  const status = oneOf(STATUS_LABEL, useUrlParam('durum'))
  const level = oneOf(PRIORITY_LABEL, useUrlParam('oncelik'))
  const selectedId = useUrlParam('ihbar')
  const [query, setQuery] = useState('')
  const [notice, setNotice] = useState('')
  const [seen, setSeen] = useState<Set<string>>(new Set())

  const categories = useMemo(() => {
    const map = new Map<string, string>()
    for (const r of reports ?? []) map.set(r.categoryCode, r.categoryName)
    return [...map]
  }, [reports])
  // Kategorinin son ihbarı da listeden düştüyse süzgeç kalkar
  const category = categories.some(([code]) => code === categoryParam) ? categoryParam : ''

  const shown = useMemo(() => {
    const q = query.trim().toLocaleLowerCase('tr')
    return (reports ?? [])
      .filter((r) => !onlyRelevant || r.relevant)
      .filter((r) => !category || r.categoryCode === category)
      .filter((r) => !status || r.status === status)
      .filter((r) => !level || r.priority.level === level)
      .filter((r) => !q || `${r.title} ${r.description} ${r.locationText} ${r.district ?? ''}`.toLocaleLowerCase('tr').includes(q))
  }, [reports, onlyRelevant, category, status, level, query])

  const unseen = (reports ?? []).filter((r) => r.relevant && r.status === 'Pending' && r.id !== selectedId && !seen.has(r.id))
  const selected = reports?.find((r) => r.id === selectedId) ?? null

  function open(r: PoolReport) {
    setUrlParam('ihbar', r.id)
    setSeen((s) => new Set(s).add(r.id))
  }

  // Karar hemen listeye yazılır; sunucudaki hâli sonraki yenilemede gelir
  function update(id: string, change: (r: PoolReport) => PoolReport) {
    void setData((list) => list.map((r) => (r.id === id ? change(r) : r)))
  }

  // Kategori ya da birim değişince yönlendirme de değişir; liste sunucudan tazelenir
  function reviewed(message: string) {
    setNotice(message)
    void refetch()
  }

  return (
    <>
      {unseen.length > 0 && (
        <div className="pool-alert" role="status">
          <span className="pool-alert-dot" aria-hidden="true" />
          <p>
            <strong>{unseen.length} yeni ihbar</strong> kurumunuzla ilgili olabilir.
          </p>
          <button type="button" onClick={() => setUrlParam('ilgili', '1')}>Göster</button>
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
          <select aria-label="Kategori" value={category} onChange={(e) => setUrlParam('kategori', e.target.value)}>
            <option value="">Tüm kategoriler</option>
            {categories.map(([code, name]) => (
              <option key={code} value={code}>{name}</option>
            ))}
          </select>
          <select aria-label="Durum" value={status} onChange={(e) => setUrlParam('durum', e.target.value)}>
            <option value="">Tüm durumlar</option>
            {Object.entries(STATUS_LABEL).map(([value, label]) => (
              <option key={value} value={value}>{label}</option>
            ))}
          </select>
          <select aria-label="Öncelik" value={level} onChange={(e) => setUrlParam('oncelik', e.target.value)}>
            <option value="">Tüm öncelikler</option>
            {Object.entries(PRIORITY_LABEL).map(([value, label]) => (
              <option key={value} value={value}>{label}</option>
            ))}
          </select>
          <label className="pool-toggle">
            <input type="checkbox" checked={onlyRelevant} onChange={(e) => setUrlParam('ilgili', e.target.checked ? '1' : '')} />
            Yalnızca kurumumla ilgili olabilecekler
          </label>
        </div>

        {error && <LoadError message="İhbarlar yüklenemedi." onRetry={refetch} />}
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
          onClose={() => setUrlParam('ihbar', '')}
        />
      )}

      {notice && <ReviewToast message={notice} onClose={() => setNotice('')} />}
    </>
  )
}
