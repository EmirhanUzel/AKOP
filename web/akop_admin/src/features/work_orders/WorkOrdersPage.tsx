import { useState } from 'react'
import { useLive } from '../../core/api/useLive'
import { openTab, setUrlParam, useUrlParam } from '../../core/urlParams'
import LoadError from '../../shared/components/LoadError'
import { fetchDepartments, type Department } from '../kurum/departments'
import { relativeTime } from '../kurum/pool'
import { useAction } from '../kurum/useAction'
import {
  addWorkNote,
  assignWorkOrder,
  changeWorkStatus,
  eventText,
  fetchFieldStaff,
  fetchWorkOrder,
  fetchWorkOrders,
  isClosed,
  moveLabel,
  moves,
  needsNote,
  NOTE_MAX_LENGTH,
  WORK_STATUS_LABEL,
  type WorkOrder,
  type WorkOrderStatus,
} from './workOrders'
import '../kurum/PoolPage.css'
import '../kurum/ReviewPage.css'
import './WorkOrdersPage.css'

const STATUSES = Object.keys(WORK_STATUS_LABEL) as WorkOrderStatus[]
const dateTime = (iso: string) => new Date(iso).toLocaleString('tr-TR', { dateStyle: 'medium', timeStyle: 'short' })

type Props = {
  token: string
  /** Birim hesabı durumu değiştirir; kurum hesabı yalnızca izler. */
  canEdit?: boolean
  onSignOut?: () => void
}

/** İş emirleri: solda liste, sağda ayrıntı ve işlem geçmişi. Hangi iş emirlerinin geleceğini sunucu role göre belirler. */
export default function WorkOrdersPage({ token, canEdit = false, onSignOut }: Props) {
  const { data, error, refetch } = useLive(
    ['work-orders'],
    async () => {
      // Birim hesabı yalnızca kendi birimini görür; birim adları kurum görünümünde gerekir, gelmezse liste yine açılır
      const [orders, departments] = await Promise.all([
        fetchWorkOrders(token),
        canEdit ? [] : fetchDepartments(token).catch((): Department[] => []),
      ])
      return { orders, departments }
    },
    onSignOut,
  )
  const selectedId = useUrlParam('is')
  const statusParam = useUrlParam('durum')
  const status = STATUSES.find((s) => s === statusParam)

  if (!data) {
    return (
      <section className="org-card">
        {error ? <LoadError message="İş emirleri yüklenemedi." onRetry={refetch} /> : <p className="org-note">Yükleniyor…</p>}
      </section>
    )
  }

  const { orders, departments } = data
  const shown = orders.filter((o) => !status || o.status === status)
  const selected = orders.find((o) => o.id === selectedId)
  const unitName = (id: string) => departments.find((d) => d.id === id)?.name

  return (
    <>
      <section className="org-card work-bar" aria-label="Duruma göre süz">
        <div className="review-filters">
          <button type="button" aria-pressed={!status} onClick={() => setUrlParam('durum', '')}>Tümü ({orders.length})</button>
          {STATUSES.map((s) => (
            <button key={s} type="button" aria-pressed={s === status} onClick={() => setUrlParam('durum', s)}>
              {WORK_STATUS_LABEL[s]} ({orders.filter((o) => o.status === s).length})
            </button>
          ))}
        </div>
        {error && <LoadError message="İş emirleri güncellenemedi." onRetry={refetch} />}
        {!canEdit && <p className="org-note">Kurum hesabı iş emirlerini izler; durumu birim ve saha personeli değiştirir.</p>}
        {shown.length === 0 && <p className="org-note">{orders.length ? 'Bu durumda iş emri yok.' : 'Henüz iş emri yok.'}</p>}
      </section>

      {orders.length > 0 && (
        <div className={selected ? 'pool-split pool-split-open' : 'pool-split'}>
          <ul className="pool-list">
            {shown.map((o) => (
              <li key={o.id}>
                <button type="button" className="pool-item" aria-current={o.id === selectedId} onClick={() => setUrlParam('is', o.id)}>
                  <span className="pool-item-body">
                    <span className="pool-item-title">{o.title}</span>
                    <span className="pool-item-meta">
                      {[unitName(o.departmentId), o.assignedToName ?? 'Personel atanmadı', relativeTime(o.createdAt)].filter(Boolean).join(' · ')}
                    </span>
                    <span className="pool-item-badges">
                      <StatusBadge status={o.status} />
                      {o.isOverdue && <span className="work-overdue">Gecikti</span>}
                    </span>
                  </span>
                </button>
              </li>
            ))}
          </ul>
          {selected ? (
            <WorkOrderDetail key={selected.id} order={selected} unitName={unitName(selected.departmentId)} token={token} canEdit={canEdit} onChanged={refetch} />
          ) : (
            <p className="pool-none">Ayrıntısını görmek için listeden bir iş emri seçin.</p>
          )}
        </div>
      )}
    </>
  )
}

const StatusBadge = ({ status }: { status: WorkOrderStatus }) => (
  <span className={`pool-status work-status-${status}`}>{WORK_STATUS_LABEL[status]}</span>
)

function WorkOrderDetail({ order, unitName, token, canEdit, onChanged }: {
  /** Listedeki hâli; geçmiş ayrı istekle gelir. */
  order: WorkOrder
  unitName?: string
  token: string
  canEdit: boolean
  onChanged: () => void
}) {
  const { data, error, refetch } = useLive(['work-order', order.id], () => fetchWorkOrder(token, order.id))
  const o = data ?? order

  async function changed() {
    await refetch()
    onChanged()
  }

  return (
    <section className="org-card pool-detail" aria-labelledby="work-title">
      <div className="pool-detail-head">
        <div>
          <h2 id="work-title">{o.title}</h2>
          <p className="pool-item-meta">{relativeTime(o.createdAt)} açıldı</p>
        </div>
        <StatusBadge status={o.status} />
        <button type="button" className="org-secondary" onClick={() => setUrlParam('is', '')}>Kapat</button>
      </div>

      {canEdit && <WorkActions key={o.status} order={o} token={token} onChanged={changed} />}
      {canEdit && !isClosed(o) && <AssignForm key={o.assignedToUserId} order={o} token={token} onChanged={changed} />}

      <dl className="kurum-info">
        {unitName && <><dt>Birim</dt><dd>{unitName}</dd></>}
        <dt>Saha personeli</dt>
        <dd>{o.assignedToName ?? 'Atanmadı'}</dd>
        <dt>Planlanan bitiş</dt>
        <dd>{o.dueAt ? dateTime(o.dueAt) : 'Belirtilmedi'} {o.isOverdue && <span className="work-overdue">Gecikti</span>}</dd>
        {o.closedAt && <><dt>Kapanış</dt><dd>{dateTime(o.closedAt)}</dd></>}
        {o.description && <><dt>Açıklama</dt><dd>{o.description}</dd></>}
      </dl>
      <button type="button" className="org-secondary work-report" onClick={() => openTab('pool', { ihbar: o.reportId })}>İhbarı aç</button>

      <h3 className="work-history-title">İşlem geçmişi</h3>
      {error && <LoadError message="İşlem geçmişi yüklenemedi." onRetry={refetch} />}
      {!data && !error && <p className="org-note">Yükleniyor…</p>}
      <ol className="work-history">
        {o.events.map((e) => (
          <li key={e.id}>
            <strong>{eventText(e)}</strong>
            <time dateTime={e.createdAt}>{dateTime(e.createdAt)}</time>
            {e.note && <p>{e.note}</p>}
          </li>
        ))}
      </ol>
    </section>
  )
}

/** Durum düğmeleri sunucunun döndüğü geçişlerden üretilir. Neden isteyen geçiş ve not aynı alanı kullanır. */
function WorkActions({ order: o, token, onChanged }: { order: WorkOrder; token: string; onChanged: () => Promise<void> }) {
  /** Yazılan metnin ne için olduğu: bir durum ya da yalnızca not. */
  const [writing, setWriting] = useState<WorkOrderStatus | 'note' | null>(null)
  const [text, setText] = useState('')
  const { busy, error, run } = useAction()
  const available = moves(o)

  const move = (status: WorkOrderStatus, note?: string) =>
    run(async () => {
      await changeWorkStatus(token, o.id, status, note)
      await onChanged()
    })

  const save = () =>
    run(async () => {
      if (writing === 'note') await addWorkNote(token, o.id, text.trim())
      else await changeWorkStatus(token, o.id, writing!, text.trim())
      setWriting(null)
      setText('')
      await onChanged()
    })

  return (
    <div className="pool-decide">
      {error && <p className="org-form-error" role="alert">{error}</p>}
      {writing ? (
        <div className="org-field">
          <label htmlFor="work-note">{writing === 'note' ? 'Not' : `${WORK_STATUS_LABEL[writing]} nedeni`}</label>
          <textarea id="work-note" autoFocus maxLength={NOTE_MAX_LENGTH} value={text} onChange={(e) => setText(e.target.value)} />
          <div className="org-actions">
            <button type="button" className="org-primary" disabled={busy || !text.trim()} onClick={save}>{busy ? 'Kaydediliyor…' : 'Kaydet'}</button>
            <button type="button" className="org-secondary" disabled={busy} onClick={() => setWriting(null)}>Vazgeç</button>
          </div>
        </div>
      ) : (
        <div className="org-actions work-moves">
          {available.map((s) => (
            <button
              key={s}
              type="button"
              className={s === 'InProgress' || s === 'Completed' ? 'org-primary' : 'org-secondary'}
              disabled={busy}
              onClick={() => (needsNote(s) ? setWriting(s) : move(s))}
            >
              {moveLabel(o.status, s)}
            </button>
          ))}
          <button type="button" className="org-secondary" disabled={busy} onClick={() => setWriting('note')}>Not ekle</button>
        </div>
      )}
      {!writing && available.includes('Completed') && <p className="org-note work-hint">İş tamamlanınca ihbar da “Çözülen” olur.</p>}
    </div>
  )
}

/** Saha personeli seçimi: ilk atamada iş emri "Atandı" olur, sonrakilerde yalnızca personel değişir. */
function AssignForm({ order: o, token, onChanged }: { order: WorkOrder; token: string; onChanged: () => Promise<void> }) {
  const { data: staff, error: loadError, refetch } = useLive(['field-staff'], () => fetchFieldStaff(token))
  const [userId, setUserId] = useState('')
  const { busy, error, run } = useAction()

  return (
    <div className="org-field work-assign">
      {loadError && !staff && <LoadError message="Saha personeli yüklenemedi." onRetry={refetch} />}
      {error && <p className="org-form-error" role="alert">{error}</p>}
      <label htmlFor="work-staff">{o.assignedToName ? 'Personeli değiştir' : 'Personel ata'}</label>
      <div className="work-assign-row">
        <select id="work-staff" value={userId} onChange={(e) => setUserId(e.target.value)}>
          <option value="">Personel seçin</option>
          {staff?.filter((s) => s.id !== o.assignedToUserId).map((s) => (
            <option key={s.id} value={s.id}>{s.fullName || s.email}</option>
          ))}
        </select>
        <button
          type="button"
          className={o.assignedToName ? 'org-secondary' : 'org-primary'}
          disabled={busy || !userId}
          onClick={() => run(async () => {
            await assignWorkOrder(token, o.id, userId)
            await onChanged()
          })}
        >
          {busy ? 'Kaydediliyor…' : o.assignedToName ? 'Değiştir' : 'Ata'}
        </button>
      </div>
      {staff?.length === 0 && <span className="org-note">Kurumda saha personeli yok. Kurum hesabı Kurumum sayfasından ekler.</span>}
    </div>
  )
}
