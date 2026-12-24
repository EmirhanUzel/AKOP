import { useState, type SubmitEvent } from 'react'
import { INSTITUTION_API, request } from '../../core/api/http'

export type Organization = {
  id: string
  name: string
  organizationTypeName: string
  city: string
  district: string | null
  profileInfo: string | null
  createdAt: string
}
export type OrganizationType = { id: number; name: string }
type Errors = { name?: string; type?: string; city?: string }

type Props = {
  token: string
  types: OrganizationType[]
  toMessage: (err: unknown) => string
  onAdded: (created: Organization) => void
  onTypeAdded: (created: OrganizationType) => Promise<unknown>
  onCancel: () => void
}

/** Kurum türü listesindeki "yeni tür ekle" seçeneğinin değeri. */
const NEW_TYPE = '__new__'

export default function OrganizationForm({ token, types, toMessage, onAdded, onTypeAdded, onCancel }: Props) {
  const [name, setName] = useState('')
  const [typeId, setTypeId] = useState('')
  const [city, setCity] = useState('')
  const [district, setDistrict] = useState('')
  const [profileInfo, setProfileInfo] = useState('')
  const [errors, setErrors] = useState<Errors>({})
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)

  const [newType, setNewType] = useState('')
  const [addingType, setAddingType] = useState(false)
  const [typeError, setTypeError] = useState('')

  async function addOrganization(e: SubmitEvent<HTMLFormElement>) {
    e.preventDefault()
    const next: Errors = {}
    if (!name.trim()) next.name = 'Kurum adı zorunludur.'
    if (!typeId) next.type = 'Kurum türü seçin.'
    if (!city.trim()) next.city = 'Şehir zorunludur.'
    setErrors(next)
    setFormError('')
    if (next.name || next.type || next.city) return

    setSaving(true)
    try {
      const created = await request<Organization>(
        `${INSTITUTION_API}/Organizations`,
        {
          method: 'POST',
          body: JSON.stringify({
            name,
            organizationTypeId: Number(typeId),
            city,
            district: district.trim() || null,
            profileInfo: profileInfo || null,
          }),
        },
        token,
      )
      onAdded(created)
    } catch (err) {
      setFormError(toMessage(err))
    } finally {
      setSaving(false)
    }
  }

  async function addType() {
    if (!newType.trim()) return
    setTypeError('')
    try {
      const created = await request<OrganizationType>(
        `${INSTITUTION_API}/OrganizationTypes`,
        { method: 'POST', body: JSON.stringify({ name: newType }) },
        token,
      )
      await onTypeAdded(created)
      setTypeId(String(created.id))
      setNewType('')
      setAddingType(false)
    } catch (err) {
      setTypeError(toMessage(err))
    }
  }

  return (
    <section className="org-card" aria-labelledby="add-title">
      <h2 id="add-title">Kurum ekle</h2>
      <form className="org-form" onSubmit={addOrganization} noValidate>
        <div className="org-field">
          <label htmlFor="org-name">Kurum adı</label>
          <input id="org-name" autoFocus value={name} onChange={(e) => setName(e.target.value)} aria-invalid={!!errors.name} />
          {errors.name && <span className="org-error">{errors.name}</span>}
        </div>

        <div className="org-field">
          <label htmlFor="org-city">Şehir</label>
          <input id="org-city" value={city} onChange={(e) => setCity(e.target.value)} aria-invalid={!!errors.city} />
          {errors.city && <span className="org-error">{errors.city}</span>}
        </div>

        <div className="org-field">
          <label htmlFor="org-district">İlçe (isteğe bağlı)</label>
          <input id="org-district" maxLength={100} value={district} onChange={(e) => setDistrict(e.target.value)} />
        </div>

        <div className="org-field">
          <label htmlFor="org-type">Kurum türü</label>
          <select
            id="org-type"
            value={addingType ? NEW_TYPE : typeId}
            onChange={(e) => {
              const adding = e.target.value === NEW_TYPE
              setAddingType(adding)
              if (!adding) setTypeId(e.target.value)
            }}
            aria-invalid={!!errors.type}
          >
            <option value="">Seçin</option>
            {types.map((t) => (
              <option key={t.id} value={t.id}>{t.name}</option>
            ))}
            <option value={NEW_TYPE}>+ Listede yok mu? Yeni tür ekle</option>
          </select>
          {errors.type && <span className="org-error">{errors.type}</span>}
          {(addingType || types.length === 0) && (
            <div className="org-inline">
              <input
                aria-label="Yeni kurum türü adı"
                placeholder={types.length ? 'Yeni tür adı' : 'İlk kurum türünü ekleyin'}
                value={newType}
                onChange={(e) => setNewType(e.target.value)}
                autoFocus={addingType}
              />
              <button type="button" className="org-secondary" onClick={addType}>Tür ekle</button>
              {addingType && (
                <button type="button" className="org-secondary" onClick={() => setAddingType(false)}>Vazgeç</button>
              )}
            </div>
          )}
          {typeError && <span className="org-error">{typeError}</span>}
        </div>

        <div className="org-field">
          <label htmlFor="org-profile">Profil bilgisi (isteğe bağlı)</label>
          <textarea id="org-profile" rows={3} maxLength={1000} value={profileInfo} onChange={(e) => setProfileInfo(e.target.value)} />
        </div>

        {formError && <p className="org-form-error" role="alert">{formError}</p>}
        <div className="org-actions">
          <button type="submit" className="org-primary" disabled={saving}>
            {saving ? 'Ekleniyor…' : 'Kurum ekle'}
          </button>
          <button type="button" className="org-secondary" onClick={onCancel}>Vazgeç</button>
        </div>
      </form>
    </section>
  )
}
