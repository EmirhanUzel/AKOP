import { useState, type ReactNode, type SubmitEvent } from 'react'

export type AccountFields = { firstName: string; lastName: string; email: string; password: string }

const EMPTY: AccountFields = { firstName: '', lastName: '', email: '', password: '' }

const REQUIRED: Record<keyof AccountFields, string> = {
  firstName: 'Ad zorunludur.',
  lastName: 'Soyad zorunludur.',
  email: 'E-posta zorunludur.',
  password: 'Şifre zorunludur.',
}

type Props = {
  submitLabel: string
  /** Hesabı açar; reddedilirse hata [toMessage] ile gösterilir. */
  onCreate: (account: AccountFields) => Promise<void>
  toMessage: (err: unknown) => string
  onCancel?: () => void
  /** Ad alanından önceki ek alanlar. */
  children?: ReactNode
}

/** Yönetici, birim ve saha personeli hesabı formu; başarılı olunca alanlar boşalır. */
export default function AccountForm({ submitLabel, onCreate, toMessage, onCancel, children }: Props) {
  const [values, setValues] = useState(EMPTY)
  const [errors, setErrors] = useState<Partial<AccountFields>>({})
  const [formError, setFormError] = useState('')
  const [saving, setSaving] = useState(false)

  async function submit(e: SubmitEvent<HTMLFormElement>) {
    e.preventDefault()
    const missing = (Object.keys(EMPTY) as (keyof AccountFields)[]).filter((k) => !(k === 'password' ? values[k] : values[k].trim()))
    setErrors(Object.fromEntries(missing.map((k) => [k, REQUIRED[k]])))
    setFormError('')
    if (missing.length) return

    setSaving(true)
    try {
      await onCreate(values)
      setValues(EMPTY)
    } catch (err) {
      setFormError(toMessage(err))
    } finally {
      setSaving(false)
    }
  }

  const field = (key: keyof AccountFields) => ({
    id: `account-${key}`,
    value: values[key],
    onChange: (e: { target: { value: string } }) => setValues((v) => ({ ...v, [key]: e.target.value })),
    'aria-invalid': !!errors[key],
  })

  return (
    <form className="org-form" onSubmit={submit} noValidate>
      {children}
      <div className="org-field">
        <label htmlFor="account-firstName">Ad</label>
        <input {...field('firstName')} />
        {errors.firstName && <span className="org-error">{errors.firstName}</span>}
      </div>

      <div className="org-field">
        <label htmlFor="account-lastName">Soyad</label>
        <input {...field('lastName')} />
        {errors.lastName && <span className="org-error">{errors.lastName}</span>}
      </div>

      <div className="org-field">
        <label htmlFor="account-email">E-posta</label>
        <input type="email" autoComplete="off" {...field('email')} />
        {errors.email && <span className="org-error">{errors.email}</span>}
      </div>

      <div className="org-field">
        <label htmlFor="account-password">Geçici şifre</label>
        <input type="password" autoComplete="new-password" {...field('password')} />
        {errors.password ? (
          <span className="org-error">{errors.password}</span>
        ) : (
          <span className="org-note">En az 6 karakter; büyük harf, küçük harf ve özel karakter içermeli.</span>
        )}
      </div>

      {formError && <p className="org-form-error" role="alert">{formError}</p>}
      <div className="org-actions">
        <button type="submit" className="org-primary" disabled={saving}>{saving ? 'Ekleniyor…' : submitLabel}</button>
        {onCancel && <button type="button" className="org-secondary" onClick={onCancel}>Vazgeç</button>}
      </div>
    </form>
  )
}
