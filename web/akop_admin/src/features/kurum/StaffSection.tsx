import { useState } from 'react'
import { ApiError, IDENTITY_API, request } from '../../core/api/http'
import { useLive } from '../../core/api/useLive'
import AccountForm, { type AccountFields } from '../../shared/components/AccountForm'
import LoadError from '../../shared/components/LoadError'
import { fetchFieldStaff } from '../work_orders/workOrders'
import { fetchDepartments } from './departments'
import { decisionError } from './pool'

/** Kurumum → Hesaplar: saha personeli listesi, personel ve birim hesabı açma. */
export default function StaffSection({ token, onSignOut }: { token: string; onSignOut: () => void }) {
  const { data: staff, error, refetch } = useLive(['field-staff'], () => fetchFieldStaff(token), onSignOut)
  const { data: departments } = useLive(['units'], () => fetchDepartments(token))
  /** Boşsa saha personeli, doluysa hesabı açılacak birim. */
  const [departmentId, setDepartmentId] = useState('')
  const [notice, setNotice] = useState('')

  async function create(account: AccountFields) {
    setNotice('')
    await request(
      `${IDENTITY_API}/Users/my-institution/${departmentId ? 'department-managers' : 'field-staff'}`,
      { method: 'POST', body: JSON.stringify(departmentId ? { ...account, departmentId } : account) },
      token,
    )
    setNotice(`${account.firstName.trim()} ${account.lastName.trim()} için hesap açıldı.`)
    if (!departmentId) void refetch()
  }

  return (
    <div className="dept-grid">
      <section className="org-card" aria-labelledby="staff-list-title">
        <h2 id="staff-list-title">Saha personeli</h2>
        <p className="org-note dept-hint">Birimler iş emirlerini bu kişilere atar.</p>
        {error && <LoadError message="Saha personeli yüklenemedi." onRetry={refetch} />}
        {!staff && !error && <p className="org-note">Yükleniyor…</p>}
        {staff?.length === 0 && <p className="org-note">Henüz saha personeli yok.</p>}
        {staff && staff.length > 0 && (
          <ul className="dept-list">
            {staff.map((s) => (
              <li key={s.id}>
                <strong>{s.fullName}</strong>
                <span className="org-note">{s.email}</span>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section className="org-card" aria-labelledby="staff-add-title">
        <h2 id="staff-add-title">Hesap aç</h2>
        {notice && <p className="org-notice" role="status">{notice}</p>}
        <AccountForm
          submitLabel="Hesabı aç"
          onCreate={create}
          toMessage={(err) => {
            if (err instanceof ApiError && err.status === 401) onSignOut()
            return decisionError(err)
          }}
        >
          <div className="org-field review-wide">
            <label htmlFor="account-kind">Hesap türü</label>
            <select id="account-kind" value={departmentId} onChange={(e) => setDepartmentId(e.target.value)}>
              <option value="">Saha personeli</option>
              {departments?.map((d) => (
                <option key={d.id} value={d.id}>Birim hesabı: {d.name}</option>
              ))}
            </select>
          </div>
        </AccountForm>
      </section>
    </div>
  )
}
