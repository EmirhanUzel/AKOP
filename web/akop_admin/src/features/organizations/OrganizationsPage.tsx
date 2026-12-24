import { useCallback, useState } from 'react'
import { ApiError, INSTITUTION_API, request } from '../../core/api/http'
import { useLive } from '../../core/api/useLive'
import { setUrlParam, useUrlParam } from '../../core/urlParams'
import LoadError from '../../shared/components/LoadError'
import ManagerForm from './ManagerForm'
import OrganizationForm, { type Organization, type OrganizationType } from './OrganizationForm'
import './OrganizationsPage.css'

export default function OrganizationsPage({ token, onSignOut }: { token: string; onSignOut: () => void }) {
  const { data, error, refetch, setData } = useLive(
    ['organizations'],
    async () => {
      const [organizations, types] = await Promise.all([
        request<Organization[]>(`${INSTITUTION_API}/Organizations`, {}, token),
        request<OrganizationType[]>(`${INSTITUTION_API}/OrganizationTypes`, {}, token),
      ])
      return { organizations, types }
    },
    onSignOut,
  )
  const organizations = data?.organizations ?? []
  const types = data?.types ?? []

  const cityParam = useUrlParam('sehir')
  const typeParam = useUrlParam('tur')
  const [query, setQuery] = useState('')
  const [adding, setAdding] = useState(false)
  const [managerFor, setManagerFor] = useState<Organization | null>(null)
  const [notice, setNotice] = useState('')

  // Süresi dolan ya da geçersiz token: girişe dön
  const messageOf = useCallback(
    (err: unknown) => {
      if (err instanceof ApiError && err.status === 401) onSignOut()
      return err instanceof Error ? err.message : 'Bir hata oluştu.'
    },
    [onSignOut],
  )

  const cities = [...new Set(organizations.map((o) => o.city))].sort((a, b) => a.localeCompare(b, 'tr'))
  // Adresten gelen değer listede yoksa süzgeç boş sayılır
  const city = cities.includes(cityParam) ? cityParam : ''
  const type = types.some((t) => t.name === typeParam) ? typeParam : ''
  const q = query.trim().toLocaleLowerCase('tr')
  const shown = organizations
    .filter((o) => !city || o.city === city)
    .filter((o) => !type || o.organizationTypeName === type)
    .filter((o) => !q || `${o.name} ${o.city} ${o.district ?? ''} ${o.profileInfo ?? ''}`.toLocaleLowerCase('tr').includes(q))

  function clearFilters() {
    setQuery('')
    setUrlParam('sehir', '')
    setUrlParam('tur', '')
  }

  function added(created: Organization) {
    void setData((d) => ({ ...d, organizations: [created, ...d.organizations] }))
    setAdding(false)
    setNotice(`${created.name} eklendi.`)
    clearFilters() // yeni kurum süzgece takılıp gizli kalmasın
  }

  return (
    <>
      {adding && (
        <OrganizationForm
          token={token}
          types={types}
          toMessage={messageOf}
          onAdded={added}
          onTypeAdded={(created) => setData((d) => ({ ...d, types: [...d.types, created] }))}
          onCancel={() => setAdding(false)}
        />
      )}

      {managerFor && (
        <ManagerForm
          key={managerFor.id}
          token={token}
          organization={managerFor}
          toMessage={messageOf}
          onCancel={() => setManagerFor(null)}
          onDone={() => {
            setNotice(`${managerFor.name} için yönetici hesabı oluşturuldu.`)
            setManagerFor(null)
          }}
        />
      )}

      <section className="org-card" aria-labelledby="list-title">
        <div className="org-list-head">
          <h2 id="list-title">Kayıtlı kurumlar</h2>
          {data && (
            <span className="org-note">
              {shown.length === organizations.length ? organizations.length : `${shown.length} / ${organizations.length}`} kurum
            </span>
          )}
          {data && !adding && (
            <button
              type="button"
              className="org-primary"
              onClick={() => {
                setNotice('')
                setAdding(true)
              }}
            >
              Kurum ekle
            </button>
          )}
        </div>
        {notice && <p className="org-notice" role="status">{notice}</p>}
        {!data && !error && <p className="org-note">Yükleniyor…</p>}
        {error && <LoadError message={error.message} onRetry={refetch} />}
        {data && organizations.length === 0 && (
          <p className="org-note">Henüz kurum eklenmemiş.</p>
        )}
        {organizations.length > 0 && (
          <div className="org-field org-filters">
            <input
              type="search"
              aria-label="Kurumlarda ara"
              placeholder="Kurum adı ya da konum ara"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
            />
            <select aria-label="Şehre göre süz" value={city} onChange={(e) => setUrlParam('sehir', e.target.value)}>
              <option value="">Tüm şehirler</option>
              {cities.map((c) => (
                <option key={c}>{c}</option>
              ))}
            </select>
            <select aria-label="Türe göre süz" value={type} onChange={(e) => setUrlParam('tur', e.target.value)}>
              <option value="">Tüm türler</option>
              {types.map((t) => (
                <option key={t.id}>{t.name}</option>
              ))}
            </select>
          </div>
        )}
        {organizations.length > 0 && shown.length === 0 && (
          <p className="org-note">
            Aramanıza uyan kurum yok.{' '}
            <button type="button" className="org-secondary" onClick={clearFilters}>Filtreleri temizle</button>
          </p>
        )}
        {shown.length > 0 && (
          <div className="org-table-wrap">
            <table className="org-table">
              <thead>
                <tr>
                  <th>Kurum</th>
                  <th>Tür</th>
                  <th>Şehir / İlçe</th>
                  <th>Eklenme</th>
                  <th><span className="org-sr">İşlemler</span></th>
                </tr>
              </thead>
              <tbody>
                {shown.map((o) => (
                  <tr key={o.id}>
                    <td>
                      {o.name}
                      {o.profileInfo && <div className="org-sub">{o.profileInfo}</div>}
                    </td>
                    <td>{o.organizationTypeName}</td>
                    <td>{o.district ? `${o.city} / ${o.district}` : o.city}</td>
                    <td>{new Date(o.createdAt).toLocaleDateString('tr-TR')}</td>
                    <td>
                      <button
                        type="button"
                        className="org-secondary"
                        onClick={() => {
                          setNotice('')
                          setManagerFor(o)
                        }}
                      >
                        Yönetici ekle
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </section>
    </>
  )
}
