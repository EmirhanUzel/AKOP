import { loadSession, saveSession } from '../../features/auth/session'

// shortcut: adresler Vite proxy önekleri; servisler yayına çıkınca gerçek adres/gateway ile değişir
export const IDENTITY_API = '/identity/api'
export const INSTITUTION_API = '/institution/api'
export const REPORT_API = '/report/api'
export const ROUTING_API = '/routing/api'
export const WORK_ORDER_API = '/workorder/api'

export class ApiError extends Error {
  status: number

  constructor(status: number, message: string) {
    super(message)
    this.status = status
  }
}

/** Backend düz metin ya da ProblemDetails döner; kullanıcıya gösterilecek tek cümleyi çıkarır. */
function messageFrom(body: string, status: number): string {
  try {
    const json = JSON.parse(body)
    // Identity hataları [{ code, description }] dizisi gelir
    if (Array.isArray(json) && json[0]?.description) {
      return json.map((e: { description: string }) => e.description).join(' ')
    }
    const first = json?.errors && Object.values<string[]>(json.errors)[0]?.[0]
    if (first) return first
  } catch {
    // düz metin
  }
  return body.trim() || `İstek başarısız (${status}).`
}

let renewing: Promise<boolean> | null = null

/** Süresi dolan oturumu yeniler. Refresh token geçersizse false; sunucuya ulaşılamazsa hata fırlatır, oturum düşmez. */
async function renew(refreshToken: string): Promise<boolean> {
  const next = await request<{ accessToken: string; role: string; refreshToken: string }>(`${IDENTITY_API}/Auth/refresh`, {
    method: 'POST',
    body: JSON.stringify({ refreshToken }),
  }).catch((err) => {
    if (err instanceof ApiError && err.status === 401) return null
    throw err
  })
  // Bu sırada çıkış yapıldıysa oturum geri açılmaz
  if (!next || loadSession()?.refreshToken !== refreshToken) return false
  saveSession({ token: next.accessToken, role: next.role, refreshToken: next.refreshToken })
  return true
}

/** İsteği atar; oturumun süresi dolduysa (401) bir kez yenileyip tekrarlar. */
async function send(url: string, init: RequestInit, token?: string): Promise<Response> {
  const headers = new Headers(init.headers)
  if (init.body) headers.set('Content-Type', 'application/json')
  const attempt = async (bearer?: string) => {
    if (bearer) headers.set('Authorization', `Bearer ${bearer}`)
    try {
      return await fetch(url, { ...init, headers })
    } catch {
      throw new ApiError(0, 'Sunucuya ulaşılamadı.')
    }
  }

  // Oturum yenilenmişse bileşenlerdeki [token] eskidir; saklanan geçerlidir
  const sent = token && (loadSession()?.token ?? token)
  const res = await attempt(sent)
  const session = loadSession()
  if (res.status !== 401 || !sent || !session?.refreshToken) return res

  if (session.token === sent) {
    // Refresh token tek kullanımlık: aynı anda gelen 401'ler tek yenilemeyi paylaşır
    renewing ??= renew(session.refreshToken).finally(() => {
      renewing = null
    })
    if (!(await renewing)) return res
  }
  return attempt(loadSession()?.token)
}

export async function request<T>(url: string, init: RequestInit = {}, token?: string): Promise<T> {
  const res = await send(url, init, token)
  const body = await res.text()
  if (!res.ok) throw new ApiError(res.status, messageFrom(body, res.status))
  if (!body) return undefined as T
  // Bazı uçlar JSON yerine düz metin döner (örn. "Kurum kullanıcısı oluşturuldu.")
  return (res.headers.get('Content-Type')?.includes('json') ? JSON.parse(body) : body) as T
}

/** JWT isteyen fotoğraf; <img src> başlık gönderemediği için bayt olarak alınır. */
export async function requestBlob(url: string, token: string): Promise<Blob> {
  const res = await send(url, {}, token)
  if (!res.ok) throw new ApiError(res.status, `Fotoğraf alınamadı (${res.status}).`)
  return res.blob()
}
