import { REPORT_API, request, ROUTING_API } from '../../core/api/http'

export type PoolStatus = 'Pending' | 'InProgress' | 'Resolved'

export type PriorityLevel = 'Critical' | 'High' | 'Medium' | 'Low'

/** ReportService'in açıklanabilir öncelik puanı (0-100) ve her kuralın gerekçe metni. */
export type Priority = {
  score: number
  level: PriorityLevel
  label: string
  reasons: string[]
}

export type CandidateStatus = 'Proposed' | 'Accepted' | 'Rejected' | 'Closed' | 'Withdrawn'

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
  categoryCode: string | null
  subcategoryCode: string | null
  city: string
  district: string | null
  locationDescription: string | null
  latitude: number
  longitude: number
  /** Vatandaşın form cevapları: soru kodu → seçenek kodu. */
  answers: Record<string, string>
  status: PoolStatus
  createdAt: string
  imageUrls: string[]
  /** Vatandaştan ek bilgi istendi, yanıt bekleniyor. */
  awaitingInfo?: boolean
  priority: Priority
  duplicateCount: number
  /** Grubu bildiren farklı kişi sayısı, ana ihbar dahil. */
  reporterCount: number
  similarReports: SimilarReport[]
}

type Named = { code: string; name: string }
type Question = { code: string; text: string; options: { code: string; text: string }[] }

export type Category = Named & { subcategories?: Named[]; questions?: Question[] }

/** Aynı soruna ait olabileceği tespit edilen yakın ihbar. */
export type SimilarReport = {
  id: string
  title: string
  status: PoolStatus
  createdAt: string
  /** İki ihbar arasındaki mesafe (metre). */
  distanceMeters: number
  /** Fotoğraf benzerliği, 0-1 arası; karşılaştırılacak fotoğraf yoksa null. */
  similarity: number | null
}

/** Kurumların gördüğü ihbar havuzundaki bir ihbar. */
export type PoolReport = {
  id: string
  title: string
  description: string
  categoryCode: string
  categoryName: string
  subcategoryCode: string | null
  subcategoryName: string | null
  city: string
  district: string | null
  locationText: string
  latitude: number
  longitude: number
  answers: { question: string; answer: string }[]
  createdAt: string
  status: PoolStatus
  /** Sunucudaki göreli adresler; JWT ister, AuthPhoto ile gösterilir. */
  imageUrls: string[]
  awaitingInfo: boolean
  /** Sistem bu ihbarın kuruma ait olabileceğini düşünüyor; [relevanceReason] nedenini söyler. */
  relevant: boolean
  relevanceReason: string | null
  /** Bu ihbara bağlanan benzer ihbar sayısı. */
  duplicateCount: number
  /** Farklı kişi sayısı; aynı kişinin birden fazla ihbarı bir kişi sayılır. */
  reporterCount: number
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

/** Önceliğe göre sıralar: yüksek puan önce, eşitlikte yeni ihbar önce. */
export function sortByPriority<T extends { priority: Priority; createdAt: string }>(list: T[]): T[] {
  return [...list].sort((a, b) => b.priority.score - a.priority.score || b.createdAt.localeCompare(a.createdAt))
}

/** Cevap kodlarını soru ve seçenek metinlerine çevirir; bilinmeyenler atlanır (mobil uygulamadaki ile aynı). */
function answerTexts(category: Category | undefined, answers: Record<string, string>) {
  return (category?.questions ?? []).flatMap((q) => {
    const option = q.options.find((o) => o.code === answers[q.code])
    return option ? [{ question: q.text, answer: option.text }] : []
  })
}

/**
 * Havuz ihbarlarını kurumun adaylıklarıyla reportId üzerinden birleştirir.
 * Aday olmayan ya da adaylığı geri çekilen ihbar relevant: false olur; aday olan ihbarın gerekçesi birim · ilçe · kategori.
 */
export function mergePool(items: PoolItem[], candidates: Candidate[], categories: Category[]): PoolReport[] {
  const byReport = new Map(candidates.map((c) => [c.reportId, c]))
  return sortByPriority(
    items.map((r) => {
      const category = categories.find((c) => c.code === r.categoryCode)
      const categoryName = category?.name ?? r.categoryCode ?? 'Kategorisiz'
      const candidate = byReport.get(r.id) ?? null
      const relevant = candidate !== null && candidate.status !== 'Withdrawn'
      return {
        id: r.id,
        title: r.title || categoryName,
        description: r.description,
        categoryCode: r.categoryCode ?? '',
        categoryName,
        subcategoryCode: r.subcategoryCode,
        subcategoryName: category?.subcategories?.find((s) => s.code === r.subcategoryCode)?.name ?? null,
        city: r.city,
        district: r.district,
        locationText: r.locationDescription ?? '',
        latitude: r.latitude,
        longitude: r.longitude,
        answers: answerTexts(category, r.answers),
        createdAt: r.createdAt,
        status: r.status,
        imageUrls: r.imageUrls,
        awaitingInfo: r.awaitingInfo ?? false,
        relevant,
        relevanceReason: relevant
          ? [`${candidate.departmentName} birimine yönlendirildi`, r.district ?? r.city, categoryName].join(' · ')
          : null,
        duplicateCount: r.duplicateCount,
        reporterCount: r.reporterCount,
        similarReports: r.similarReports ?? [],
        priority: r.priority,
        candidate,
      }
    }),
  )
}

export async function fetchPool(token: string): Promise<PoolReport[]> {
  const [items, candidates, categories] = await Promise.all([
    request<PoolItem[]>(`${REPORT_API}/Reports/pool`, {}, token),
    request<Candidate[]>(`${ROUTING_API}/Candidates/mine`, {}, token),
    fetchCategories(token),
  ])
  return mergePool(items, candidates, categories)
}

export const fetchCategories = (token: string) => request<Category[]>(`${REPORT_API}/Reports/categories`, {}, token)

export const REJECT_MIN_LENGTH = 10

/** Üstlen. Başka kurum önce üstlendiyse sunucu 409 ve nedenini döner ([decisionError]). */
export async function acceptCandidate(token: string, candidateId: string): Promise<void> {
  await request(`${ROUTING_API}/Candidates/${candidateId}/accept`, { method: 'POST' }, token)
}

/** Reddet. Gerekçe zorunlu, en az [REJECT_MIN_LENGTH] karakter. */
export async function rejectCandidate(token: string, candidateId: string, reason: string): Promise<void> {
  await request(`${ROUTING_API}/Candidates/${candidateId}/reject`, { method: 'POST', body: JSON.stringify({ reason }) }, token)
}

/** Üstlenilen ihbarı "Çözüldü" yapar; bağlı ihbarlar da çözülür. */
export async function resolveReport(token: string, reportId: string): Promise<void> {
  await request(`${REPORT_API}/Reports/${reportId}/resolve`, { method: 'POST' }, token)
}

/** İşlem hatası için gösterilecek cümle; 409 nedenini (başka kurum üstlendi, geri çekildi…) sunucu yazar. */
export function decisionError(err: unknown): string {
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
