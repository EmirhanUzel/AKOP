import { useLive } from '../../core/api/useLive'
import { openUnit } from '../../core/urlParams'
import LoadError from '../../shared/components/LoadError'
import { fetchDepartments } from './departments'
import { relativeTime, type PoolReport } from './pool'
import { unitStats } from './units'

/** Yönetici özeti: her birimin ihbar sayıları; birime basınca onun sayfası açılır. */
export default function UnitsSection({ reports, token }: { reports: PoolReport[]; token: string }) {
  const { data: departments, error, refetch } = useLive(['units'], () => fetchDepartments(token))
  const units = unitStats((departments ?? []).map((d) => d.name), reports)

  return (
    <section className="org-card summary-units" aria-labelledby="summary-units-title">
      <h2 id="summary-units-title">Birimler</h2>
      {error && <LoadError message="Birimler yüklenemedi." onRetry={refetch} />}
      {departments && units.length === 0 && <p className="org-note">Henüz birim yok. Kurumum sayfasından ekleyebilirsiniz.</p>}
      {units.length > 0 && (
        <div className="summary-units-scroll">
          <table>
            <thead>
              <tr>
                <th scope="col">Birim</th>
                <th scope="col">Gelen</th>
                <th scope="col">Karar bekleyen</th>
                <th scope="col">Devam eden</th>
                <th scope="col">Çözülen</th>
                <th scope="col">Reddedilen</th>
                <th scope="col">En eski bekleyen</th>
              </tr>
            </thead>
            <tbody>
              {units.map((u) => (
                <tr key={u.name}>
                  <th scope="row">
                    <button type="button" onClick={() => openUnit(u.name)}>{u.name}</button>
                  </th>
                  <td>{u.total}</td>
                  <td className={u.waiting > 0 ? 'summary-units-waiting' : undefined}>{u.waiting}</td>
                  <td>{u.inProgress}</td>
                  <td>{u.resolved}</td>
                  <td>{u.rejected}</td>
                  <td>{u.oldestWaiting ? relativeTime(u.oldestWaiting) : 'Yok'}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  )
}
