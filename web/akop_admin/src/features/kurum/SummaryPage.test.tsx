import { fireEvent, render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { POOL_SAMPLE } from '../../test/poolSample'
import { fetchPool } from './pool'
import SummaryPage from './SummaryPage'

vi.mock('./pool', async (importOriginal) => ({ ...(await importOriginal<typeof import('./pool')>()), fetchPool: vi.fn() }))

const tile = (name: string) => screen.getByRole('button', { name: new RegExp(`^${name} ?\\d`) })

describe('özet', () => {
  beforeEach(() => {
    vi.mocked(fetchPool).mockResolvedValue(POOL_SAMPLE)
  })

  it('kutudaki sayı havuzdaki ihbarlardan gelir, kutu havuzu o süzgeçle açar', async () => {
    render(<SummaryPage token="t" />)
    await screen.findByText(`Ankara genelinde ${POOL_SAMPLE.length} ihbar var.`)
    const count = (name: string) => Number(tile(name).querySelector('strong')!.textContent)
    expect(count('Acil')).toBe(POOL_SAMPLE.filter((r) => r.priority.level === 'Critical').length)
    expect(count('Onay bekleyen')).toBe(3)
    expect(count('Kurumunuza yönlendirilen')).toBe(3)

    fireEvent.click(tile('Onay bekleyen'))
    expect(window.location.search).toBe('?sekme=pool&durum=Pending')
  })

  it('kategoriye basınca havuz o kategoriyle açılır', async () => {
    render(<SummaryPage token="t" />)
    const list = await screen.findByRole('region', { name: 'Kategoriler' })
    fireEvent.click(within(list).getByRole('button', { name: /Yol hasarı/ }))
    expect(window.location.search).toBe('?sekme=pool&kategori=ROAD_DAMAGE')
  })

  it('haritada her ihbar için iğne var; tıklama ve Enter ihbarı açar', async () => {
    render(<SummaryPage token="t" />)
    const pin = await screen.findByTitle('Yüksek: Okul önünde derin çukur')
    expect(document.querySelectorAll('.pool-pin')).toHaveLength(POOL_SAMPLE.length)
    fireEvent.click(pin)
    expect(window.location.search).toBe('?sekme=pool&ihbar=r-101')

    window.history.replaceState(null, '', '/')
    fireEvent.keyPress(pin, { key: 'Enter', charCode: 13 })
    expect(window.location.search).toBe('?sekme=pool&ihbar=r-101')
  })

  it('yalnızca kurumun karar verebileceği ihbarları listeler; basınca ihbar açılır', async () => {
    render(<SummaryPage token="t" />)
    const list = await screen.findByRole('region', { name: 'Kararınızı bekleyenler' })
    const expected = POOL_SAMPLE.filter((r) => r.status === 'Pending' && r.candidate?.status === 'Proposed')
    expect(within(list).getAllByRole('listitem')).toHaveLength(expected.length)
    expect(tile('Kurumunuza yönlendirilen').textContent).toContain(`${expected.length} tanesi kararınızı bekliyor`)

    fireEvent.click(within(list).getByRole('button', { name: /Okul önünde derin çukur/ }))
    expect(window.location.search).toBe('?sekme=pool&ihbar=r-101')
  })

  it('karar bekleyen beşi geçince kalanı havuzda açtırır', async () => {
    const base = POOL_SAMPLE.find((r) => r.id === 'r-101')!
    vi.mocked(fetchPool).mockResolvedValue(Array.from({ length: 6 }, (_, i) => ({ ...base, id: `x${i}` })))
    render(<SummaryPage token="t" />)
    const list = await screen.findByRole('region', { name: 'Kararınızı bekleyenler' })
    expect(within(list).getAllByRole('listitem')).toHaveLength(5)
    fireEvent.click(within(list).getByRole('button', { name: 'Tümünü gör' }))
    expect(window.location.search).toBe('?sekme=pool&ilgili=1&durum=Pending')
  })

  it('ihbar yoksa bunu söyler', async () => {
    vi.mocked(fetchPool).mockResolvedValue([])
    render(<SummaryPage token="t" />)
    expect(await screen.findByText('Şehrinizde henüz ihbar yok.')).toBeTruthy()
  })
})
