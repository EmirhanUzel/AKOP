import { fireEvent, render, screen } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { mockFetch } from '../../test/mockFetch'
import { POOL_SAMPLE } from '../../test/poolSample'
import ReportWorkOrder from './ReportWorkOrder'

const report = { ...POOL_SAMPLE.find((r) => r.id === 'r-101')!, status: 'InProgress' as const }
const LIST = 'GET /workorder/api/WorkOrders?reportId=r-101'
const CREATE = 'POST /workorder/api/WorkOrders'

describe('ihbarın iş emri', () => {
  it('iş emri açılır, planlanan bitiş UTC gider ve iş emri sayfası açılır', async () => {
    const fetchMock = mockFetch({ [LIST]: { json: [] }, [CREATE]: { status: 201, json: { id: 'w9' } } })
    render(<ReportWorkOrder report={report} token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: 'İş emri aç…' }))
    expect(screen.getByLabelText('Başlık')).toHaveProperty('value', report.title)
    fireEvent.change(screen.getByLabelText('Planlanan bitiş'), { target: { value: '2027-01-05T17:00' } })
    fireEvent.click(screen.getByRole('button', { name: 'İş emrini aç' }))

    await screen.findByRole('button', { name: 'İş emrini aç' })
    await expect.poll(() => window.location.search).toBe('?sekme=orders&is=w9')
    const post = fetchMock.mock.calls.find(([, init]) => init?.method === 'POST')!
    expect(JSON.parse(post[1]!.body as string)).toEqual({
      reportId: 'r-101', title: report.title, description: null, dueAt: new Date('2027-01-05T17:00').toISOString(),
    })
  })

  it('açık iş emri varken yenisi açılamaz; iptal edildiyse açılabilir', async () => {
    const order = { id: 'w1', status: 'InProgress', assignedToName: 'Mehmet Demir' }
    mockFetch({ [LIST]: { json: [order] } })
    const first = render(<ReportWorkOrder report={report} token="t" />)
    expect(await screen.findByText('İş emri: Mehmet Demir')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'İş emri aç…' })).toBeNull()
    first.unmount()

    mockFetch({ 'GET /workorder/api/WorkOrders?reportId=r-102': { json: [{ ...order, status: 'Cancelled' }] } })
    render(<ReportWorkOrder report={{ ...report, id: 'r-102' }} token="t" />)
    expect(await screen.findByRole('button', { name: 'İş emri aç…' })).toBeTruthy()
  })

  it('sunucunun reddi gösterilir, yazılanlar kalır', async () => {
    mockFetch({ [LIST]: { json: [] }, [CREATE]: { status: 409, text: 'Bu ihbarın açık bir iş emri zaten var.' } })
    render(<ReportWorkOrder report={report} token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: 'İş emri aç…' }))
    fireEvent.change(screen.getByLabelText('Yapılacak iş'), { target: { value: 'Asfalt yama' } })
    fireEvent.click(screen.getByRole('button', { name: 'İş emrini aç' }))
    expect((await screen.findByRole('alert')).textContent).toBe('Bu ihbarın açık bir iş emri zaten var.')
    expect(screen.getByLabelText('Yapılacak iş')).toHaveProperty('value', 'Asfalt yama')
  })
})
