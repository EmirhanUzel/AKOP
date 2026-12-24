import type { PoolReport } from './pool'

/** İhbar bu birimin önünde mi? Aday yalnızca birim adını taşır, kimliğini taşımaz. */
export const inUnit = (r: PoolReport, unit: string) => r.relevant && r.candidate?.departmentName === unit

export const awaitsDecision = (r: PoolReport) => r.status === 'Pending' && r.candidate?.status === 'Proposed'

export type UnitStats = {
  name: string
  total: number
  waiting: number
  inProgress: number
  resolved: number
  rejected: number
  /** Karar bekleyen en eski ihbarın tarihi. */
  oldestWaiting: string | null
}

/**
 * Birimlerin iş durumu, karar bekleyeni çok olan önce. [names] kurumun birimleridir; ihbarı olmayan birim de listelenir.
 * Başka kurumun üstlendiği (Closed) ihbar birimin işi sayılmaz.
 */
export function unitStats(names: string[], reports: PoolReport[]): UnitStats[] {
  const own = reports.filter((r) => r.relevant && r.candidate!.status !== 'Closed')
  const all = new Set([...names, ...own.map((r) => r.candidate!.departmentName)])
  return [...all]
    .map((name) => {
      const list = own.filter((r) => inUnit(r, name))
      const accepted = list.filter((r) => r.candidate!.status === 'Accepted')
      const waiting = list.filter(awaitsDecision)
      return {
        name,
        total: list.length,
        waiting: waiting.length,
        inProgress: accepted.filter((r) => r.status === 'InProgress').length,
        resolved: accepted.filter((r) => r.status === 'Resolved').length,
        rejected: list.filter((r) => r.candidate!.status === 'Rejected').length,
        oldestWaiting: waiting.map((r) => r.createdAt).sort()[0] ?? null,
      }
    })
    .sort((a, b) => b.waiting - a.waiting || a.name.localeCompare(b.name, 'tr'))
}
