import { ApiError, REPORT_API, request, ROUTING_API } from '../../core/api/http'

export type PoolStatus = 'Pending' | 'InProgress' | 'Resolved'

export type PriorityLevel = 'Critical' | 'High' | 'Medium' | 'Low'

/** ReportService'in açıklanabilir öncelik puanı (0-100) ve her kuralın gerekçe metni. */
export type Priority = {
  score: number
  level: PriorityLevel
  label: string
  reasons: string[]
}

export type CandidateStatus = 'Proposed' | 'Accepted' | 'Rejected' | 'Closed'

/** RoutingService: ihbarın bu kuruma önerilmesi (GET /api/Candidates/mine). */
export type Candidate = {
  id: string
  reportId: string
  departmentName: string
  status: CandidateStatus
  proposedAt: string
  /** Başka kurum üstlendiyse (status Closed) onun adı. */
  acceptedByOrganizationName: string | null
}

/** GET /api/Reports/pool listesinin bir elemanı (ortak sözleşme C2). */
export type PoolItem = {
  id: string
  title: string | null
  description: string
  categoryCode: string
  subcategoryCode: string | null
  city: string
  district: string | null
  locationDescription: string | null
  status: PoolStatus
  createdAt: string
  imageUrls: string[]
  priority: Priority
  duplicateCount: number
  similarReports: SimilarReport[]
}

export type Category = { code: string; name: string; subcategories?: { code: string; name: string }[] }

/** Aynı soruna ait olabileceği tespit edilen yakın ihbar. */
export type SimilarReport = {
  id: string
  title: string
  status: PoolStatus
  createdAt: string
  /** İki ihbar arasındaki mesafe (metre). */
  distanceMeters: number
  /** Görsel + konum benzerliği, 0-1 arası. */
  similarity: number
}

/** Kurumların gördüğü ihbar havuzundaki bir ihbar. */
export type PoolReport = {
  id: string
  title: string
  description: string
  categoryCode: string
  categoryName: string
  subcategoryName: string | null
  city: string
  district: string | null
  locationText: string
  createdAt: string
  status: PoolStatus
  imageUrls: string[]
  /** Sistem bu ihbarın kuruma ait olabileceğini düşünüyor; [relevanceReason] nedenini söyler. */
  relevant: boolean
  relevanceReason: string | null
  /** Bu ihbara bağlanan benzer ihbar sayısı. */
  duplicateCount: number
  similarReports: SimilarReport[]
  priority: Priority
  /** Bu kurumun bu ihbardaki adaylığı; kuruma önerilmediyse null. */
  candidate: Candidate | null
}

export const STATUS_LABEL: Record<PoolStatus, string> = {
  Pending: 'Onay bekleyen',
  InProgress: 'Devam eden',
  Resolved: 'Çözülen',
}

export const PRIORITY_LABEL: Record<PriorityLevel, string> = {
  Critical: 'Acil',
  High: 'Yüksek',
  Medium: 'Orta',
  Low: 'Düşük',
}

const hoursAgo = (h: number) => new Date(Date.now() - h * 3_600_000).toISOString()

const priority = (score: number, level: PriorityLevel, reasons: string[]): Priority => ({ score, level, label: PRIORITY_LABEL[level], reasons })

// shortcut: Reports/pool ve Candidates/mine uçları henüz yok; arayüz bu örnek veriyle çalışır (örnek kurum: Çankaya Belediyesi).
// Uçlar gelince POOL_IS_SAMPLE false olur ve bu dizi silinir; fetchPool gerçek isteklere geçer, ekran değişmez.
const SAMPLE: PoolReport[] = [
  {
    id: 'r-101',
    title: 'Okul önünde derin çukur',
    description: 'Atatürk İlkokulu girişinin önündeki yolda yaklaşık 40 cm genişliğinde çukur var, araçlar zorlanıyor.',
    categoryCode: 'ROAD_DAMAGE',
    categoryName: 'Yol hasarı',
    subcategoryName: 'Çukur',
    city: 'Ankara',
    district: 'Çankaya',
    locationText: 'Kızılay Mah., Atatürk Blv. No: 12',
    createdAt: hoursAgo(1),
    status: 'Pending',
    imageUrls: [],
    relevant: true,
    relevanceReason: 'Fen İşleri Müdürlüğü birimine yönlendirildi · Çankaya · Yol hasarı',
    duplicateCount: 2,
    similarReports: [
      { id: 'r-201', title: 'Okul girişinde çukur var', status: 'Pending', createdAt: hoursAgo(2), distanceMeters: 8, similarity: 0.93 },
      { id: 'r-202', title: 'Atatürk Blv. yol çökmesi', status: 'Pending', createdAt: hoursAgo(4), distanceMeters: 35, similarity: 0.81 },
    ],
    priority: priority(45, 'High', ['Trafiği engelliyor', 'Büyük hasar', '3 kişi bildirdi']),
    candidate: { id: 'c-101', reportId: 'r-101', departmentName: 'Fen İşleri Müdürlüğü', status: 'Proposed', proposedAt: hoursAgo(1), acceptedByOrganizationName: null },
  },
  {
    id: 'r-102',
    title: 'Sokak lambası yanmıyor',
    description: 'Park girişindeki iki lamba üç gündür yanmıyor, akşam saatlerinde yol çok karanlık.',
    categoryCode: 'LIGHTING',
    categoryName: 'Aydınlatma',
    subcategoryName: 'Yanmayan lamba',
    city: 'Ankara',
    district: 'Çankaya',
    locationText: 'Kuğulu Park girişi',
    createdAt: hoursAgo(5),
    status: 'Pending',
    imageUrls: [],
    relevant: false,
    relevanceReason: null,
    duplicateCount: 0,
    similarReports: [],
    priority: priority(22, 'Medium', ['Oyun alanını etkiliyor', '2-5 lamba yanmıyor', 'Birkaç gündür sürüyor']),
    candidate: null,
  },
  {
    id: 'r-103',
    title: 'Konteyner taşmış',
    description: 'Çöp konteyneri iki gündür boşaltılmadı, çevreye kötü koku yayılıyor.',
    categoryCode: 'WASTE',
    categoryName: 'Çöp ve temizlik',
    subcategoryName: 'Taşan konteyner',
    city: 'Ankara',
    district: 'Çankaya',
    locationText: 'Bahçelievler, 7. Cadde',
    createdAt: hoursAgo(26),
    status: 'InProgress',
    imageUrls: [],
    relevant: true,
    relevanceReason: 'Temizlik İşleri Müdürlüğü birimine yönlendirildi · Çankaya · Çöp ve temizlik',
    duplicateCount: 0,
    similarReports: [],
    priority: priority(11, 'Low', ['Kötü koku var', 'Birkaç gündür sürüyor', '1 gündür açık']),
    candidate: { id: 'c-103', reportId: 'r-103', departmentName: 'Temizlik İşleri Müdürlüğü', status: 'Accepted', proposedAt: hoursAgo(26), acceptedByOrganizationName: 'Çankaya Belediyesi' },
  },
  {
    id: 'r-104',
    title: 'Boru patlağı',
    description: 'Kaldırım kenarından sürekli su akıyor, yol buz tutabilir.',
    categoryCode: 'WATER_LEAK',
    categoryName: 'Su ve kanalizasyon',
    subcategoryName: 'Boru patlağı veya su sızıntısı',
    city: 'Ankara',
    district: 'Keçiören',
    locationText: 'Etlik Cad. No: 48 önü',
    createdAt: hoursAgo(3),
    status: 'Pending',
    imageUrls: [],
    relevant: false,
    relevanceReason: null,
    duplicateCount: 1,
    similarReports: [
      { id: 'r-203', title: 'Kaldırımda su akıyor', status: 'InProgress', createdAt: hoursAgo(6), distanceMeters: 12, similarity: 0.88 },
    ],
    priority: priority(70, 'Critical', ['Güvenlik riski', 'Yaya yolunu engelliyor', 'Su akmaya devam ediyor', 'Birkaç gündür sürüyor', '2 kişi bildirdi']),
    candidate: null,
  },
  {
    id: 'r-105',
    title: 'Trafik ışığı arızalı',
    description: 'Kavşaktaki trafik ışığı sürekli sarı yanıp sönüyor.',
    categoryCode: 'TRAFFIC_SIGN',
    categoryName: 'Trafik işaretleri',
    subcategoryName: 'Trafik ışığı arızası',
    city: 'Ankara',
    district: 'Yenimahalle',
    locationText: 'Ostim kavşağı',
    createdAt: hoursAgo(50),
    status: 'Resolved',
    imageUrls: [],
    relevant: false,
    relevanceReason: null,
    duplicateCount: 0,
    similarReports: [],
    priority: priority(30, 'Medium', ['Güvenlik riski']),
    candidate: null,
  },
  {
    id: 'r-106',
    title: 'Asfaltta geniş çatlak',
    description: 'Ana caddede şerit boyunca uzanan çatlak giderek büyüyor.',
    categoryCode: 'ROAD_DAMAGE',
    categoryName: 'Yol hasarı',
    subcategoryName: 'Çatlak veya kırık asfalt',
    city: 'Ankara',
    district: 'Çankaya',
    locationText: 'Eskişehir Yolu, 3. km',
    createdAt: hoursAgo(72),
    status: 'InProgress',
    imageUrls: [],
    relevant: true,
    relevanceReason: 'Fen İşleri Müdürlüğü birimine yönlendirildi · Çankaya · Yol hasarı',
    duplicateCount: 0,
    similarReports: [],
    priority: priority(10, 'Low', ['Orta boyutta hasar', '3 gündür açık']),
    candidate: { id: 'c-106', reportId: 'r-106', departmentName: 'Fen İşleri Müdürlüğü', status: 'Closed', proposedAt: hoursAgo(72), acceptedByOrganizationName: 'Ankara Büyükşehir Belediyesi' },
  },
]

export const POOL_IS_SAMPLE = true

/** Önceliğe göre sıralar: yüksek puan önce, eşitlikte yeni ihbar önce. */
export function sortByPriority<T extends { priority: Priority; createdAt: string }>(list: T[]): T[] {
  return [...list].sort((a, b) => b.priority.score - a.priority.score || b.createdAt.localeCompare(a.createdAt))
}

/**
 * Havuz ihbarlarını kurumun adaylıklarıyla reportId üzerinden birleştirir.
 * Aday olmayan ihbar relevant: false olur; aday olan ihbarın gerekçesi birim · ilçe · kategori.
 */
export function mergePool(items: PoolItem[], candidates: Candidate[], categories: Category[]): PoolReport[] {
  const byReport = new Map(candidates.map((c) => [c.reportId, c]))
  return sortByPriority(
    items.map((r) => {
      const category = categories.find((c) => c.code === r.categoryCode)
      const categoryName = category?.name ?? r.categoryCode
      const candidate = byReport.get(r.id) ?? null
      return {
        id: r.id,
        title: r.title || categoryName,
        description: r.description,
        categoryCode: r.categoryCode,
        categoryName,
        subcategoryName: category?.subcategories?.find((s) => s.code === r.subcategoryCode)?.name ?? null,
        city: r.city,
        district: r.district,
        locationText: r.locationDescription ?? '',
        createdAt: r.createdAt,
        status: r.status,
        imageUrls: r.imageUrls,
        relevant: candidate !== null,
        relevanceReason: candidate
          ? [`${candidate.departmentName} birimine yönlendirildi`, r.district ?? r.city, categoryName].join(' · ')
          : null,
        duplicateCount: r.duplicateCount,
        similarReports: r.similarReports ?? [],
        priority: r.priority,
        candidate,
      }
    }),
  )
}

export async function fetchPool(token: string): Promise<PoolReport[]> {
  if (POOL_IS_SAMPLE) return sortByPriority(SAMPLE)
  const [items, candidates, categories] = await Promise.all([
    request<PoolItem[]>(`${REPORT_API}/Reports/pool`, {}, token),
    request<Candidate[]>(`${ROUTING_API}/Candidates/mine`, {}, token),
    fetchCategories(token),
  ])
  return mergePool(items, candidates, categories)
}

export const fetchCategories = (token: string) => request<Category[]>(`${REPORT_API}/Reports/categories`, {}, token)

export const REJECT_MIN_LENGTH = 10

/** Üstlen. Başka kurum önce üstlendiyse sunucu 409 döner ([decisionError]). */
export async function acceptCandidate(token: string, candidateId: string): Promise<void> {
  if (POOL_IS_SAMPLE) return
  await request(`${ROUTING_API}/Candidates/${candidateId}/accept`, { method: 'POST' }, token)
}

/** Reddet. Gerekçe zorunlu, en az [REJECT_MIN_LENGTH] karakter. */
export async function rejectCandidate(token: string, candidateId: string, reason: string): Promise<void> {
  if (POOL_IS_SAMPLE) return
  await request(`${ROUTING_API}/Candidates/${candidateId}/reject`, { method: 'POST', body: JSON.stringify({ reason }) }, token)
}

/** Üstlen/Reddet hatası için kullanıcıya gösterilecek cümle. */
export function decisionError(err: unknown): string {
  if (err instanceof ApiError && err.status === 409) return 'Bu ihbarı başka bir kurum üstlendi.'
  return err instanceof Error ? err.message : 'İşlem tamamlanamadı.'
}

/** "Az önce", "5 dk önce", "3 saat önce", "2 gün önce" (mobil uygulamadaki ile aynı). */
export function relativeTime(iso: string, now = Date.now()): string {
  const minutes = Math.floor((now - new Date(iso).getTime()) / 60_000)
  if (minutes < 1) return 'Az önce'
  if (minutes < 60) return `${minutes} dk önce`
  if (minutes < 60 * 24) return `${Math.floor(minutes / 60)} saat önce`
  return `${Math.floor(minutes / (60 * 24))} gün önce`
}

export const similarityPercent = (s: number) => `%${Math.round(s * 100)}`
