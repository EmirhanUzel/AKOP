import { REPORT_API, request, ROUTING_API } from '../../core/api/http'
import { fetchDepartments, type Department } from './departments'
import { fetchCategories, mergePool, type Candidate, type CandidateStatus, type Category, type PoolItem, type PoolReport } from './pool'

export type ReviewReasonCode = 'Unrouted' | 'AllRejected' | 'AwaitingInfo' | 'InfoAnswered' | 'WaitingLong' | 'PossibleDuplicate'

/** İhbarın önerildiği kurumlar ve kararları. */
export type Routing = {
  state: 'Unrouted' | 'Proposed' | 'Accepted' | 'Rejected'
  organizations: { name: string; departmentName: string; status: CandidateStatus }[]
}

/** Kurumun vatandaşa sorusu ve yanıtı. */
export type InfoRequest = {
  id: string
  question: string
  organizationName: string
  createdAt: string
  status: 'Open' | 'Answered'
  answer: string | null
  answeredAt: string | null
  answerImageUrls: string[]
}

/** [title] havuzdan eklenir; inceleme kuyruğunda olmayan (üstlenilmiş) aday da başlığıyla görünür. */
export type PossibleDuplicate = { id: string; title?: string | null; distanceMeters: number; createdAt: string }

type ReviewFields = {
  reasons: { code: ReviewReasonCode; label: string }[]
  routing: Routing | null
  possibleDuplicates: PossibleDuplicate[]
}

/** GET /api/Reports/review-queue listesinin bir elemanı: havuz kartı + neden incelenmesi gerektiği. */
export type ReviewItem = PoolItem & ReviewFields

export type ReviewReport = PoolReport & ReviewFields

/** Süzgeç düğmeleri, bu sırayla. */
export const REASON_LABEL: Record<ReviewReasonCode, string> = {
  Unrouted: 'Yönlendirilemedi',
  AllRejected: 'Tüm kurumlar reddetti',
  InfoAnswered: 'Ek bilgi yanıtlandı',
  AwaitingInfo: 'Ek bilgi bekleniyor',
  WaitingLong: 'Uzun süredir bekliyor',
  PossibleDuplicate: 'Olası mükerrer',
}

export const CANDIDATE_LABEL: Record<CandidateStatus, string> = {
  Proposed: 'Değerlendiriyor',
  Accepted: 'Üstlendi',
  Rejected: 'Reddetti',
  Closed: 'Kapandı',
  Withdrawn: 'Geri çekildi',
}

export const QUESTION_MIN_LENGTH = 10
export const QUESTION_MAX_LENGTH = 500

export async function fetchReviewQueue(token: string): Promise<ReviewReport[]> {
  const [items, pool, candidates, categories] = await Promise.all([
    request<ReviewItem[]>(`${REPORT_API}/Reports/review-queue`, {}, token),
    request<PoolItem[]>(`${REPORT_API}/Reports/pool`, {}, token),
    request<Candidate[]>(`${ROUTING_API}/Candidates/mine`, {}, token),
    fetchCategories(token),
  ])
  const byId = new Map(items.map((item) => [item.id, item]))
  const titles = new Map(pool.map((item) => [item.id, item.title]))
  return mergePool(items, candidates, categories).map((report) => {
    const { reasons, routing, possibleDuplicates } = byId.get(report.id)!
    return { ...report, reasons, routing, possibleDuplicates: possibleDuplicates.map((d) => ({ ...d, title: titles.get(d.id) })) }
  })
}

export type ReviewToolsData = { infoRequests: InfoRequest[]; categories: Category[]; departments: Department[] }

/** İhbar ayrıntısındaki inceleme işlemlerinin verisi. */
export async function fetchReviewTools(token: string, reportId: string): Promise<ReviewToolsData> {
  const [infoRequests, categories, departments] = await Promise.all([
    request<InfoRequest[]>(`${REPORT_API}/Reports/${reportId}/info-requests`, {}, token),
    fetchCategories(token),
    fetchDepartments(token),
  ])
  return { infoRequests, categories, departments }
}

const post = <T>(url: string, token: string, body?: unknown) =>
  request<T>(url, { method: 'POST', body: body === undefined ? undefined : JSON.stringify(body) }, token)

export const requestInfo = (token: string, reportId: string, question: string) =>
  post<InfoRequest>(`${REPORT_API}/Reports/${reportId}/info-requests`, token, { question })

/** Kategoriyi düzeltir; bağlı ihbarlar da değişir ve ihbar yeniden yönlendirilir. */
export const changeCategory = (token: string, reportId: string, categoryCode: string, subcategoryCode: string | null) =>
  post<{ routing: Routing }>(`${REPORT_API}/Reports/${reportId}/category`, token, { categoryCode, subcategoryCode })

export const changeDepartment = (token: string, candidateId: string, departmentId: string) =>
  post<Candidate>(`${ROUTING_API}/Candidates/${candidateId}/department`, token, { departmentId })

/** Kurum hesabı: sahipsiz ya da reddedilen ihbarı kurumun bir birimine atar. */
export const assignReport = (token: string, reportId: string, departmentId: string) =>
  post<Routing>(`${REPORT_API}/Reports/${reportId}/assign`, token, { departmentId })

/** İhbarı (bağlılarıyla) hedefin grubuna bağlar. */
export const mergeReport = (token: string, reportId: string, targetReportId: string) =>
  post<{ rootReportId: string; reportCount: number }>(`${REPORT_API}/Reports/${reportId}/merge`, token, { targetReportId })

export const unlinkReport = (token: string, reportId: string) =>
  post<{ rootReportId: string; reportCount: number }>(`${REPORT_API}/Reports/${reportId}/unlink`, token)

export const rerouteReport = (token: string, reportId: string) => post<Routing>(`${REPORT_API}/Reports/${reportId}/reroute`, token)

/** Yeniden yönlendirmenin sonucu, tek cümle. */
export function routingResult(routing: Routing): string {
  const names = routing.organizations.filter((o) => o.status === 'Proposed').map((o) => o.name)
  return names.length > 0 ? `Yönlendirilen kurum: ${names.join(', ')}.` : 'Bu kategori ve konum için değerlendirecek kurum bulunamadı.'
}
