import type { ReactNode } from 'react'
import ThemeToggle from './ThemeToggle'
import './AdminLayout.css'

export type AdminPage = 'organizations' | 'types'

const ADMIN_PAGES: { id: AdminPage; label: string }[] = [
  { id: 'organizations', label: 'Kurumlar' },
  { id: 'types', label: 'Kurum türleri' },
]

/** Menü simgeleri (24×24 çizgi yolu), sayfa kimliğine göre. */
const ICONS: Record<string, string> = {
  summary: 'M3 20h18M6 16v-5M12 16V5M18 16v-8',
  pool: 'M3 13h5l2 3h4l2-3h5M5 5h14l2 8v6H3v-6Z',
  review: 'M9 6h11M9 12h11M9 18h11M3 6l1.5 1.5L7 5M3 12l1.5 1.5L7 11M3 18l1.5 1.5L7 17',
  orders: 'M9 4h6v3H9ZM9 5H5v16h14V5h-4M9 14l2 2 4-4',
  org: 'M4 21V4h10v17M14 9h6v12M2 21h20M8 8h2M8 12h2M8 16h2',
  organizations: 'M4 21V4h10v17M14 9h6v12M2 21h20M8 8h2M8 12h2M8 16h2',
  types: 'M4 4h7v7H4ZM13 4h7v7h-7ZM4 13h7v7H4ZM13 13h7v7h-7Z',
}

type Props<P extends string> = {
  /** Üst menüdeki bölümler; verilmezse sistem yöneticisi bölümleri. */
  pages?: { id: P; label: string }[]
  page?: P
  onNavigate?: (page: P) => void
  onSignOut: () => void
  title: string
  /** Oturum açan kurumun adı; logonun altında durur. */
  org?: string
  /** Liste ve ayrıntının yan yana durduğu, ekranı dolduran sayfa. */
  wide?: boolean
  children: ReactNode
}

export default function AdminLayout<P extends string = AdminPage>({ pages, page, onNavigate, onSignOut, title, org, wide, children }: Props<P>) {
  const items = pages ?? (ADMIN_PAGES as { id: P; label: string }[])
  return (
    <div className="admin-page">
      <header className="admin-topbar">
        <img className="admin-logo" src="/akop-logo.png" alt="AKOP" />
        {org && <p className="admin-org">{org}</p>}
        {onNavigate && (
          <nav className="admin-nav" aria-label="Yönetim bölümleri">
            {items.map((p) => (
              <button key={p.id} type="button" aria-current={p.id === page ? 'page' : undefined} onClick={() => onNavigate(p.id)}>
                <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
                  <path d={ICONS[p.id]} />
                </svg>
                {p.label}
              </button>
            ))}
          </nav>
        )}
        <div className="admin-tools">
          <ThemeToggle />
          <button type="button" onClick={onSignOut}>
            <svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">
              <path d="M10 4H5v16h5M15 8l4 4-4 4M19 12H9" />
            </svg>
            Çıkış yap
          </button>
        </div>
      </header>

      <main className={wide ? 'admin-main admin-main-wide' : 'admin-main'}>
        <h1>{title}</h1>
        {children}
      </main>
    </div>
  )
}
