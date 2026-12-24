import { fireEvent, render, screen, waitFor, within } from '@testing-library/react'
import { beforeEach, describe, expect, it, vi } from 'vitest'
import { mockFetch } from '../../test/mockFetch'
import OrganizationsPage from './OrganizationsPage'

const ORGS = 'GET /institution/api/Organizations'
const TYPES = 'GET /institution/api/OrganizationTypes'
const NEW_ORG = 'POST /institution/api/Organizations'
const NEW_MANAGER = 'POST /identity/api/Users/institution'

const types = [{ id: 1, name: 'Belediye' }, { id: 2, name: 'Su İdaresi' }]
const orgs = [
  { id: 'org-1', name: 'Çankaya Belediyesi', organizationTypeName: 'Belediye', city: 'Ankara', profileInfo: null, createdAt: '2026-10-29T10:00:00Z' },
  { id: 'org-2', name: 'ASKİ', organizationTypeName: 'Su İdaresi', city: 'Ankara', profileInfo: 'Su işleri', createdAt: '2026-10-30T10:00:00Z' },
]

async function renderPage(extra: Parameters<typeof mockFetch>[0] = {}) {
  const fetchMock = mockFetch({ [ORGS]: { json: orgs }, [TYPES]: { json: types }, ...extra })
  const onSignOut = vi.fn()
  render(<OrganizationsPage token="tok" onSignOut={onSignOut} />)
  await screen.findByText('Çankaya Belediyesi')
  return { fetchMock, onSignOut }
}

// Süzgeçler adreste durur; önceki testinki kalmasın
beforeEach(() => window.history.replaceState(null, '', '/admin'))

const openAddForm = () => fireEvent.click(screen.getByRole('button', { name: 'Kurum ekle' }))
const rowNames = () => screen.getAllByRole('row').slice(1).map((r) => r.querySelector('td')!.firstChild!.textContent)

function openManagerForm(orgName: string) {
  const row = screen.getByText(orgName).closest('tr')!
  fireEvent.click(within(row).getByRole('button', { name: 'Yönetici ekle' }))
}

function fillManager(values: { first?: string; last?: string; email?: string; password?: string }) {
  const set = (label: string, value = '') => fireEvent.change(screen.getByLabelText(label), { target: { value } })
  set('Ad', values.first)
  set('Soyad', values.last)
  set('E-posta', values.email)
  set('Geçici şifre', values.password)
}

const submitManager = () => fireEvent.click(screen.getAllByRole('button', { name: 'Yönetici ekle' }).find((b) => (b as HTMLButtonElement).type === 'submit')!)

describe('kurum yöneticisi ekleme', () => {
  it('satırdaki butona basınca o kurumun formu açılır, başka kuruma geçince form temizlenir', async () => {
    await renderPage()
    openManagerForm('Çankaya Belediyesi')
    expect(screen.getByRole('heading', { name: 'Yönetici ekle: Çankaya Belediyesi' })).toBeTruthy()
    fireEvent.change(screen.getByLabelText('Ad'), { target: { value: 'Ayşe' } })

    openManagerForm('ASKİ')
    expect(screen.getByRole('heading', { name: 'Yönetici ekle: ASKİ' })).toBeTruthy()
    expect((screen.getByLabelText('Ad') as HTMLInputElement).value).toBe('')
  })

  it('Vazgeç formu kapatır', async () => {
    await renderPage()
    openManagerForm('ASKİ')
    fireEvent.click(screen.getByRole('button', { name: 'Vazgeç' }))
    expect(screen.queryByLabelText('Geçici şifre')).toBeNull()
  })

  it('boş formda dört alan hatasını gösterir ve istek atmaz', async () => {
    const { fetchMock } = await renderPage()
    openManagerForm('ASKİ')
    submitManager()
    for (const text of ['Ad zorunludur.', 'Soyad zorunludur.', 'E-posta zorunludur.', 'Şifre zorunludur.']) {
      expect(screen.getByText(text)).toBeTruthy()
    }
    expect(fetchMock.mock.calls.some(([, init]) => init?.method === 'POST')).toBe(false)
  })

  it('doğru gövdeyi gönderir (OrgManager rolü, satırdaki kurumun kimliği) ve başarı uyarısı gösterir', async () => {
    const { fetchMock } = await renderPage({ [NEW_MANAGER]: { status: 201, text: 'Kurum kullanıcısı oluşturuldu.' } })
    openManagerForm('ASKİ')
    fillManager({ first: 'Ayşe', last: 'Demir', email: 'ayse@aski.test', password: 'Gizli123!' })
    submitManager()

    expect((await screen.findByRole('status')).textContent).toBe('ASKİ için yönetici hesabı oluşturuldu.')
    expect(screen.queryByLabelText('Geçici şifre')).toBeNull()
    const call = fetchMock.mock.calls.find(([url]) => url === '/identity/api/Users/institution')!
    expect(JSON.parse(call[1]!.body as string)).toEqual({
      firstName: 'Ayşe',
      lastName: 'Demir',
      email: 'ayse@aski.test',
      password: 'Gizli123!',
      institutionId: 'org-2',
      role: 'OrgManager',
    })
    expect((call[1]!.headers as Headers).get('Authorization')).toBe('Bearer tok')
  })

  it('Identity hata dizisini tek mesaj olarak gösterir ve formu açık bırakır', async () => {
    await renderPage({
      [NEW_MANAGER]: {
        status: 400,
        json: [{ code: 'DuplicateEmail', description: 'Bu e-posta adresi zaten kayıtlı.' }],
      },
    })
    openManagerForm('ASKİ')
    fillManager({ first: 'Ayşe', last: 'Demir', email: 'ayse@aski.test', password: 'Gizli123!' })
    submitManager()

    await waitFor(() => expect(screen.getByRole('alert').textContent).toBe('Bu e-posta adresi zaten kayıtlı.'))
    expect(screen.getByLabelText('Geçici şifre')).toBeTruthy()
  })

  it('token geçersizse (401) çıkış yapılır', async () => {
    const { onSignOut } = await renderPage({ [NEW_MANAGER]: { status: 401 } })
    openManagerForm('ASKİ')
    fillManager({ first: 'Ayşe', last: 'Demir', email: 'ayse@aski.test', password: 'Gizli123!' })
    submitManager()
    await waitFor(() => expect(onSignOut).toHaveBeenCalled())
  })
})

describe('kurum ekleme', () => {
  it('boş formda hataları gösterir, doluyken istek atar ve yeni kurumu listenin başına koyar', async () => {
    const { fetchMock } = await renderPage({
      [NEW_ORG]: {
        status: 201,
        json: { id: 'org-3', name: 'İzmir Belediyesi', organizationTypeName: 'Belediye', city: 'İzmir', district: 'Konak', profileInfo: null, createdAt: '2026-11-01T10:00:00Z' },
      },
    })
    expect(screen.queryByLabelText('Kurum adı')).toBeNull() // form istenince açılır
    fireEvent.change(screen.getByLabelText('Şehre göre süz'), { target: { value: 'Ankara' } })
    openAddForm()
    const submit = screen.getByRole('button', { name: 'Kurum ekle' })
    fireEvent.click(submit)
    expect(screen.getByText('Kurum adı zorunludur.')).toBeTruthy()
    expect(screen.getByText('Kurum türü seçin.')).toBeTruthy()
    expect(screen.getByText('Şehir zorunludur.')).toBeTruthy()

    fireEvent.change(screen.getByLabelText('Kurum adı'), { target: { value: 'İzmir Belediyesi' } })
    fireEvent.change(screen.getByLabelText('Şehir'), { target: { value: 'izmir' } })
    fireEvent.change(screen.getByLabelText('İlçe (isteğe bağlı)'), { target: { value: ' Konak ' } })
    fireEvent.change(screen.getByLabelText('Kurum türü'), { target: { value: '1' } })
    fireEvent.click(submit)

    const rows = await waitFor(() => {
      const r = screen.getAllByRole('row')
      expect(r[1].textContent).toContain('İzmir Belediyesi')
      return r
    })
    expect(rows).toHaveLength(4) // Ankara süzgeci kalktı
    expect(screen.queryByLabelText('Kurum adı')).toBeNull()
    expect(screen.getByRole('status').textContent).toBe('İzmir Belediyesi eklendi.')
    expect(rows[1].textContent).toContain('İzmir / Konak')
    const post = fetchMock.mock.calls.find(([url, init]) => url === '/institution/api/Organizations' && init?.method === 'POST')!
    expect(JSON.parse(post[1]!.body as string)).toMatchObject({ name: 'İzmir Belediyesi', organizationTypeId: 1, city: 'izmir', district: 'Konak' })
  })
})

describe('kurum türü seçimi', () => {
  it('yeni tür alanı yalnızca listedeki "Yeni tür ekle" seçilince açılır, eklenen tür seçili gelir', async () => {
    const { fetchMock } = await renderPage({ 'POST /institution/api/OrganizationTypes': { status: 201, json: { id: 3, name: 'Elektrik' } } })
    openAddForm()
    expect(screen.queryByLabelText('Yeni kurum türü adı')).toBeNull()

    fireEvent.change(screen.getByLabelText('Kurum türü'), { target: { value: '__new__' } })
    fireEvent.change(screen.getByLabelText('Yeni kurum türü adı'), { target: { value: 'Elektrik' } })
    fireEvent.click(screen.getByRole('button', { name: 'Tür ekle' }))

    await waitFor(() => expect((screen.getByLabelText('Kurum türü') as HTMLSelectElement).value).toBe('3'))
    expect(screen.queryByLabelText('Yeni kurum türü adı')).toBeNull()
    const post = fetchMock.mock.calls.find(([url, init]) => url === '/institution/api/OrganizationTypes' && init?.method === 'POST')!
    expect(JSON.parse(post[1]!.body as string)).toEqual({ name: 'Elektrik' })
  })

  it('Vazgeç yeni tür alanını kapatır', async () => {
    await renderPage()
    openAddForm()
    fireEvent.change(screen.getByLabelText('Kurum türü'), { target: { value: '__new__' } })
    fireEvent.click(screen.getAllByRole('button', { name: 'Vazgeç' })[0]) // ikincisi formu kapatır
    expect(screen.queryByLabelText('Yeni kurum türü adı')).toBeNull()
    expect((screen.getByLabelText('Kurum türü') as HTMLSelectElement).value).toBe('')
  })
})

describe('arama ve süzgeçler', () => {
  it('ada, şehre ve türe göre süzer; sayı buna uyar', async () => {
    const izmir = { ...orgs[0], id: 'org-3', name: 'Konak Belediyesi', city: 'İzmir', district: 'Konak' }
    await renderPage({ [ORGS]: { json: [...orgs, izmir] } })
    expect(screen.getByText('3 kurum')).toBeTruthy()

    fireEvent.change(screen.getByLabelText('Kurumlarda ara'), { target: { value: 'aski' } })
    expect(rowNames()).toEqual(['ASKİ'])
    expect(screen.getByText('1 / 3 kurum')).toBeTruthy()

    fireEvent.change(screen.getByLabelText('Kurumlarda ara'), { target: { value: '' } })
    fireEvent.change(screen.getByLabelText('Türe göre süz'), { target: { value: 'Belediye' } })
    expect(rowNames()).toEqual(['Çankaya Belediyesi', 'Konak Belediyesi'])
    fireEvent.change(screen.getByLabelText('Şehre göre süz'), { target: { value: 'İzmir' } })
    expect(rowNames()).toEqual(['Konak Belediyesi'])
  })

  it('sonuç yoksa süzgeçler tek düğmeyle temizlenir', async () => {
    await renderPage()
    fireEvent.change(screen.getByLabelText('Kurumlarda ara'), { target: { value: 'yok böyle' } })
    expect(screen.queryByRole('table')).toBeNull()
    fireEvent.click(screen.getByRole('button', { name: 'Filtreleri temizle' }))
    expect(rowNames()).toEqual(['Çankaya Belediyesi', 'ASKİ'])
  })
})
