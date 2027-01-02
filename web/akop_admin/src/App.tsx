import { useState } from 'react'
import { IDENTITY_API, request } from './core/api/http'
import { queryClient } from './core/api/useLive'
import { clearUrlParams, openTab, useUrlParam } from './core/urlParams'
import KurumPage from './features/kurum/KurumPage'
import LoginPage from './features/auth/LoginPage'
import { LOGIN_COPY, type LoginKind } from './features/auth/loginKinds'
import { loadSession, saveSession, type Session } from './features/auth/session'
import OrganizationsPage from './features/organizations/OrganizationsPage'
import OrganizationTypesPage from './features/organizations/OrganizationTypesPage'
import WorkOrdersPage from './features/work_orders/WorkOrdersPage'
import AdminLayout, { type AdminPage } from './shared/components/AdminLayout'

function App() {
  // shortcut: router kütüphanesi yok, adrese göre iki ayrı arayüz; yeni sayfalar gelirse router eklenir
  const kind: LoginKind = window.location.pathname.startsWith('/admin') ? 'admin' : 'kurum'
  // Başka arayüzün oturumu bu adreste geçerli sayılmaz
  const [session, setSession] = useState<Session | null>(() => {
    const saved = loadSession()
    return saved && LOGIN_COPY[kind].roles.includes(saved.role) ? saved : null
  })
  const page: AdminPage = useUrlParam('sekme') === 'types' ? 'types' : 'organizations'

  function update(next: Session | null) {
    saveSession(next)
    setSession(next)
  }

  function signOut() {
    const refreshToken = loadSession()?.refreshToken
    if (refreshToken) {
      // Sunucuya ulaşılamazsa da yerel çıkış yapılır
      request(`${IDENTITY_API}/Auth/logout`, { method: 'POST', body: JSON.stringify({ refreshToken }) }).catch(() => {})
    }
    update(null)
    // Sonraki kullanıcı öncekinin verisini ve süzgeçlerini görmesin
    queryClient.clear()
    clearUrlParams()
  }

  if (!session) return <LoginPage kind={kind} onLoggedIn={update} />
  if (session.role === 'DepartmentManager') {
    // shortcut: birim hesabı şimdilik yalnızca iş emirlerini görür; ihbar yetkileri backend'de açılınca birim sayfası eklenmeli
    return (
      <AdminLayout pages={[{ id: 'orders', label: 'İş emirleri' }]} page="orders" onNavigate={openTab} onSignOut={signOut} wide title="İş emirleri" org="Birim hesabı">
        <WorkOrdersPage token={session.token} canEdit onSignOut={signOut} />
      </AdminLayout>
    )
  }
  if (kind === 'kurum') return <KurumPage token={session.token} onSignOut={signOut} />

  return (
    <AdminLayout
      page={page}
      onNavigate={openTab}
      onSignOut={signOut}
      title={page === 'organizations' ? 'Kurumlar' : 'Kurum türleri'}
    >
      {page === 'organizations' ? (
        <OrganizationsPage token={session.token} onSignOut={signOut} />
      ) : (
        <OrganizationTypesPage token={session.token} onSignOut={signOut} />
      )}
    </AdminLayout>
  )
}

export default App
