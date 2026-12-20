import { useEffect, useState } from 'react'
import { ApiError, INSTITUTION_API, request } from '../../core/api/http'
import AdminLayout from '../../shared/components/AdminLayout'
import DepartmentsSection from './DepartmentsSection'
import PoolPage from './PoolPage'
import ReviewPage from './ReviewPage'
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

type KurumTab = 'pool' | 'review' | 'org'

const TABS: { id: KurumTab; label: string }[] = [
  { id: 'pool', label: 'İhbar havuzu' },
  { id: 'review', label: 'İnceleme' },
  { id: 'org', label: 'Kurumum' },
]

/** Kurum paneli: ihbar havuzu, manuel inceleme ve kurum bilgileri (GET /api/Organizations/me). */
export default function KurumPage({ token, onSignOut }: { token: string; onSignOut: () => void }) {
  const [org, setOrg] = useState<Organization | null>(null)
  const [error, setError] = useState('')
  const [tab, setTab] = useState<KurumTab>('pool')

  useEffect(() => {
    let active = true
    request<Organization>(`${INSTITUTION_API}/Organizations/me`, {}, token)
      .then((o) => active && setOrg(o))
      .catch((err) => {
        if (!active) return
        if (err instanceof ApiError && err.status === 401) onSignOut()
        setError(err instanceof Error ? err.message : 'Bir hata oluştu.')
      })
    return () => {
      active = false
    }
  }, [token, onSignOut])

  return (
    <AdminLayout
      pages={TABS}
      page={tab}
      onNavigate={setTab}
      onSignOut={onSignOut}
      title={tab === 'org' ? 'Kurumum' : org?.name ?? (tab === 'pool' ? 'İhbar havuzu' : 'İnceleme')}
    >
      {tab === 'pool' && <PoolPage token={token} onSignOut={onSignOut} />}
      {tab === 'review' && <ReviewPage token={token} onSignOut={onSignOut} />}
      {tab === 'org' && <section className="org-card" aria-labelledby="kurum-title">
        <h2 id="kurum-title">Kurum bilgileri</h2>
        {error && <p className="org-form-error" role="alert">{error}</p>}
        {!org && !error && <p className="org-note">Yükleniyor…</p>}
        {org && (
          <dl className="kurum-info">
            <dt>Kurum adı</dt>
            <dd>{org.name}</dd>
            <dt>Tür</dt>
            <dd>{org.organizationTypeName}</dd>
            <dt>Şehir</dt>
            <dd>{org.city}</dd>
            {org.district && (
              <>
                <dt>İlçe</dt>
                <dd>{org.district}</dd>
              </>
            )}
            {org.profileInfo && (
              <>
                <dt>Profil bilgisi</dt>
                <dd>{org.profileInfo}</dd>
              </>
            )}
            <dt>Eklenme tarihi</dt>
            <dd>{new Date(org.createdAt).toLocaleDateString('tr-TR')}</dd>
          </dl>
        )}
      </section>}
      {tab === 'org' && <DepartmentsSection token={token} onSignOut={onSignOut} />}
    </AdminLayout>
  )
}
