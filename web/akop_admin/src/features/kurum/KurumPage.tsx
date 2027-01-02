import { INSTITUTION_API, request } from '../../core/api/http'
import { useLive } from '../../core/api/useLive'
import { openTab, openUnit, useUrlParam } from '../../core/urlParams'
import AdminLayout from '../../shared/components/AdminLayout'
import LoadError from '../../shared/components/LoadError'
import DepartmentsSection from './DepartmentsSection'
import PoolPage from './PoolPage'
import ReviewPage from './ReviewPage'
import SummaryPage from './SummaryPage'
import WorkOrdersPage from '../work_orders/WorkOrdersPage'
import '../organizations/OrganizationsPage.css'
import './KurumPage.css'

type Organization = {
  name: string
  organizationTypeName: string
  city: string
  district: string | null
  profileInfo: string | null
  createdAt: string
}

type KurumTab = 'summary' | 'pool' | 'review' | 'orders' | 'org'

type Tab = { id: KurumTab; label: string }

/** Kurumun genel görünümü: birimleri izler ve ihbarı birime yönlendirir; ihbar üzerindeki işlemler birimdedir. */
const ORG_TABS: Tab[] = [
  { id: 'summary', label: 'Özet' },
  { id: 'pool', label: 'İhbar havuzu' },
  { id: 'orders', label: 'İş emirleri' },
  { id: 'org', label: 'Kurumum' },
]

const UNIT_TABS: Tab[] = [
  { id: 'summary', label: 'Özet' },
  { id: 'pool', label: 'İhbarlar' },
  { id: 'review', label: 'İnceleme' },
]

const initials = (name: string) => name.split(' ').slice(0, 2).map((w) => w[0]).join('')

/**
 * Kurum paneli: kurumun genel görünümü ve adreste ?birim= varsa o birimin sayfası.
 * shortcut: birimlerin kendi hesabı yok, sayfayı kurum hesabı açar; backend birim hesabı verince girişe göre seçilmeli
 */
export default function KurumPage({ token, onSignOut }: { token: string; onSignOut: () => void }) {
  const param = useUrlParam('sekme')
  const unit = useUrlParam('birim')
  const tabs = unit ? UNIT_TABS : ORG_TABS
  const tab = tabs.find((t) => t.id === param)?.id ?? 'summary'
  const { data: org, error, refetch } = useLive(
    ['org'],
    () => request<Organization>(`${INSTITUTION_API}/Organizations/me`, {}, token),
    onSignOut,
  )

  return (
    <AdminLayout
      pages={tabs}
      page={tab}
      onNavigate={(t) => openTab(t)}
      onSignOut={onSignOut}
      wide={tab !== 'org'}
      title={tab === 'review' ? 'İnceleme bekleyen ihbarlar' : tabs.find((t) => t.id === tab)!.label}
      org={unit || org?.name}
    >
      {unit && (
        <div className="kurum-unit">
          <p><strong>{unit}</strong> biriminin sayfasındasınız.</p>
          <button type="button" className="org-secondary" onClick={() => openUnit('')}>Kurum görünümüne dön</button>
        </div>
      )}
      {tab === 'summary' && <SummaryPage key={unit} token={token} unit={unit} onSignOut={onSignOut} />}
      {tab === 'pool' && <PoolPage key={unit} token={token} unit={unit} onSignOut={onSignOut} />}
      {tab === 'review' && <ReviewPage key={unit} token={token} unit={unit} onSignOut={onSignOut} />}
      {tab === 'orders' && <WorkOrdersPage token={token} onSignOut={onSignOut} />}
      {tab === 'org' && (
        <section className="org-card kurum-head" aria-labelledby="kurum-title">
          <span className="kurum-initials" aria-hidden="true">{org ? initials(org.name) : ''}</span>
          <div>
            <h2 id="kurum-title">{org?.name ?? 'Kurum bilgileri'}</h2>
            {error && <LoadError message={error.message} onRetry={refetch} />}
            {!org && !error && <p className="org-note">Yükleniyor…</p>}
            {org && (
              <p className="org-note">
                {org.organizationTypeName} · {org.district ? `${org.district}, ` : ''}{org.city}
              </p>
            )}
            {org?.profileInfo && <p>{org.profileInfo}</p>}
          </div>
          {org && (
            <p className="org-note kurum-date">Eklenme tarihi: {new Date(org.createdAt).toLocaleDateString('tr-TR')}</p>
          )}
        </section>
      )}
      {tab === 'org' && <DepartmentsSection token={token} onSignOut={onSignOut} />}
    </AdminLayout>
  )
}
