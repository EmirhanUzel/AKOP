import { useMemo } from 'react'
import { useLive } from '../../core/api/useLive'
import { openTab } from '../../core/urlParams'
import LoadError from '../../shared/components/LoadError'
import { fetchPool, relativeTime, type PoolReport } from './pool'
import ReportItem from './ReportItem'
import SummaryMap from './SummaryMap'
import { awaitsDecision, inUnit } from './units'
import UnitsSection from './UnitsSection'
import './PoolPage.css'
import './SummaryPage.css'

type Tile = {
  id: string
  label: string
  /** 24×24 çizgi yolu. */
  icon: string
  filter: Record<string, string>
  match: (r: PoolReport) => boolean
  /** Sayının altındaki açıklama; [list] kutunun ihbarlarıdır. */
  hint: (list: PoolReport[], unit?: string) => string
}

const oldest = (list: PoolReport[]) => list.reduce((a, b) => (a.createdAt < b.createdAt ? a : b)).createdAt

/** Her kutu havuzu kendi süzgeciyle açar; sayı o listedeki ihbar sayısıdır. */
const TILES: Tile[] = [
  {
    id: 'critical',
    label: 'Acil',
    icon: 'M12 9v4M12 17h.01M10.3 4 2.5 18a2 2 0 0 0 1.7 3h15.6a2 2 0 0 0 1.7-3L13.7 4a2 2 0 0 0-3.4 0Z',
    filter: { oncelik: 'Critical' },
    match: (r) => r.priority.level === 'Critical',
    hint: (list, unit) => (unit ? `${list.filter(awaitsDecision).length} tanesi karar bekliyor` : `${list.filter((r) => r.relevant).length} tanesi kurumunuza yönlendirildi`),
  },
  {
    id: 'pending',
    label: 'Onay bekleyen',
    icon: 'M12 7v5l3 2M21 12a9 9 0 1 1-18 0 9 9 0 0 1 18 0Z',
    filter: { durum: 'Pending' },
    match: (r) => r.status === 'Pending',
    hint: (list) => (list.length ? `En eskisi ${relativeTime(oldest(list)).toLocaleLowerCase('tr')}` : 'Bekleyen yok'),
  },
  {
    id: 'progress',
    label: 'Devam eden',
    icon: 'M20 11a8 8 0 0 0-14.9-3M4 4v4h4M4 13a8 8 0 0 0 14.9 3M20 20v-4h-4',
    filter: { durum: 'InProgress' },
    match: (r) => r.status === 'InProgress',
    hint: (list, unit) => `${list.filter((r) => r.candidate?.status === 'Accepted').length} tanesini ${unit ? 'birim' : 'kurumunuz'} üstlendi`,
  },
  {
    id: 'relevant',
    label: 'Kurumunuza yönlendirilen',
    icon: 'M4 21V4h10v17M14 9h6v12M2 21h20M8 8h2M8 12h2M8 16h2',
    filter: { ilgili: '1' },
    match: (r) => r.relevant,
    hint: (list) => `${list.filter(awaitsDecision).length} tanesi birim kararı bekliyor`,
  },
]

/** Karar bekleyenlerden özette görünenler; gerisi havuzda. */
const DECISION_LIMIT = 5

function countByCategory(reports: PoolReport[]) {
  const counts = new Map<string, { code: string; name: string; count: number }>()
  for (const r of reports) {
    const row = counts.get(r.categoryCode) ?? { code: r.categoryCode, name: r.categoryName, count: 0 }
    row.count++
    counts.set(r.categoryCode, row)
  }
  return [...counts.values()].sort((a, b) => b.count - a.count)
}

type Props = { token: string; unit?: string; oversight?: boolean; onSignOut?: () => void }

/**
 * İlk ekran: ihbar sayıları, haritası ve kategori dağılımı. [unit] verilirse o birimin ihbarları ve karar bekleyenleri;
 * verilmezse kurumun bütün havuzu ve birimlerin durumu. [oversight] kurum hesabıdır, karar vermez.
 */
export default function SummaryPage({ token, unit, oversight = !unit, onSignOut }: Props) {
  const { data: pool, error, refetch } = useLive(['pool'], () => fetchPool(token), onSignOut)
  const reports = useMemo(() => (unit ? pool?.filter((r) => inUnit(r, unit)) : pool), [pool, unit])
  const categories = countByCategory(reports ?? [])
  // Havuz öncelik sırasında gelir, en önemlisi başta kalır
  const decisions = (reports ?? []).filter(awaitsDecision)

  return (
    <>
      {error && <LoadError message="İhbarlar yüklenemedi." onRetry={refetch} />}
      {!reports && !error && <p className="org-note">Yükleniyor…</p>}
      {reports?.length === 0 && <p className="org-note">{unit ? 'Bu birime henüz ihbar yönlendirilmedi.' : 'Şehrinizde henüz ihbar yok.'}</p>}

      {reports && reports.length > 0 && (
        <>
          <p className="org-note">{unit ? `Birimde ${reports.length} ihbar var.` : `${reports[0].city} genelinde ${reports.length} ihbar var.`}</p>

          <div className="summary-tiles">
            {TILES.filter((t) => !unit || t.id !== 'relevant').map((t) => {
              const list = reports.filter(t.match)
              return (
                <button key={t.id} type="button" className={`summary-tile-${t.id}`} onClick={() => openTab('pool', t.filter)}>
                  <svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.8" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                    <path d={t.icon} />
                  </svg>
                  <span>{t.label}</span>
                  <strong>{list.length}</strong>
                  <small>{t.hint(list, unit)}</small>
                </button>
              )
            })}
          </div>

          {!unit && <UnitsSection reports={reports} token={token} />}

          <div className={unit ? 'summary-grid' : 'summary-grid summary-grid-org'}>
            <SummaryMap reports={reports} token={token} />

            {unit && <section className="org-card summary-decisions" aria-labelledby="summary-decision-title">
              <div className="summary-head">
                <h2 id="summary-decision-title">{oversight ? 'Karar bekleyenler' : 'Kararınızı bekleyenler'}</h2>
                {decisions.length > DECISION_LIMIT && (
                  <button type="button" className="org-secondary" onClick={() => openTab('pool', { durum: 'Pending' })}>
                    Tümünü gör
                  </button>
                )}
              </div>
              {decisions.length === 0 ? (
                <p className="org-note">Karar bekleyen ihbar yok.</p>
              ) : (
                <ul className="pool-list">
                  {decisions.slice(0, DECISION_LIMIT).map((r) => (
                    <ReportItem key={r.id} report={r} token={token} selected={false} onOpen={() => openTab('pool', { ihbar: r.id })}>
                      {r.awaitingInfo && <span className="pool-awaiting">Ek bilgi bekleniyor</span>}
                    </ReportItem>
                  ))}
                </ul>
              )}
            </section>}

            <section className="org-card" aria-labelledby="summary-category-title">
              <h2 id="summary-category-title">Kategoriler</h2>
              <ul className="summary-categories">
                {categories.map((c) => (
                  <li key={c.code}>
                    {/* Kategorisiz ihbarların havuzda süzgeci yok */}
                    <button type="button" disabled={!c.code} onClick={() => openTab('pool', { kategori: c.code })}>
                      <span>{c.name}</span>
                      <strong>{c.count}</strong>
                      <span className="summary-bar" aria-hidden="true">
                        <span style={{ width: `${(c.count / categories[0].count) * 100}%` }} />
                      </span>
                    </button>
                  </li>
                ))}
              </ul>
            </section>
          </div>
        </>
      )}
    </>
  )
}
