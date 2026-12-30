import { IDENTITY_API, request, WORK_ORDER_API } from '../../core/api/http'

export type WorkOrderStatus = 'Created' | 'Assigned' | 'InProgress' | 'OnHold' | 'Completed' | 'Cancelled'

export type WorkOrderEvent = {
  id: string
  type: 'Created' | 'StatusChanged' | 'Assigned' | 'Comment'
  fromStatus: WorkOrderStatus | null
  toStatus: WorkOrderStatus | null
  note: string | null
  createdAt: string
}

/** WorkOrderService'in iş emri; [events] yalnızca ayrıntıda dolu gelir. */
export type WorkOrder = {
  id: string
  reportId: string
  departmentId: string
  title: string
  description: string | null
  status: WorkOrderStatus
  assignedToUserId: string | null
  assignedToName: string | null
  dueAt: string | null
  isOverdue: boolean
  createdAt: string
  updatedAt: string
  closedAt: string | null
  /** Bu durumdan geçilebilecek durumlar; geçiş kuralları yalnızca sunucudadır. */
  nextStatuses: WorkOrderStatus[]
  events: WorkOrderEvent[]
}

export const WORK_STATUS_LABEL: Record<WorkOrderStatus, string> = {
  Created: 'Oluşturuldu',
  Assigned: 'Atandı',
  InProgress: 'Sahada',
  OnHold: 'Beklemede',
  Completed: 'Tamamlandı',
  Cancelled: 'İptal',
}

export const isClosed = (o: WorkOrder) => o.status === 'Completed' || o.status === 'Cancelled'

/** Kurumun saha personeli; iş emrine atanacak kişiler. */
export type FieldStaff = { id: string; fullName: string; email: string }

export const TITLE_MAX_LENGTH = 200
export const DESCRIPTION_MAX_LENGTH = 2000
export const NOTE_MAX_LENGTH = 1000

/** Sunucu bu durumlara geçişte neden ister. */
export const needsNote = (status: WorkOrderStatus) => status === 'OnHold' || status === 'Cancelled'

/** Durumu değiştiren düğmenin yazısı. */
export function moveLabel(from: WorkOrderStatus, to: WorkOrderStatus): string {
  if (to === 'InProgress') return from === 'OnHold' ? 'Devam et' : 'İşe başla'
  if (to === 'Assigned') return 'Sahadan geri al'
  if (to === 'OnHold') return 'Beklet…'
  if (to === 'Cancelled') return 'İptal et…'
  if (to === 'Completed') return 'Tamamla'
  return WORK_STATUS_LABEL[to]
}

/** Durum düğmesi olan geçişler. Atama kendi formundan yapılır; personeli bırakan geçiş yerine personel değiştirilir. */
export const moves = (o: WorkOrder) => o.nextStatuses.filter((s) => s !== 'Created' && (s !== 'Assigned' || o.status !== 'Created'))

export function eventText(e: WorkOrderEvent): string {
  if (e.type === 'Created') return 'İş emri açıldı'
  if (e.type === 'Assigned') return 'Personel atandı'
  if (e.type === 'Comment') return 'Not eklendi'
  return `${e.fromStatus ? WORK_STATUS_LABEL[e.fromStatus] : ''} → ${e.toStatus ? WORK_STATUS_LABEL[e.toStatus] : ''}`
}

export const fetchWorkOrders = (token: string) => request<WorkOrder[]>(`${WORK_ORDER_API}/WorkOrders`, {}, token)

export const fetchWorkOrder = (token: string, id: string) => request<WorkOrder>(`${WORK_ORDER_API}/WorkOrders/${id}`, {}, token)

/** İhbarın iş emirleri; en çok biri açıktır. */
export const fetchReportWorkOrders = (token: string, reportId: string) =>
  request<WorkOrder[]>(`${WORK_ORDER_API}/WorkOrders?reportId=${reportId}`, {}, token)

export const createWorkOrder = (token: string, body: { reportId: string; title: string; description: string | null; dueAt: string | null }) =>
  request<WorkOrder>(`${WORK_ORDER_API}/WorkOrders`, { method: 'POST', body: JSON.stringify(body) }, token)

export const fetchFieldStaff = (token: string) => request<FieldStaff[]>(`${IDENTITY_API}/Users/my-institution/field-staff`, {}, token)

export async function assignWorkOrder(token: string, id: string, userId: string): Promise<void> {
  await request(`${WORK_ORDER_API}/WorkOrders/${id}/assign`, { method: 'POST', body: JSON.stringify({ userId }) }, token)
}

export async function changeWorkStatus(token: string, id: string, status: WorkOrderStatus, note?: string): Promise<void> {
  await request(`${WORK_ORDER_API}/WorkOrders/${id}/status`, { method: 'POST', body: JSON.stringify({ status, note }) }, token)
}

export async function addWorkNote(token: string, id: string, note: string): Promise<void> {
  await request(`${WORK_ORDER_API}/WorkOrders/${id}/comments`, { method: 'POST', body: JSON.stringify({ note }) }, token)
}
