import { INSTITUTION_API, request } from '../../core/api/http'
import { useLive } from '../../core/api/useLive'
import { openTab, openUnit, useUrlParam } from '../../core/urlParams'
import AdminLayout from '../../shared/components/AdminLayout'
import LoadError from '../../shared/components/LoadError'
import { fetchOwnDepartmentName } from './departments'
import DepartmentsSection from './DepartmentsSection'
import PoolPage from './PoolPage'
import ReviewPage from './ReviewPage'
import StaffSection from './StaffSection'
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

/** Kurum hesabı: birimleri izler ve ihbarı birime dağıtır; ihbar üzerindeki işlemler birimdedir. */
const ORG_TABS: Tab[] = [
  { id: 'summary', label: 'Özet' },
  { id: 'pool', label: 'İhbar havuzu' },
  { id: 'review', label: 'İnceleme' },
  { id: 'orders', label: 'İş emirleri' },
  { id: 'org', label: 'Kurumum' },
]

/** Kurum hesabının açtığı birim sayfası; yalnızca izlenir. */
const WATCH_TABS: Tab[] = [
  { id: 'summary', label: 'Özet' },
  { id: 'pool', label: 'İhbarlar' },
]

const DEPARTMENT_TABS: Tab[] = [
  ...WATCH_TABS,
  { id: 'review', label: 'İnceleme' },
  { id: 'orders', label: 'İş emirleri' },
]

const initials = (name: string) => name.split(' ').slice(0, 2).map((w) => w[0]).join('')

/**
 * Kurum paneli. [department] ise birim hesabıdır: kendi ihbarları üzerinde işlem yapar. Değilse kurum hesabıdır:
 * dağıtır ve izler, adreste ?birim= varsa o birimin sayfasını açar.
 */
export default function KurumPage({ token, department = false, onSignOut }: { token: string; department?: boolean; onSignOut: () => void }) {
  const param = useUrlParam('sekme')
  const watched = useUrlParam('birim')
  const { data: org, error, refetch } = useLive(
    ['org'],
    async () => {
      const [organization, ownUnit] = await Promise.all([
        request<Organization>(`${INSTITUTION_API}/Organizations/me`, {}, token),
        department ? fetchOwnDepartmentName(token) : '',
      ])
      return { ...organization, ownUnit }
    },
    onSignOut,
  )
  const unit = department ? (org?.ownUnit ?? '') : watched
  const tabs = department ? DEPARTMENT_TABS : unit ? WATCH_TABS : ORG_TABS
  const tab = tabs.find((t) => t.id === param)?.id ?? 'summary'
  // Birim hesabında sayfalar birimin adı bilinmeden açılmaz
  const ready = !department || !!unit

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
      {!ready && (error ? <LoadError message={error.message} onRetry={refetch} /> : <p className="org-note">Yükleniyor…</p>)}
      {!department && unit && (
        <div className="kurum-unit">
          <p><strong>{unit}</strong> biriminin sayfasını izliyorsunuz.</p>
          <button type="button" className="org-secondary" onClick={() => openUnit('')}>Kurum görünümüne dön</button>
        </div>
      )}
      {ready && tab === 'summary' && <SummaryPage key={unit} token={token} unit={unit} oversight={!department} onSignOut={onSignOut} />}
      {ready && tab === 'pool' && <PoolPage key={unit} token={token} unit={unit} oversight={!department} onSignOut={onSignOut} />}
      {ready && tab === 'review' && <ReviewPage key={unit} token={token} unit={unit} onSignOut={onSignOut} />}
      {ready && tab === 'orders' && <WorkOrdersPage token={token} canEdit={department} onSignOut={onSignOut} />}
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
      {tab === 'org' && <StaffSection token={token} onSignOut={onSignOut} />}
    </AdminLayout>
  )
}
