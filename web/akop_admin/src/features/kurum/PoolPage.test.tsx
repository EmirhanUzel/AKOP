import { fireEvent, render, screen, within } from '@testing-library/react'
import { describe, expect, it, vi } from 'vitest'
import { ApiError } from '../../core/api/http'
import { POOL_SAMPLE } from '../../test/poolSample'
import PoolPage from './PoolPage'
import { assignReport, changeDepartment } from './review'
import { acceptCandidate, decisionError, fetchPool, mergePool, relativeTime, resolveReport, sortByPriority, type Candidate, type PoolItem } from './pool'

// İş emri bölümü ReportWorkOrder.test.tsx'te
vi.mock('../work_orders/ReportWorkOrder', () => ({ default: () => null }))

// Ekran testleri örnek havuzla çalışır; Üstlen testte 409 döndürülebilsin diye vi.fn
vi.mock('./pool', async (importOriginal) => {
  const actual = await importOriginal<typeof import('./pool')>()
  return {
    ...actual,
    fetchPool: vi.fn(async () => actual.sortByPriority(POOL_SAMPLE)),
    acceptCandidate: vi.fn(async () => {}),
    rejectCandidate: vi.fn(async () => {}),
    resolveReport: vi.fn(async () => {}),
  }
})

// İnceleme işlemleri ReviewPage.test.tsx'te; burada istek atılmaz
vi.mock('./review', async (importOriginal) => ({
  ...(await importOriginal<typeof import('./review')>()),
  fetchReviewTools: vi.fn(async () => ({
    infoRequests: [],
    categories: [{ code: 'WASTE', name: 'Çöp ve temizlik', subcategories: [] }],
    departments: [{ id: 'd1', name: 'Fen İşleri Müdürlüğü', categoryCodes: [] }, { id: 'd2', name: 'Temizlik İşleri Müdürlüğü', categoryCodes: [] }],
  })),
  changeDepartment: vi.fn(async () => {}),
  assignReport: vi.fn(async () => {}),
}))

const UNIT = 'Fen İşleri Müdürlüğü'

const items = () => within(screen.getByRole('list')).getAllByRole('button').map((b) => b.querySelector('.pool-item-title')!.textContent)

describe('ihbar havuzu', () => {
  it('kuruma yönlendirilen yeni ihbar için bildirim gösterir, Göster yalnızca yönlendirilenleri listeler', async () => {
    render(<PoolPage token="t" />)
    expect((await screen.findByRole('status')).textContent).toContain('1 yeni ihbar')
    expect(items()).toHaveLength(6)

    fireEvent.click(screen.getByRole('button', { name: 'Göster' }))
    expect(items()).toEqual(['Okul önünde derin çukur', 'Konteyner taşmış', 'Asfaltta geniş çatlak'])
    expect((screen.getByLabelText('Yalnızca kurumumla ilgili olabilecekler') as HTMLInputElement).checked).toBe(true)
  })

  it('ihbar açılınca ayrıntısı görünür ve bildirimden düşer', async () => {
    render(<PoolPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    const detail = screen.getByRole('region', { name: 'Okul önünde derin çukur' })
    expect(detail.textContent).toContain('Yol hasarı · Çukur')
    expect(detail.textContent).toContain('Neden size gösteriliyor: Fen İşleri Müdürlüğü birimine yönlendirildi · Çankaya · Yol hasarı')
    expect(screen.queryByText(/yeni ihbar/)).toBeNull()

    fireEvent.click(within(detail).getByRole('button', { name: 'Kapat' }))
    expect(screen.queryByRole('region', { name: 'Okul önünde derin çukur' })).toBeNull()
  })

  it('benzer ihbar rozeti gösterir, ayrıntıda benzer ihbarları listeler', async () => {
    render(<PoolPage token="t" />)
    expect((await screen.findByRole('button', { name: /Okul önünde derin çukur/ })).textContent).toContain('+2 benzer ihbar')
    expect(screen.getByRole('button', { name: /Sokak lambası/ }).textContent).not.toContain('benzer ihbar')

    fireEvent.click(screen.getByRole('button', { name: /Okul önünde derin çukur/ }))
    const detail = screen.getByRole('region', { name: 'Okul önünde derin çukur' })
    expect(detail.textContent).toContain('Benzer ihbarlar (2)')
    expect(detail.textContent).toContain('8 m uzakta')
    expect(detail.textContent).toContain('%93 benzer')
  })

  it('kategori, durum ve arama birlikte süzer', async () => {
    render(<PoolPage token="t" />)
    await screen.findByText('Boru patlağı')
    fireEvent.change(screen.getByLabelText('Durum'), { target: { value: 'Pending' } })
    expect(items()).toEqual(['Boru patlağı', 'Okul önünde derin çukur', 'Sokak lambası yanmıyor'])
    fireEvent.change(screen.getByLabelText('Kategori'), { target: { value: 'WATER_LEAK' } })
    expect(items()).toEqual(['Boru patlağı'])
    fireEvent.change(screen.getByLabelText('İhbarlarda ara'), { target: { value: 'çukur' } })
    expect(screen.getByText('Bu filtrelere uyan ihbar yok.')).toBeTruthy()
  })

  it('varsayılan sıra önceliğe göre, öncelik filtresi süzer', async () => {
    render(<PoolPage token="t" />)
    await screen.findByText('Boru patlağı')
    expect(items()).toEqual([
      'Boru patlağı',
      'Okul önünde derin çukur',
      'Trafik ışığı arızalı',
      'Sokak lambası yanmıyor',
      'Konteyner taşmış',
      'Asfaltta geniş çatlak',
    ])
    expect(screen.getByRole('button', { name: /Boru patlağı/ }).querySelector('.pool-priority-Critical')?.textContent).toBe('Acil')

    fireEvent.change(screen.getByLabelText('Öncelik'), { target: { value: 'Critical' } })
    expect(items()).toEqual(['Boru patlağı'])
  })

  it('ayrıntıda öncelik gerekçeleri ve yönlendirilen birim görünür', async () => {
    render(<PoolPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    const detail = screen.getByRole('region', { name: 'Okul önünde derin çukur' })
    expect(detail.textContent).toContain('Neden bu öncelik?')
    expect(within(detail).getAllByRole('listitem').map((li) => li.textContent)).toContain('Trafiği engelliyor')
    expect(detail.textContent).toContain('45 / 100')
    expect(detail.textContent).toContain('Sorun ne büyüklükte?Büyük')
    expect(within(detail).getByRole('region', { name: 'İhbarın konumu' })).toBeTruthy()
    expect(detail.textContent).toContain('Yönlendirilen birimFen İşleri Müdürlüğü')
  })

  it('kurum görünümünde Üstlen, Reddet ve düzeltme yok; ihbar birime yönlendirilir', async () => {
    render(<PoolPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    const select = await screen.findByLabelText('Yeni birim')
    expect(screen.queryByRole('button', { name: 'Üstlen' })).toBeNull()
    expect(screen.queryByRole('button', { name: 'Reddet…' })).toBeNull()
    expect(screen.queryByText('Kategoriyi değiştir')).toBeNull()
    expect(screen.queryByText('Vatandaştan ek bilgi iste')).toBeNull()

    fireEvent.change(select, { target: { value: 'd2' } })
    fireEvent.click(screen.getByRole('button', { name: 'Yönlendir' }))
    expect(await screen.findByText('İhbar Temizlik İşleri Müdürlüğü birimine aktarıldı.')).toBeTruthy()
    expect(changeDepartment).toHaveBeenCalledWith('t', 'c-101', 'd2')
  })

  it('kurum hesabı sahipsiz ihbarı birime atar; başka kurumun üstlendiği ihbar atanamaz', async () => {
    render(<PoolPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: /Sokak lambası yanmıyor/ }))
    fireEvent.change(await screen.findByLabelText('Yeni birim'), { target: { value: 'd1' } })
    fireEvent.click(screen.getByRole('button', { name: 'Ata' }))
    expect(await screen.findByText('İhbar Fen İşleri Müdürlüğü birimine atandı.')).toBeTruthy()
    expect(assignReport).toHaveBeenCalledWith('t', 'r-102', 'd1')

    fireEvent.click(screen.getByRole('button', { name: /Asfaltta geniş çatlak/ }))
    await screen.findByText('Ankara Büyükşehir Belediyesi üstlendi.')
    expect(screen.queryByLabelText('Yeni birim')).toBeNull()
  })

  it('kurum hesabı birimin sayfasını yalnızca izler', async () => {
    render(<PoolPage token="t" unit={UNIT} oversight />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    expect(screen.getByText('Fen İşleri Müdürlüğü biriminin kararı bekleniyor.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Üstlen' })).toBeNull()
  })

  it('birim yalnızca kendi ihbarlarını görür', async () => {
    render(<PoolPage token="t" unit={UNIT} />)
    await screen.findByText('Okul önünde derin çukur')
    expect(items()).toEqual(POOL_SAMPLE.filter((r) => r.relevant && r.candidate?.departmentName === UNIT).map((r) => r.title))
  })

  it('bağlı ihbarların listesi gelmese de sayısı ve silinmediği yazar', async () => {
    const base = POOL_SAMPLE.find((r) => r.id === 'r-101')!
    vi.mocked(fetchPool).mockResolvedValueOnce([{ ...base, similarReports: [] }])
    render(<PoolPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    expect(screen.getByText(/Bu ihbara 2 ihbar daha bağlı/)).toBeTruthy()
  })

  it('Üstlen ihbarı devam edene çevirir', async () => {
    render(<PoolPage token="t" unit={UNIT} />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    fireEvent.click(screen.getByRole('button', { name: 'Üstlen' }))
    expect((await screen.findByRole('status')).textContent).toBe('Biriminiz bu ihbarı üstlendi.')
    expect(screen.getByRole('region', { name: 'Okul önünde derin çukur' }).textContent).toContain('DurumDevam eden')
  })

  it('ret gerekçesi en az 10 karakter olmadan gönderilemez', async () => {
    render(<PoolPage token="t" unit={UNIT} />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    fireEvent.click(screen.getByRole('button', { name: 'Reddet…' }))
    const send = screen.getByRole('button', { name: 'Reddet' }) as HTMLButtonElement
    expect(send.disabled).toBe(true)

    fireEvent.change(screen.getByLabelText('Ret gerekçesi'), { target: { value: '   kısa    ' } })
    expect(send.disabled).toBe(true)
    fireEvent.change(screen.getByLabelText('Ret gerekçesi'), { target: { value: 'Bölge kurumumuzun sorumluluğunda değil' } })
    expect(send.disabled).toBe(false)

    fireEvent.click(send)
    expect((await screen.findByRole('status')).textContent).toBe('Biriminiz bu ihbarı reddetti.')
    // Reddeden birim ihbar üzerinde işlem yapamaz; sunucu 404 döner
    expect(screen.queryByText('İnceleme işlemleri')).toBeNull()
  })

  it('başka kurum önce üstlendiyse (409) uyarı gösterir', async () => {
    vi.mocked(acceptCandidate).mockRejectedValueOnce(new ApiError(409, 'Bu ihbarı başka bir kurum üstlendi.'))
    render(<PoolPage token="t" unit={UNIT} />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    fireEvent.click(screen.getByRole('button', { name: 'Üstlen' }))
    expect((await screen.findByRole('alert')).textContent).toBe('Bu ihbarı başka bir kurum üstlendi.')
    expect(screen.getByRole('button', { name: 'Üstlen' })).toBeTruthy()
  })

  it('başka kurumun üstlendiği ihbarda kurumun adı yazar, karar düğmesi yok', async () => {
    render(<PoolPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: /Asfaltta geniş çatlak/ }))
    expect(screen.getByText('Ankara Büyükşehir Belediyesi üstlendi.')).toBeTruthy()
    expect(screen.queryByRole('button', { name: 'Üstlen' })).toBeNull()
  })

  it('üstlenilen ihbar birim sayfasında Çözüldü yapılır; kurum görünümünde düğme yoktur', async () => {
    const base = POOL_SAMPLE.find((r) => r.id === 'r-101')!
    const accepted = { ...base, status: 'InProgress' as const, candidate: { ...base.candidate!, status: 'Accepted' as const } }
    vi.mocked(fetchPool).mockResolvedValueOnce([accepted]).mockResolvedValueOnce([accepted])
    const oversight = render(<PoolPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    expect(screen.queryByRole('button', { name: 'Çözüldü' })).toBeNull()
    oversight.unmount()

    render(<PoolPage token="t" unit={UNIT} />)
    fireEvent.click(await screen.findByRole('button', { name: 'Çözüldü' }))
    expect(await screen.findByText('Biriminiz bu ihbarı çözdü.')).toBeTruthy()
    expect(resolveReport).toHaveBeenCalledWith('t', 'r-101')
    expect(screen.queryByRole('button', { name: 'Çözüldü' })).toBeNull()
  })

  it('fotoğrafı karşılaştırılamayan benzer ihbarda yüzde yazmaz', async () => {
    const base = POOL_SAMPLE.find((r) => r.id === 'r-101')!
    vi.mocked(fetchPool).mockResolvedValueOnce([{ ...base, similarReports: [{ ...base.similarReports[0], similarity: null }] }])
    render(<PoolPage token="t" />)
    fireEvent.click(await screen.findByRole('button', { name: /Okul önünde derin çukur/ }))
    const detail = screen.getByRole('region', { name: 'Okul önünde derin çukur' })
    expect(detail.textContent).toContain('8 m uzakta')
    expect(detail.textContent).not.toContain('%')
  })

  it('karar hatası mesajı', () => {
    expect(decisionError(new ApiError(409, 'Bu ihbarı zaten reddettiniz.'))).toBe('Bu ihbarı zaten reddettiniz.')
    expect(decisionError(new ApiError(400, 'Gerekçe en az 10 karakter olmalı.'))).toBe('Gerekçe en az 10 karakter olmalı.')
  })

  it('havuz ve adaylar reportId ile birleşir; aday olmayan ihbar ilgili sayılmaz', () => {
    const item = (id: string, score: number, district: string | null): PoolItem => ({
      id, title: null, description: '', categoryCode: 'ROAD_DAMAGE', subcategoryCode: 'POTHOLE',
      city: 'Ankara', district, locationDescription: null, latitude: 39.92, longitude: 32.85, answers: { SIZE: 'LARGE', ESKI_SORU: 'YES' }, status: 'Pending', createdAt: '2026-12-10T10:00:00Z',
      imageUrls: [], priority: { score, level: 'Low', label: 'Düşük', reasons: [] }, duplicateCount: 0, reporterCount: 1, similarReports: [],
    })
    const candidate: Candidate = {
      id: 'c1', reportId: 'a', departmentName: 'Fen İşleri Müdürlüğü', status: 'Proposed', proposedAt: '', acceptedByOrganizationName: null,
    }
    const categories = [{ code: 'ROAD_DAMAGE', name: 'Yol hasarı', subcategories: [{ code: 'POTHOLE', name: 'Çukur' }], questions: [{ code: 'SIZE', text: 'Sorun ne büyüklükte?', options: [{ code: 'LARGE', text: 'Büyük' }] }] }]

    const [b, a] = mergePool([item('a', 10, 'Çankaya'), item('b', 50, null)], [candidate], categories)
    expect(b).toMatchObject({ id: 'b', relevant: false, relevanceReason: null, candidate: null, title: 'Yol hasarı' })
    expect(a).toMatchObject({
      id: 'a',
      relevant: true,
      relevanceReason: 'Fen İşleri Müdürlüğü birimine yönlendirildi · Çankaya · Yol hasarı',
      subcategoryName: 'Çukur',
      answers: [{ question: 'Sorun ne büyüklükte?', answer: 'Büyük' }],
      candidate,
    })

    const [withdrawn] = mergePool([item('a', 10, 'Çankaya')], [{ ...candidate, status: 'Withdrawn' }], categories)
    expect(withdrawn).toMatchObject({ relevant: false, relevanceReason: null })
  })

  it('öncelik sıralaması: yüksek puan önce, eşitlikte yeni ihbar önce', () => {
    const r = (id: string, score: number, createdAt: string) => ({ id, createdAt, priority: { score, level: 'Low' as const, label: '', reasons: [] } })
    const sorted = sortByPriority([r('eski', 40, '2026-12-01'), r('dusuk', 5, '2026-12-09'), r('yeni', 40, '2026-12-08')])
    expect(sorted.map((x) => x.id)).toEqual(['yeni', 'eski', 'dusuk'])
  })

  it('göreli zaman', () => {
    const now = Date.parse('2026-11-11T12:00:00Z')
    expect(relativeTime('2026-11-11T11:59:30Z', now)).toBe('Az önce')
    expect(relativeTime('2026-11-11T11:55:00Z', now)).toBe('5 dk önce')
    expect(relativeTime('2026-11-11T09:00:00Z', now)).toBe('3 saat önce')
    expect(relativeTime('2026-11-09T12:00:00Z', now)).toBe('2 gün önce')
  })
})
