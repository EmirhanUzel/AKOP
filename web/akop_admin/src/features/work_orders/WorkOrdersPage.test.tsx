import { fireEvent, render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import App from '../../App'
import { mockFetch } from '../../test/mockFetch'
import type { WorkOrder } from './workOrders'
import WorkOrdersPage from './WorkOrdersPage'

const LIST = 'GET /workorder/api/WorkOrders'
const DETAIL = `${LIST}/w1`
const STAFF = 'GET /identity/api/Users/my-institution/field-staff'
const DEPARTMENTS = 'GET /institution/api/Organizations/me/departments'

const order = (over: Partial<WorkOrder> = {}): WorkOrder => ({
  id: 'w1', reportId: 'r1', departmentId: 'd1', title: 'Çukur onarımı', description: null, status: 'Assigned', assignedToUserId: 's1', assignedToName: 'Mehmet Demir',
  dueAt: null, isOverdue: false, createdAt: '2026-12-27T09:00:00Z', updatedAt: '2026-12-27T09:00:00Z', closedAt: null,
  nextStatuses: ['InProgress', 'Created', 'Cancelled'], events: [], ...over,
})
const second = order({ id: 'w2', title: 'Kaldırım tamiri', status: 'Created', assignedToUserId: null, assignedToName: null, isOverdue: true, nextStatuses: ['Assigned', 'Cancelled'] })

const staff = { json: [{ id: 's1', fullName: 'Mehmet Demir', email: 'mehmet@akop.test' }, { id: 's2', fullName: 'Ayşe Kaya', email: 'ayse@akop.test' }] }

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
      [STAFF]: staff,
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
      [STAFF]: staff,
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

  it('personel atanır: listeden seçilir, seçili kişi yeniden önerilmez', async () => {
    let current = second
    const fetchMock = mockFetch({
      [STAFF]: staff,
      [LIST]: () => ({ json: [current] }),
      [`${LIST}/w2`]: () => ({ json: current }),
      'POST /workorder/api/WorkOrders/w2/assign': () => {
        current = { ...second, status: 'Assigned', assignedToUserId: 's2', assignedToName: 'Ayşe Kaya' }
        return { json: current }
      },
    })
    render(<WorkOrdersPage token="t" canEdit />)
    await openOrder('Kaldırım tamiri')
    await screen.findByRole('option', { name: 'Ayşe Kaya' })
    fireEvent.change(screen.getByLabelText('Personel ata'), { target: { value: 's2' } })
    fireEvent.click(screen.getByRole('button', { name: 'Ata' }))

    const select = await screen.findByLabelText('Personeli değiştir') as HTMLSelectElement
    expect([...select.options].map((o) => o.text)).toEqual(['Personel seçin', 'Mehmet Demir'])
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')!
    expect(JSON.parse(post[1]!.body as string)).toEqual({ userId: 's2' })
  })

  it('personel gerektiren ve personeli bırakan geçişler düğme olmaz', async () => {
    mockFetch({ [STAFF]: staff, [LIST]: { json: [order(), second] }, [DETAIL]: { json: order() }, [`${LIST}/w2`]: { json: second } })
    render(<WorkOrdersPage token="t" canEdit />)
    await openOrder('Kaldırım tamiri')
    expect(screen.getByRole('button', { name: 'İptal et…' })).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Sahadan geri al' })).toBeNull()

    await openOrder('Çukur onarımı')
    expect(screen.queryByRole('button', { name: 'Oluşturuldu' })).toBeNull()
  })

  it('birim hesabı kurum sayfasından girer, kendi biriminin panelini görür', async () => {
    mockFetch({
      'POST /identity/api/Auth/login': { json: { accessToken: 'b', role: 'DepartmentManager' } },
      'GET /identity/api/Users/me': { json: { departmentId: 'd1' } },
      'GET /institution/api/Organizations/me': { json: { name: 'Çankaya Belediyesi', createdAt: '2026-10-30T10:00:00Z' } },
      [DEPARTMENTS]: { json: [{ id: 'd1', name: 'Fen İşleri', categoryCodes: [] }] },
      'GET /report/api/Reports/pool': { json: [] },
      'GET /report/api/Reports/categories': { json: [] },
      'GET /routing/api/Candidates/mine': { json: [] },
      [LIST]: { json: [] },
    })
    render(<App />)
    fireEvent.change(screen.getByLabelText('E-posta'), { target: { value: 'fen@akop.test' } })
    fireEvent.change(screen.getByLabelText('Şifre'), { target: { value: 'Gizli123!' } })
    fireEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))

    expect(await screen.findByText('Bu birime henüz ihbar yönlendirilmedi.')).toBeTruthy()
    expect(screen.getByText('Fen İşleri')).toBeTruthy()
    const nav = screen.getByRole('navigation', { name: 'Yönetim bölümleri' })
    expect(within(nav).getAllByRole('button').map((b) => b.textContent)).toEqual(['Özet', 'İhbarlar', 'İnceleme', 'İş emirleri'])
    fireEvent.click(within(nav).getByRole('button', { name: 'İş emirleri' }))
    expect(await screen.findByText('Henüz iş emri yok.')).toBeTruthy()
  })
})
