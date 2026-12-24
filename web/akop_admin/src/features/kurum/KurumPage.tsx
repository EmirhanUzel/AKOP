import { INSTITUTION_API, request } from '../../core/api/http'
import { useLive } from '../../core/api/useLive'
import { openTab, useUrlParam } from '../../core/urlParams'
import AdminLayout from '../../shared/components/AdminLayout'
import LoadError from '../../shared/components/LoadError'
import DepartmentsSection from './DepartmentsSection'
import PoolPage from './PoolPage'
import ReviewPage from './ReviewPage'
import SummaryPage from './SummaryPage'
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

type KurumTab = 'summary' | 'pool' | 'review' | 'org'

const TABS: { id: KurumTab; label: string }[] = [
  { id: 'summary', label: 'Özet' },
  { id: 'pool', label: 'İhbar havuzu' },
  { id: 'review', label: 'İnceleme' },
  { id: 'org', label: 'Kurumum' },
]

const initials = (name: string) => name.split(' ').slice(0, 2).map((w) => w[0]).join('')

/** Kurum paneli: özet, ihbar havuzu, manuel inceleme ve kurum bilgileri (GET /api/Organizations/me). */
export default function KurumPage({ token, onSignOut }: { token: string; onSignOut: () => void }) {
  const param = useUrlParam('sekme')
  const tab = TABS.find((t) => t.id === param)?.id ?? 'summary'
  const { data: org, error, refetch } = useLive(
    ['org'],
    () => request<Organization>(`${INSTITUTION_API}/Organizations/me`, {}, token),
    onSignOut,
  )

  return (
    <AdminLayout
      pages={TABS}
      page={tab}
      onNavigate={(t) => openTab(t)}
      onSignOut={onSignOut}
      wide={tab !== 'org'}
      title={tab === 'review' ? 'İnceleme bekleyen ihbarlar' : TABS.find((t) => t.id === tab)!.label}
      org={org?.name}
    >
      {tab === 'summary' && <SummaryPage token={token} onSignOut={onSignOut} />}
      {tab === 'pool' && <PoolPage token={token} onSignOut={onSignOut} />}
      {tab === 'review' && <ReviewPage token={token} onSignOut={onSignOut} />}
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
