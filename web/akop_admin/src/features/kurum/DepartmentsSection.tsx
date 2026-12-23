import { useState, type SubmitEvent } from 'react'
import { ApiError } from '../../core/api/http'
import { useLive } from '../../core/api/useLive'
import LoadError from '../../shared/components/LoadError'
import { createDepartment, fetchDepartments } from './departments'
import { fetchCategories } from './pool'

/** Kurumum → Birimler: birim listesi ve ekleme formu. İhbarlar birimin kategorilerine göre kuruma yönlendirilir. */
export default function DepartmentsSection({ token, onSignOut }: { token: string; onSignOut: () => void }) {
  const { data, error, refetch, setData } = useLive(
    ['departments'],
    async () => {
      const [departments, categories] = await Promise.all([fetchDepartments(token), fetchCategories(token)])
      return { departments, categories }
    },
    onSignOut,
  )
  const departments = data?.departments
  const categories = data?.categories ?? []

  const [name, setName] = useState('')
  const [codes, setCodes] = useState<string[]>([])
  const [nameError, setNameError] = useState('')
  const [codesError, setCodesError] = useState('')
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)

  const categoryName = (code: string) => categories.find((c) => c.code === code)?.name ?? code
  const toggle = (code: string) => setCodes((list) => (list.includes(code) ? list.filter((c) => c !== code) : [...list, code]))

  async function add(e: SubmitEvent<HTMLFormElement>) {
    e.preventDefault()
    setFormError('')
    setNameError(name.trim() ? '' : 'Birim adı zorunludur.')
    setCodesError(codes.length ? '' : 'En az bir kategori seçin.')
    if (!name.trim() || !codes.length) return

    setSaving(true)
    try {
      const created = await createDepartment(token, { name: name.trim(), categoryCodes: codes })
      await setData((d) => ({ ...d, departments: [...d.departments, created] }))
      setName('')
      setCodes([])
    } catch (err) {
      if (err instanceof ApiError && err.status === 401) onSignOut()
      setFormError(err instanceof Error ? err.message : 'Birim eklenemedi.')
    } finally {
      setSaving(false)
    }
  }

  return (
    <div className="dept-grid">
      <section className="org-card" aria-labelledby="dept-list-title">
        <h2 id="dept-list-title">Birimler</h2>
        <p className="org-note dept-hint">İhbarlar, birimlerin sorumlu olduğu kategorilere göre size yönlendirilir.</p>
        {error && <LoadError message={error.message} onRetry={refetch} />}
        {!departments && !error && <p className="org-note">Yükleniyor…</p>}
        {departments?.length === 0 && (
          <p className="dept-warning" role="status">Birim tanımlamadan size ihbar yönlendirilmez.</p>
        )}
        {departments && departments.length > 0 && (
          <ul className="dept-list">
            {departments.map((d) => (
              <li key={d.id}>
                <strong>{d.name}</strong>
                <span className="dept-chips">
                  {d.categoryCodes.map((code) => <span key={code}>{categoryName(code)}</span>)}
                </span>
              </li>
            ))}
          </ul>
        )}
      </section>

      <section className="org-card" aria-labelledby="dept-add-title">
        <h2 id="dept-add-title">Birim ekle</h2>
        <form className="org-form" onSubmit={add} noValidate>
          <div className="org-field">
            <label htmlFor="dept-name">Birim adı</label>
            <input
              id="dept-name"
              placeholder="Örn. Fen İşleri Müdürlüğü"
              value={name}
              onChange={(e) => setName(e.target.value)}
              aria-invalid={!!nameError}
            />
            {nameError && <span className="org-error">{nameError}</span>}
          </div>

          <fieldset className="dept-categories" aria-invalid={!!codesError}>
            <legend>Sorumlu olduğu kategoriler</legend>
            {categories.map((c) => (
              <label key={c.code}>
                <input type="checkbox" checked={codes.includes(c.code)} onChange={() => toggle(c.code)} />
                {c.name}
              </label>
            ))}
            {codesError && <span className="org-error">{codesError}</span>}
          </fieldset>

          {formError && <p className="org-form-error" role="alert">{formError}</p>}
          <button type="submit" className="org-primary" disabled={saving}>
            {saving ? 'Ekleniyor…' : 'Birim ekle'}
          </button>
        </form>
      </section>
    </div>
  )
}
