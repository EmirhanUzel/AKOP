import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { POOL_SAMPLE } from '../../test/poolSample'
import { fetchPool } from './pool'
import { deleteNote, fetchNotes, saveNote } from './mapNotes'
import SummaryPage from './SummaryPage'

vi.mock('./pool', async (importOriginal) => ({ ...(await importOriginal<typeof import('./pool')>()), fetchPool: vi.fn() }))
vi.mock('./mapNotes', async (importOriginal) => ({
  ...(await importOriginal<typeof import('./mapNotes')>()),
  fetchNotes: vi.fn(async () => []),
  saveNote: vi.fn(),
  deleteNote: vi.fn(),
}))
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

  it('haritaya not eklenir, sunucuya kaydedilir ve silinir', async () => {
    vi.mocked(saveNote).mockImplementation(async (_token, note) => ({ ...note, id: 'n1' }))
    render(<SummaryPage token="t" />)
    const add = await screen.findByRole('button', { name: 'Not ekle' })
    await waitFor(() => expect(add).toHaveProperty('disabled', false))
    fireEvent.click(add)
    fireEvent.change(screen.getByLabelText('Not'), { target: { value: ' Kazı var ' } })
    fireEvent.click(screen.getByRole('button', { name: 'Notu kaydet' }))
    fireEvent.click(await screen.findByRole('button', { name: 'Not: Kazı var' }))
    expect(vi.mocked(saveNote).mock.calls[0][1]).toMatchObject({ id: '', text: 'Kazı var' })

    fireEvent.click(screen.getByRole('button', { name: 'Notu sil' }))
    await screen.findByRole('button', { name: 'Not ekle' })
    expect(deleteNote).toHaveBeenCalledWith('t', 'n1')
    expect(screen.queryByRole('button', { name: 'Not: Kazı var' })).toBeNull()
  })

  it('not kaydedilemezse nedeni yazar, yazılan metin kaybolmaz', async () => {
    vi.mocked(fetchNotes).mockResolvedValueOnce([{ id: 'n1', latitude: 39.9, longitude: 32.8, text: 'Eski not' }])
    vi.mocked(saveNote).mockRejectedValue(new Error('Not bulunamadı.'))
    render(<SummaryPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: 'Not: Eski not' }))
    fireEvent.change(screen.getByLabelText('Not'), { target: { value: 'Yeni metin' } })
    fireEvent.click(screen.getByRole('button', { name: 'Notu kaydet' }))
    expect((await screen.findByRole('alert')).textContent).toBe('Not bulunamadı.')
    expect(screen.getByLabelText('Not')).toHaveProperty('value', 'Yeni metin')
  })

  it('ihbar yoksa bunu söyler', async () => {
    vi.mocked(fetchPool).mockResolvedValue([])
    render(<SummaryPage token="t" />)
    expect(await screen.findByText('Şehrinizde henüz ihbar yok.')).toBeTruthy()
  })
})
