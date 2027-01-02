import { fireEvent, render, screen, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockFetch } from '../../test/mockFetch'
import type { Candidate } from './pool'
import type { InfoRequest, ReviewItem, ReviewReasonCode } from './review'
import ReviewPage from './ReviewPage'

const CATEGORIES = [
  { code: 'ROAD_DAMAGE', name: 'Yol hasarı', subcategories: [{ code: 'POTHOLE', name: 'Çukur' }] },
  { code: 'WASTE', name: 'Çöp ve temizlik', subcategories: [{ code: 'OVERFLOWING_BIN', name: 'Taşan konteyner' }] },
]
const DEPARTMENTS = [
  { id: 'd1', name: 'Fen İşleri Müdürlüğü', categoryCodes: ['ROAD_DAMAGE'] },
  { id: 'd2', name: 'Temizlik İşleri Müdürlüğü', categoryCodes: ['WASTE'] },
]

const item = (id: string, title: string, score: number, reasons: ReviewReasonCode[], extra: Partial<ReviewItem> = {}): ReviewItem => ({
  id, title, description: '', categoryCode: 'ROAD_DAMAGE', subcategoryCode: 'POTHOLE', city: 'Ankara', district: 'Çankaya',
  locationDescription: null, latitude: 39.92, longitude: 32.85, answers: {}, status: 'Pending', createdAt: '2026-12-15T10:00:00Z', imageUrls: [], duplicateCount: 0, reporterCount: 1, similarReports: [],
  priority: { score, level: 'Medium', label: 'Orta', reasons: [] },
  reasons: reasons.map((code) => ({ code, label: code })), routing: null, possibleDuplicates: [],
  ...extra,
})

const CUKUR = item('a', 'Çukur', 30, ['PossibleDuplicate'], { possibleDuplicates: [{ id: 'b', distanceMeters: 42, createdAt: '2026-12-14T10:00:00Z' }] })
const USTLENILEN = item('c', 'Üstlenilmiş çukur', 10, [], { status: 'InProgress' })
const CATLAK = item('b', 'Yol çökmesi', 20, ['Unrouted', 'PossibleDuplicate'])

let queue: ReviewItem[]
let candidates: Candidate[]
let infoRequests: InfoRequest[]
const sent: Record<string, unknown> = {}

/** POST gövdesini saklar, kuyruğu [next] yapar ve [json] döner. */
const onPost = (name: string, json: unknown, next?: () => void) => (init: RequestInit) => {
  sent[name] = init.body ? JSON.parse(init.body as string) : null
  next?.()
  return { json }
}

/** Varsayılan birim hesabıdır; [unit] boşsa kurum hesabı. */
function setup(routes: Parameters<typeof mockFetch>[0] = {}, unit = 'Fen İşleri Müdürlüğü') {
  const tools = Object.fromEntries(['a', 'b'].map((id) => [`GET /report/api/Reports/${id}/info-requests`, () => ({ json: infoRequests })]))
  mockFetch({
    'GET /report/api/Reports/review-queue': () => ({ json: queue }),
    'GET /report/api/Reports/pool': () => ({ json: [...queue, USTLENILEN] }),
    'GET /routing/api/Candidates/mine': () => ({ json: candidates }),
    'GET /report/api/Reports/categories': { json: CATEGORIES },
    'GET /institution/api/Organizations/me/departments': { json: DEPARTMENTS },
    ...tools,
    ...routes,
  })
  render(<ReviewPage token="t" unit={unit} />)
}

const open = async (title: RegExp) => fireEvent.click(await screen.findByRole('button', { name: title }))

beforeEach(() => {
  queue = [CATLAK, CUKUR]
  candidates = [{ id: 'c1', reportId: 'a', departmentName: 'Fen İşleri Müdürlüğü', status: 'Proposed', proposedAt: '', acceptedByOrganizationName: null }]
  infoRequests = []
  vi.stubGlobal('URL', Object.assign(URL, { createObjectURL: () => 'blob:foto', revokeObjectURL: () => {} }))
})

describe('manuel inceleme', () => {
  it('kurum hesabı bütün kuyruğu görür: öncelik sırasında listeler, nedene göre süzer', async () => {
    setup({}, '')
    await screen.findByRole('button', { name: 'Tümü (2)' })
    const titles = () => [...document.querySelectorAll('.pool-item-title')].map((x) => x.textContent)
    expect(titles()).toEqual(['Çukur', 'Yol çökmesi'])
    fireEvent.click(screen.getByRole('button', { name: 'Yönlendirilemedi (1)' }))
    expect(titles()).toEqual(['Yol çökmesi'])
  })

  it('başka birimin ihbarı bu birimin incelemesinde görünmez', async () => {
    candidates = [...candidates, { ...candidates[0], id: 'c2', reportId: 'b', departmentName: 'Temizlik İşleri Müdürlüğü' }]
    setup()
    expect(await screen.findByRole('button', { name: 'Tümü (1)' })).toBeTruthy()
    expect(document.querySelector('.pool-item-title')?.textContent).toBe('Çukur')
  })

  it('servis kapalıysa sunucunun mesajını gösterir', async () => {
    setup({ 'GET /report/api/Reports/review-queue': { status: 503, text: 'Yönlendirme servisine ulaşılamadı; kuyruk oluşturulamadı.' } })
    expect((await screen.findByRole('alert')).textContent).toContain('kuyruk oluşturulamadı')
  })

  it('birleştirir, ana ihbarı açar ve geri alabilir', async () => {
    candidates = [...candidates, { ...candidates[0], id: 'c2', reportId: 'b' }]
    setup({
      'POST /report/api/Reports/a/merge': onPost('merge', { rootReportId: 'b', reportCount: 2 }, () => (queue = [CATLAK])),
      'POST /report/api/Reports/a/unlink': onPost('unlink', { rootReportId: 'a', reportCount: 1 }, () => (queue = [CATLAK, CUKUR])),
    })
    await open(/Çukur/)
    const detail = screen.getByRole('region', { name: 'Çukur' })
    expect(detail.textContent).toContain('42 m uzakta')
    expect(detail.querySelector('.pool-similar-title')?.textContent).toBe('Yol çökmesi')

    fireEvent.click(within(detail).getByRole('button', { name: 'Birleştir' }))
    expect((await screen.findByText(/birleştirildi/)).textContent).toContain('2 ihbar')
    expect(sent.merge).toEqual({ targetReportId: 'b' })
    expect(await screen.findByRole('region', { name: 'Yol çökmesi' })).toBeTruthy()

    fireEvent.click(screen.getByRole('button', { name: 'Geri al' }))
    expect(await screen.findByText(/Birleştirme geri alındı/)).toBeTruthy()
    expect(await screen.findByRole('region', { name: 'Çukur' })).toBeTruthy()
  })

  it('kuyrukta olmayan (üstlenilmiş) aday da başlığıyla görünür', async () => {
    queue = [{ ...CUKUR, possibleDuplicates: [{ id: 'c', distanceMeters: 61, createdAt: '2026-12-14T10:00:00Z' }] }]
    setup()
    await open(/Çukur/)
    expect(document.querySelector('.pool-similar-title')?.textContent).toBe('Üstlenilmiş çukur')
  })

  it('birleştirme reddedilirse (409) nedenini gösterir', async () => {
    setup({ 'POST /report/api/Reports/a/merge': { status: 409, text: 'Bu ihbarı ASKİ üstlendi; başka bir ihbarla birleştirilemez.' } })
    await open(/Çukur/)
    fireEvent.click(screen.getByRole('button', { name: 'Birleştir' }))
    expect((await screen.findByRole('alert')).textContent).toContain('ASKİ üstlendi')
  })

  it('kategori değiştirir: alt kategori yeni kategoriden gelir, sonuç yönlendirmeyi söyler', async () => {
    setup({
      'POST /report/api/Reports/a/category': onPost('category', {
        routing: { state: 'Proposed', organizations: [{ name: 'Çankaya Belediyesi', departmentName: 'Temizlik İşleri', status: 'Proposed' }] },
      }),
    })
    await open(/Çukur/)
    const save = await screen.findByText('Kategoriyi kaydet') as HTMLButtonElement
    expect(save.disabled).toBe(true)
    fireEvent.change(screen.getByLabelText('Yeni kategori'), { target: { value: 'WASTE' } })
    fireEvent.change(screen.getByLabelText('Alt kategori'), { target: { value: 'OVERFLOWING_BIN' } })
    fireEvent.click(save)
    expect((await screen.findByText(/olarak kaydedildi/)).textContent).toContain('Yönlendirilen kurum: Çankaya Belediyesi.')
    expect(sent.category).toEqual({ categoryCode: 'WASTE', subcategoryCode: 'OVERFLOWING_BIN' })
  })

  it('kurum hesabı ihbarı dağıtır: birimdeki ihbarı aktarır, sahipsiz ihbarı atar', async () => {
    setup({
      'POST /routing/api/Candidates/c1/department': onPost('department', {}),
      'POST /report/api/Reports/b/assign': onPost('assign', {}),
    }, '')
    await open(/Çukur/)
    const select = await screen.findByLabelText('Yeni birim') as HTMLSelectElement
    expect([...select.options].map((o) => o.text)).toEqual(['Birim seçin', 'Temizlik İşleri Müdürlüğü'])
    fireEvent.change(select, { target: { value: 'd2' } })
    fireEvent.click(screen.getByRole('button', { name: 'Yönlendir' }))
    expect(await screen.findByText('İhbar Temizlik İşleri Müdürlüğü birimine aktarıldı.')).toBeTruthy()
    expect(sent.department).toEqual({ departmentId: 'd2' })

    // Başka ihbar açılınca öncekinin bölümleri kalmaz
    await open(/Yol çökmesi/)
    const detail = screen.getByRole('region', { name: 'Yol çökmesi' })
    expect(detail.querySelectorAll('.review-summary')).toHaveLength(1)
    expect(within(detail).queryByText(/42 m uzakta/)).toBeNull()
    fireEvent.change(await within(detail).findByLabelText('Yeni birim'), { target: { value: 'd1' } })
    fireEvent.click(within(detail).getByRole('button', { name: 'Ata' }))
    expect(await screen.findByText('İhbar Fen İşleri Müdürlüğü birimine atandı.')).toBeTruthy()
    expect(sent.assign).toEqual({ departmentId: 'd1' })
  })

  it('işlemler role göre ayrılır: birleştirme ve düzeltme birimde, dağıtma kurumda', async () => {
    setup({}, '')
    await open(/Çukur/)
    await screen.findByLabelText('Yeni birim')
    for (const name of ['Üstlen', 'Birleştir']) expect(screen.queryByRole('button', { name })).toBeNull()
    expect(screen.queryByText('Kategoriyi değiştir')).toBeNull()
  })

  it('birim hesabında birim değiştirme yoktur', async () => {
    setup()
    await open(/Çukur/)
    await screen.findByText('Kategoriyi değiştir')
    expect(screen.queryByLabelText('Yeni birim')).toBeNull()
  })

  it('ek bilgi ister: en az 10 karakter, sonra form kapanıp yanıt beklenir', async () => {
    const created = { id: 'i1', question: 'Yakından fotoğraf ekler misiniz?', organizationName: 'Çankaya Belediyesi', createdAt: new Date().toISOString(), status: 'Open', answer: null, answeredAt: null, answerImageUrls: [] }
    setup({ 'POST /report/api/Reports/a/info-requests': onPost('info', created) })
    await open(/Çukur/)
    const send = await screen.findByText('Talebi gönder') as HTMLButtonElement
    fireEvent.change(screen.getByLabelText('Soru'), { target: { value: '  kısa    ' } })
    expect(send.disabled).toBe(true)
    fireEvent.change(screen.getByLabelText('Soru'), { target: { value: created.question } })
    fireEvent.click(send)
    expect(await screen.findByText(/Vatandaşın yanıtı bekleniyor/)).toBeTruthy()
    expect(sent.info).toEqual({ question: created.question })
    expect(screen.queryByText('Vatandaştan ek bilgi iste')).toBeNull()
  })

  it('yanıtı ve JWT ile alınan fotoğrafını gösterir', async () => {
    infoRequests = [{ id: 'i1', question: 'Derinliği ne kadar?', organizationName: 'Çankaya Belediyesi', createdAt: '2026-12-16T10:00:00Z', status: 'Answered', answer: 'Yaklaşık 20 cm', answeredAt: '2026-12-17T10:00:00Z', answerImageUrls: ['/api/Reports/pool/a/images/f1'] }]
    let auth: string | null = null
    setup({
      'GET /report/api/Reports/pool/a/images/f1': (init) => {
        auth = new Headers(init.headers).get('Authorization')
        return { text: 'resim' }
      },
    })
    await open(/Çukur/)
    expect(await screen.findByText(/Yaklaşık 20 cm/)).toBeTruthy()
    expect((await screen.findByAltText('Yanıt fotoğrafı 1') as HTMLImageElement).src).toBe('blob:foto')
    expect(auth).toBe('Bearer t')
  })

  it('yönlendirilemeyen ihbarı yeniden yönlendirir', async () => {
    setup({ 'POST /report/api/Reports/b/reroute': onPost('reroute', { state: 'Unrouted', organizations: [] }) }, '')
    await open(/Yol çökmesi/)
    fireEvent.click(screen.getByRole('button', { name: 'Yeniden yönlendir' }))
    expect(await screen.findByText('Bu kategori ve konum için değerlendirecek kurum bulunamadı.')).toBeTruthy()
  })

  it('üstlenilen ihbar kuyruktan düşer', async () => {
    setup({ 'POST /routing/api/Candidates/c1/accept': onPost('accept', {}, () => (queue = [CATLAK])) })
    await open(/Çukur/)
    fireEvent.click(screen.getByRole('button', { name: 'Üstlen' }))
    expect(await screen.findByText('Kararınız kaydedildi.')).toBeTruthy()
    expect(await screen.findByText('İnceleme bekleyen ihbar yok.')).toBeTruthy()
    expect(screen.queryByRole('region', { name: 'Çukur' })).toBeNull()
  })
})
