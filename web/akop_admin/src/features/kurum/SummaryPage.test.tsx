import { fireEvent, render, screen, within } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import { POOL_SAMPLE } from '../../test/poolSample'
import { fetchPool } from './pool'
import SummaryPage from './SummaryPage'

vi.mock('./pool', async (importOriginal) => ({ ...(await importOriginal<typeof import('./pool')>()), fetchPool: vi.fn() }))
vi.mock('./departments', async (importOriginal) => ({
  ...(await importOriginal<typeof import('./departments')>()),
  fetchDepartments: vi.fn(async () => [{ id: 'd1', name: UNIT, categoryCodes: [] }, { id: 'd9', name: 'Park ve Bahçeler Müdürlüğü', categoryCodes: [] }]),
}))

const UNIT = 'Fen İşleri Müdürlüğü'

const tile = (name: string) => screen.getByRole('button', { name: new RegExp(`^${name} ?\\d`) })

describe('özet', () => {
  beforeEach(() => {
    vi.mocked(fetchPool).mockResolvedValue(POOL_SAMPLE)
  })

  afterEach(() => localStorage.clear())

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
    const pin = await screen.findByRole('button', { name: 'Yüksek: Okul önünde derin çukur' })
    expect(document.querySelectorAll('.pool-pin')).toHaveLength(POOL_SAMPLE.length)
    fireEvent.click(pin)
    expect(window.location.search).toBe('?sekme=pool&ihbar=r-101')

    window.history.replaceState(null, '', '/')
    fireEvent.keyPress(pin, { key: 'Enter', charCode: 13 })
    expect(window.location.search).toBe('?sekme=pool&ihbar=r-101')
  })

  it('yalnızca birimin karar verebileceği ihbarları listeler; basınca ihbar açılır', async () => {
    render(<SummaryPage token="t" unit={UNIT} />)
    const list = await screen.findByRole('region', { name: 'Kararınızı bekleyenler' })
    const expected = POOL_SAMPLE.filter((r) => r.status === 'Pending' && r.candidate?.status === 'Proposed' && r.candidate.departmentName === UNIT)
    expect(within(list).getAllByRole('listitem')).toHaveLength(expected.length)

    fireEvent.click(within(list).getByRole('button', { name: /Okul önünde derin çukur/ }))
    expect(window.location.search).toBe('?sekme=pool&ihbar=r-101')
  })

  it('karar bekleyen beşi geçince kalanı havuzda açtırır', async () => {
    const base = POOL_SAMPLE.find((r) => r.id === 'r-101')!
    vi.mocked(fetchPool).mockResolvedValue(Array.from({ length: 6 }, (_, i) => ({ ...base, id: `x${i}` })))
    render(<SummaryPage token="t" unit={UNIT} />)
    const list = await screen.findByRole('region', { name: 'Kararınızı bekleyenler' })
    expect(within(list).getAllByRole('listitem')).toHaveLength(5)
    fireEvent.click(within(list).getByRole('button', { name: 'Tümünü gör' }))
    expect(window.location.search).toBe('?sekme=pool&durum=Pending')
  })

  it('birimlerin durumunu gösterir, ihbarı olmayan birim de listelenir; basınca birimin sayfası açılır', async () => {
    render(<SummaryPage token="t" />)
    const row = async (name: string) =>
      within((await screen.findByRole('button', { name })).closest('tr')!).getAllByRole('cell').map((c) => c.textContent)
    const own = POOL_SAMPLE.filter((r) => r.relevant && r.candidate!.departmentName === UNIT && r.candidate!.status !== 'Closed')
    const [total, waiting] = await row(UNIT)
    expect(Number(total)).toBe(own.length)
    expect(Number(waiting)).toBe(own.filter((r) => r.status === 'Pending' && r.candidate!.status === 'Proposed').length)
    expect(await row('Park ve Bahçeler Müdürlüğü')).toEqual(['0', '0', '0', '0', '0', 'Yok'])

    fireEvent.click(screen.getByRole('button', { name: UNIT }))
    expect(new URLSearchParams(window.location.search).get('birim')).toBe(UNIT)
  })

  it('iğnenin üstüne gelince ihbar bilgisi çıkar, ihbar metni HTML sayılmaz', async () => {
    const base = POOL_SAMPLE.find((r) => r.id === 'r-101')!
    vi.mocked(fetchPool).mockResolvedValue([{ ...base, title: '<img src=x> çukur' }])
    render(<SummaryPage token="t" />)
    fireEvent.mouseOver(await screen.findByRole('button', { name: 'Yüksek: <img src=x> çukur' }))
    const info = screen.getByRole('tooltip')
    expect(info.querySelector('img')).toBeNull()
    expect(info.textContent).toContain('<img src=x> çukur')
    expect(info.textContent).toContain(`Birim: ${UNIT}`)
    expect(info.textContent).toContain('3 kişi bildirdi')
  })

  it('öncelik düğmesi iğneleri gizler, tam ekran Esc ile kapanır', async () => {
    render(<SummaryPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: 'Acil', pressed: true }))
    expect(document.querySelectorAll('.pool-pin')).toHaveLength(POOL_SAMPLE.filter((r) => r.priority.level !== 'Critical').length)

    fireEvent.click(screen.getByRole('button', { name: 'Tam ekran' }))
    expect(document.querySelector('.summary-map-full')).toBeTruthy()
    fireEvent.keyDown(window, { key: 'Escape' })
    expect(document.querySelector('.summary-map-full')).toBeNull()
  })

  it('haritaya not eklenir, sayfa yeniden açılınca durur, başka kurum görmez, silinir', async () => {
    const open = (orgName: string) => render(<SummaryPage token="t" orgName={orgName} />)
    let page = open('Çankaya Belediyesi')
    fireEvent.click(await screen.findByRole('button', { name: 'Not ekle' }))
    fireEvent.change(screen.getByLabelText('Not'), { target: { value: 'Kazı var' } })
    fireEvent.click(screen.getByRole('button', { name: 'Notu kaydet' }))
    expect(screen.getByRole('button', { name: 'Not: Kazı var' })).toBeTruthy()
    page.unmount()

    page = open('ASKİ')
    await screen.findByRole('button', { name: 'Not ekle' })
    expect(screen.queryByRole('button', { name: 'Not: Kazı var' })).toBeNull()
    page.unmount()

    open('Çankaya Belediyesi')
    fireEvent.click(await screen.findByRole('button', { name: 'Not: Kazı var' }))
    fireEvent.click(screen.getByRole('button', { name: 'Notu sil' }))
    expect(screen.queryByRole('button', { name: 'Not: Kazı var' })).toBeNull()
  })

  it('ihbar yoksa bunu söyler', async () => {
    vi.mocked(fetchPool).mockResolvedValue([])
    render(<SummaryPage token="t" />)
    expect(await screen.findByText('Şehrinizde henüz ihbar yok.')).toBeTruthy()
  })
})
