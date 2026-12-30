import { useState, type SubmitEvent } from 'react'
import { useLive } from '../../core/api/useLive'
import { openTab } from '../../core/urlParams'
import LoadError from '../../shared/components/LoadError'
import type { PoolReport } from '../kurum/pool'
import { useAction } from '../kurum/useAction'
import {
  createWorkOrder,
  DESCRIPTION_MAX_LENGTH,
  fetchReportWorkOrders,
  isClosed,
  TITLE_MAX_LENGTH,
  WORK_STATUS_LABEL,
} from './workOrders'
import './WorkOrdersPage.css'

/** Birimin üstlendiği ihbarın iş emri: varsa durumu ve bağlantısı, açık iş emri yoksa açma formu. */
export default function ReportWorkOrder({ report: r, token }: { report: PoolReport; token: string }) {
  const { data: orders, error, refetch } = useLive(['report-work-orders', r.id], () => fetchReportWorkOrders(token, r.id))
  const [writing, setWriting] = useState(false)

  if (!orders) return error && <LoadError message="İhbarın iş emri yüklenemedi." onRetry={refetch} />

  const open = orders.find((o) => !isClosed(o))
  const order = open ?? orders[0]

  return (
    <>
      {order && (
        <p className="work-order-link">
          <span>İş emri: {order.assignedToName ?? 'Personel atanmadı'}</span>
          <span className={`pool-status work-status-${order.status}`}>{WORK_STATUS_LABEL[order.status]}</span>
          <button type="button" className="org-secondary" onClick={() => openTab('orders', { is: order.id })}>İş emrini aç</button>
        </p>
      )}
      {!open && r.status === 'InProgress' && (
        writing
          ? <NewWorkOrder report={r} token={token} onCancel={() => setWriting(false)} />
          : <button type="button" className="org-primary work-order-new" onClick={() => setWriting(true)}>İş emri aç…</button>
      )}
    </>
  )
}

function NewWorkOrder({ report: r, token, onCancel }: { report: PoolReport; token: string; onCancel: () => void }) {
  const [title, setTitle] = useState(r.title)
  const [description, setDescription] = useState('')
  const [dueAt, setDueAt] = useState('')
  const { busy, error, run } = useAction()

  function submit(e: SubmitEvent<HTMLFormElement>) {
    e.preventDefault()
    void run(async () => {
      const created = await createWorkOrder(token, {
        reportId: r.id,
        title: title.trim(),
        description: description.trim() || null,
        // Alan yerel saati verir, sunucu UTC ister
        dueAt: dueAt ? new Date(dueAt).toISOString() : null,
      })
      // Sıradaki adım personel atamak: iş emri açılır
      openTab('orders', { is: created.id })
    })
  }

  return (
    <form className="org-form work-order-new" onSubmit={submit}>
      {error && <p className="org-form-error" role="alert">{error}</p>}
      <div className="org-field">
        <label htmlFor="work-title-new">Başlık</label>
        <input id="work-title-new" autoFocus maxLength={TITLE_MAX_LENGTH} value={title} onChange={(e) => setTitle(e.target.value)} />
      </div>
      <div className="org-field">
        <label htmlFor="work-due">Planlanan bitiş</label>
        <input id="work-due" type="datetime-local" value={dueAt} onChange={(e) => setDueAt(e.target.value)} />
      </div>
      <div className="org-field">
        <label htmlFor="work-description">Yapılacak iş</label>
        <textarea id="work-description" maxLength={DESCRIPTION_MAX_LENGTH} value={description} onChange={(e) => setDescription(e.target.value)} />
      </div>
      <div className="org-actions">
        <button type="submit" className="org-primary" disabled={busy || !title.trim()}>{busy ? 'Açılıyor…' : 'İş emrini aç'}</button>
        <button type="button" className="org-secondary" disabled={busy} onClick={onCancel}>Vazgeç</button>
      </div>
    </form>
  )
}
