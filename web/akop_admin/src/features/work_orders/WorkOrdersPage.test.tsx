import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import App from '../../App'
import { mockFetch } from '../../test/mockFetch'
import type { WorkOrder } from './workOrders'
import WorkOrdersPage from './WorkOrdersPage'

const LIST = 'GET /workorder/api/WorkOrders'
const DETAIL = `${LIST}/w1`
const DEPARTMENTS = 'GET /institution/api/Organizations/me/departments'

const order = (over: Partial<WorkOrder> = {}): WorkOrder => ({
  id: 'w1', reportId: 'r1', departmentId: 'd1', title: 'Çukur onarımı', description: null, status: 'Assigned', assignedToName: 'Mehmet Demir',
  dueAt: null, isOverdue: false, createdAt: '2026-12-27T09:00:00Z', updatedAt: '2026-12-27T09:00:00Z', closedAt: null,
  nextStatuses: ['InProgress', 'Created', 'Cancelled'], events: [], ...over,
})
const second = order({ id: 'w2', title: 'Kaldırım tamiri', status: 'Created', assignedToName: null, isOverdue: true, nextStatuses: ['Assigned', 'Cancelled'] })

const openOrder = async (title: string) => fireEvent.click(await screen.findByRole('button', { name: new RegExp(title) }))

describe('iş emirleri', () => {
  it('kurum hesabı izler: birim, personel ve geçmiş görünür, işlem düğmesi yoktur', async () => {
    const events = [
      { id: 'e1', type: 'Created', fromStatus: null, toStatus: 'Created', note: null, createdAt: '2026-12-27T09:00:00Z' },
      { id: 'e2', type: 'StatusChanged', fromStatus: 'Created', toStatus: 'Assigned', note: null, createdAt: '2026-12-27T09:05:00Z' },
    ]
    mockFetch({ [LIST]: { json: [order(), second] }, [DETAIL]: { json: { ...order(), events } }, [DEPARTMENTS]: { json: [{ id: 'd1', name: 'Fen İşleri', categoryCodes: [] }] } })
    render(<WorkOrdersPage token="t" />)
    await openOrder('Çukur onarımı')

    expect(await screen.findByText('Oluşturuldu → Atandı')).toBeTruthy()
    expect(screen.getByText('Fen İşleri')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'İşe başla' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Not ekle' })).toBeNull()

    fireEvent.click(screen.getByRole('button', { name: 'İhbarı aç' }))
    expect(window.location.search).toBe('?sekme=pool&ihbar=r1')
  })

  it('durum süzgeci listeyi daraltır, geciken iş işaretlenir', async () => {
    mockFetch({ [LIST]: { json: [order(), second] } })
    render(<WorkOrdersPage token="t" canEdit />)
    fireEvent.click(await screen.findByRole('button', { name: 'Oluşturuldu (1)' }))
    const items = screen.getAllByRole('listitem')
    expect(items).toHaveLength(1)
    expect(within(items[0]).getByText('Gecikti')).toBeTruthy()
  })

  it('birim işi başlatır; düğmeler sunucunun yeni geçişlerine göre değişir', async () => {
    let current = order()
    const fetchMock = mockFetch({
      [LIST]: () => ({ json: [current] }),
      [DETAIL]: () => ({ json: current }),
      'POST /workorder/api/WorkOrders/w1/status': () => {
        current = order({ status: 'InProgress', nextStatuses: ['Completed', 'OnHold', 'Assigned', 'Cancelled'] })
        return { json: current }
      },
    })
    render(<WorkOrdersPage token="t" canEdit />)
    await openOrder('Çukur onarımı')
    fireEvent.click(screen.getByRole('button', { name: 'İşe başla' }))

    expect(await screen.findByRole('button', { name: 'Tamamla' })).toBeTruthy()
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')!
    expect(JSON.parse(post[1]!.body as string)).toEqual({ status: 'InProgress' })
  })

  it('bekletme neden ister; sunucunun reddi gösterilir', async () => {
    const working = order({ status: 'InProgress', nextStatuses: ['Completed', 'OnHold'] })
    const fetchMock = mockFetch({
      [LIST]: { json: [working] },
      [DETAIL]: { json: working },
      'POST /workorder/api/WorkOrders/w1/status': { status: 409, text: 'İş emri bu duruma geçemez.' },
    })
    render(<WorkOrdersPage token="t" canEdit />)
    await openOrder('Çukur onarımı')
    fireEvent.click(screen.getByRole('button', { name: 'Beklet…' }))
    const save = screen.getByRole('button', { name: 'Kaydet' })
    expect(save).toHaveProperty('disabled', true)

    fireEvent.change(screen.getByLabelText('Beklemede nedeni'), { target: { value: 'Malzeme bekleniyor' } })
    fireEvent.click(save)
    expect((await screen.findByRole('alert')).textContent).toBe('İş emri bu duruma geçemez.')
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')!
    expect(JSON.parse(post[1]!.body as string)).toEqual({ status: 'OnHold', note: 'Malzeme bekleniyor' })
  })

  it('personel gerektiren ve personeli bırakan geçişler gösterilmez', async () => {
    mockFetch({ [LIST]: { json: [order(), second] }, [DETAIL]: { json: order() }, [`${LIST}/w2`]: { json: second } })
    render(<WorkOrdersPage token="t" canEdit />)
    await openOrder('Kaldırım tamiri')
    expect(screen.getByRole('button', { name: 'İptal et…' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Sahadan geri al' })).toBeNull()

    await openOrder('Çukur onarımı')
    expect(screen.queryByRole('button', { name: 'Oluşturuldu' })).toBeNull()
  })

  it('birim hesabı kurum sayfasından girer ve yalnızca iş emirlerini görür', async () => {
    mockFetch({ 'POST /identity/api/Auth/login': { json: { accessToken: 'b', role: 'DepartmentManager' } }, [LIST]: { json: [] } })
    render(<App />)
    fireEvent.change(screen.getByLabelText('E-posta'), { target: { value: 'fen@akop.test' } })
    fireEvent.change(screen.getByLabelText('Şifre'), { target: { value: 'Gizli123!' } })
    fireEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByText('Henüz iş emri yok.')).toBeTruthy()
    await waitFor(() => expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('İş emirleri'))
    expect(screen.queryByRole('button', { name: 'İhbar havuzu' })).toBeNull()
  })
})
