import { act, fireEvent, render, screen, waitFor } from '@testing-library/react'
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest'
import App from './App'
import { mockFetch } from './test/mockFetch'

const POOL = 'GET /report/api/Reports/pool'
const REFRESH = 'POST /identity/api/Auth/refresh'
const LOGOUT = 'POST /identity/api/Auth/logout'

const report = (id: string, title: string) => ({
  id, title, description: '', categoryCode: 'ROAD_DAMAGE', subcategoryCode: null, city: 'Ankara', district: null, locationDescription: null, latitude: 39.92, longitude: 32.85, answers: {},
  status: 'Pending', createdAt: '2026-12-15T10:00:00Z', imageUrls: [], duplicateCount: 0, similarReports: [],
  priority: { score: 10, level: 'Low', label: 'Düşük', reasons: [] },
})
const routes = {
  [POOL]: { json: [report('a', 'Çukur'), report('b', 'Çatlak')] },
  'GET /report/api/Reports/categories': { json: [{ code: 'ROAD_DAMAGE', name: 'Yol hasarı' }] },
  'GET /routing/api/Candidates/mine': { json: [] },
  'GET /institution/api/Organizations/me': { json: { name: 'ASKİ', organizationTypeName: 'Su', city: 'Ankara', district: null, profileInfo: null, createdAt: '2026-10-30T10:00:00Z' } },
  'GET /institution/api/Organizations/me/departments': { json: [] },
  'GET /report/api/Reports/a/info-requests': { json: [] },
}
const saved = () => JSON.parse(sessionStorage.getItem('akop_session')!)
const calls = (mock: ReturnType<typeof mockFetch>, key: string) => mock.mock.calls.filter(([url, init]) => `${init?.method ?? 'GET'} ${url}` === key)
/** Yalnızca [good] token'ını kabul eden havuz. */
const poolFor = (good: string) => (init: RequestInit) =>
  new Headers(init.headers).get('Authorization') === `Bearer ${good}` ? routes[POOL] : { status: 401 }

beforeEach(() => {
  sessionStorage.setItem('akop_session', JSON.stringify({ token: 'eski', role: 'OrgManager', refreshToken: 'r1' }))
  window.history.replaceState({}, '', '/?sekme=pool')
})
afterEach(() => vi.useRealTimers())

describe('F5 gerekmeden güncel veri', () => {
  it('yeni ihbar 30 saniye içinde kendiliğinden listeye düşer', async () => {
    vi.useFakeTimers({ shouldAdvanceTime: true })
    let list = [report('a', 'Çukur')]
    mockFetch({ ...routes, [POOL]: () => ({ json: list }) })
    render(<App />)
    await screen.findByText('Çukur')
    list = [...list, report('n', 'Yeni ihbar')]
    await act(() => vi.advanceTimersByTimeAsync(30_000))
    expect(await screen.findByText('Yeni ihbar')).toBeTruthy()
  })

  it('pencereye dönünce hemen yenilenir', async () => {
    let list = [report('a', 'Çukur')]
    mockFetch({ ...routes, [POOL]: () => ({ json: list }) })
    render(<App />)
    await screen.findByText('Çukur')
    list = [...list, report('n', 'Yeni ihbar')]
    fireEvent.focus(window)
    expect(await screen.findByText('Yeni ihbar')).toBeTruthy()
  })

  it('servis düzelince Tekrar dene hatayı kaldırır; sonraki hatada eldeki liste kalır', async () => {
    let up = false
    mockFetch({ ...routes, [POOL]: () => (up ? routes[POOL] : { status: 502 }) })
    render(<App />)
    expect((await screen.findByRole('alert')).textContent).toBe('İhbarlar yüklenemedi.')
    up = true
    fireEvent.click(screen.getByRole('button', { name: 'Tekrar dene' }))
    expect(await screen.findByText('Çukur')).toBeTruthy()
    expect(screen.queryByRole('alert')).toBeNull()

    up = false
    fireEvent.focus(window)
    expect(await screen.findByRole('alert')).toBeTruthy()
    expect(screen.getByText('Çukur')).toBeTruthy()
  })
})

describe('sayfa yenilenince yer korunur', () => {
  it('sekme, süzgeç ve açık ihbar adresten gelir', async () => {
    mockFetch(routes)
    const first = render(<App />)
    fireEvent.click(await screen.findByRole('button', { name: /Çukur/ }))
    fireEvent.change(screen.getByLabelText('Durum'), { target: { value: 'Pending' } })
    first.unmount()

    render(<App />)
    expect(await screen.findByRole('region', { name: 'Çukur' })).toBeTruthy()
    expect((screen.getByLabelText('Durum') as HTMLSelectElement).value).toBe('Pending')

    fireEvent.click(screen.getByRole('button', { name: 'Kurumum' }))
    expect(window.location.search).toBe('?sekme=org')
    expect(screen.getByRole('heading', { level: 1 }).textContent).toBe('Kurumum')
  })

  it('adresteki geçersiz süzgeç listeyi boşaltmaz', async () => {
    window.history.replaceState({}, '', '/?sekme=pool&durum=yok&kategori=yok')
    mockFetch(routes)
    render(<App />)
    expect(await screen.findByText('Çukur')).toBeTruthy()
  })
})

describe('oturum yenileme', () => {
  it('süresi dolan oturumu bir kez yeniler, istekleri yeni token ile tekrarlar', async () => {
    const fetchMock = mockFetch({
      ...routes,
      [POOL]: poolFor('yeni'),
      'GET /routing/api/Candidates/mine': (init) => (new Headers(init.headers).get('Authorization') === 'Bearer yeni' ? { json: [] } : { status: 401 }),
      [REFRESH]: { json: { accessToken: 'yeni', role: 'OrgManager', refreshToken: 'r2' } },
    })
    render(<App />)
    expect(await screen.findByText('Çukur')).toBeTruthy()
    expect(calls(fetchMock, REFRESH)).toHaveLength(1)
    expect(JSON.parse(calls(fetchMock, REFRESH)[0][1]!.body as string)).toEqual({ refreshToken: 'r1' })
    expect(saved()).toEqual({ token: 'yeni', role: 'OrgManager', refreshToken: 'r2' })
  })

  it('refresh token da geçersizse girişe döner', async () => {
    mockFetch({ ...routes, [POOL]: { status: 401 }, [REFRESH]: { status: 401 }, [LOGOUT]: { status: 204 } })
    render(<App />)
    expect(await screen.findByRole('heading', { name: 'Kurum girişi' })).toBeTruthy()
  })

  it('yenileme sırasında sunucuya ulaşılamazsa oturum düşmez', async () => {
    mockFetch({ ...routes, [POOL]: { status: 401 }, [REFRESH]: { status: 502 } })
    render(<App />)
    expect(await screen.findByRole('alert')).toBeTruthy()
    expect(saved().refreshToken).toBe('r1')
  })

  it('çıkış refresh token\'ı iptal eder, önbelleği ve adresi temizler', async () => {
    const fetchMock = mockFetch({ ...routes, [LOGOUT]: { status: 204 } })
    window.history.replaceState({}, '', '/?sekme=pool&durum=Pending')
    render(<App />)
    await screen.findByText('Çukur')
    fireEvent.click(screen.getByRole('button', { name: 'Çıkış yap' }))
    await waitFor(() => expect(calls(fetchMock, LOGOUT)).toHaveLength(1))
    expect(JSON.parse(calls(fetchMock, LOGOUT)[0][1]!.body as string)).toEqual({ refreshToken: 'r1' })
    expect(window.location.search).toBe('')

    // Aynı sekmede giren başka kurum öncekinin listesini görmez
    mockFetch({ ...routes, [POOL]: { status: 502 }, 'POST /identity/api/Auth/login': { json: { accessToken: 't2', role: 'OrgManager', refreshToken: 'x' } } })
    fireEvent.change(screen.getByLabelText('E-posta'), { target: { value: 'b@akop.test' } })
    fireEvent.change(screen.getByLabelText('Şifre'), { target: { value: 'Gizli123!' } })
    fireEvent.click(screen.getByRole('button', { name: 'Giriş yap' }))
    expect(await screen.findByRole('alert')).toBeTruthy()
    expect(screen.queryByText('Çukur')).toBeNull()
  })
})
