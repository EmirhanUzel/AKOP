import { IDENTITY_API, request } from '../../core/api/http'
import AccountForm from '../../shared/components/AccountForm'

type Props = {
  token: string
  organization: { id: string; name: string }
  toMessage: (err: unknown) => string
  onDone: () => void
  onCancel: () => void
}

export default function ManagerForm({ token, organization, toMessage, onDone, onCancel }: Props) {
  return (
    <section className="org-card" aria-labelledby="manager-title">
      <h2 id="manager-title">Yönetici ekle: {organization.name}</h2>
      <AccountForm
        submitLabel="Yönetici ekle"
        toMessage={toMessage}
        onCancel={onCancel}
        onCreate={async (account) => {
          await request(
            `${IDENTITY_API}/Users/institution`,
            { method: 'POST', body: JSON.stringify({ ...account, institutionId: organization.id, role: 'OrgManager' }) },
            token,
          )
          onDone()
        }}
      />
    </section>
  )
}
