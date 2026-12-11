import { INSTITUTION_API, request } from '../../core/api/http'

/** Kurum birimi ve sorumlu olduğu ihbar kategorileri ("kurum şablonu"). */
export type Department = {
  id: string
  name: string
  categoryCodes: string[]
}

// shortcut: InstitutionService'te Organizations/me/departments uçları henüz yok; liste boş başlar,
// eklenen birim yalnız sayfa açıkken durur. Uçlar gelince DEPARTMENTS_IS_SAMPLE false olur, ekran değişmez.
export const DEPARTMENTS_IS_SAMPLE = true

export async function fetchDepartments(token: string): Promise<Department[]> {
  if (DEPARTMENTS_IS_SAMPLE) return []
  return request<Department[]>(`${INSTITUTION_API}/Organizations/me/departments`, {}, token)
}

export async function createDepartment(token: string, body: { name: string; categoryCodes: string[] }): Promise<Department> {
  if (DEPARTMENTS_IS_SAMPLE) return { id: crypto.randomUUID(), ...body }
  return request<Department>(`${INSTITUTION_API}/Organizations/me/departments`, { method: 'POST', body: JSON.stringify(body) }, token)
}
