import { fireEvent, render, screen, within } from '@testing-library/react'
import { describe, expect, it } from 'vitest'
import { mockFetch } from '../../test/mockFetch'
import DepartmentsSection from './DepartmentsSection'

const categories = [
  { code: 'ROAD_DAMAGE', name: 'Yol hasarı' },
  { code: 'SIDEWALK', name: 'Kaldırım' },
  { code: 'WASTE', name: 'Çöp ve temizlik' },
]

describe('birimler', () => {
  it('birimi olmayan kurumu uyarır; ad ve kategori zorunlu; eklenen birim listelenir', async () => {
    mockFetch({
      'GET /report/api/Reports/categories': { json: categories },
      'GET /institution/api/Organizations/me/departments': { json: [] },
      'POST /institution/api/Organizations/me/departments': (init) => ({ status: 201, json: { id: 'd1', ...JSON.parse(init.body as string) } }),
    })
    render(<DepartmentsSection token="t" onSignOut={() => {}} />)
    expect((await screen.findByRole('status')).textContent).toBe('Birim tanımlamadan size ihbar yönlendirilmez.')

    fireEvent.click(screen.getByRole('button', { name: 'Birim ekle' }))
    expect(screen.getByText('Birim adı zorunludur.')).toBeTruthy()
    expect(screen.getByText('En az bir kategori seçin.')).toBeTruthy()

    fireEvent.change(screen.getByLabelText('Birim adı'), { target: { value: 'Fen İşleri Müdürlüğü' } })
    fireEvent.click(screen.getByLabelText('Yol hasarı'))
    fireEvent.click(screen.getByLabelText('Kaldırım'))
    fireEvent.click(screen.getByRole('button', { name: 'Birim ekle' }))

    const list = await screen.findByRole('list')
    expect(within(list).getByRole('listitem').textContent).toBe('Fen İşleri MüdürlüğüYol hasarı, Kaldırım')
    expect(screen.queryByRole('status')).toBeNull()
    expect((screen.getByLabelText('Birim adı') as HTMLInputElement).value).toBe('')
    expect((screen.getByLabelText('Yol hasarı') as HTMLInputElement).checked).toBe(false)
  })

  it('kategoriler yüklenemezse hata gösterir', async () => {
    mockFetch({
      'GET /report/api/Reports/categories': { status: 500, text: 'Sunucu hatası' },
      'GET /institution/api/Organizations/me/departments': { json: [] },
    })
    render(<DepartmentsSection token="t" onSignOut={() => {}} />)
    expect((await screen.findByRole('alert')).textContent).toBe('Sunucu hatası')
  })
})
