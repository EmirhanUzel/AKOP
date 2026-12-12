import { INSTITUTION_API, request } from '../../core/api/http'

/** Kurum birimi ve sorumlu olduğu ihbar kategorileri ("kurum şablonu"). */
export type Department = {
  id: string
  name: string
  categoryCodes: string[]
}

export async function fetchDepartments(token: string): Promise<Department[]> {
  return request<Department[]>(`${INSTITUTION_API}/Organizations/me/departments`, {}, token)
}

export async function createDepartment(token: string, body: { name: string; categoryCodes: string[] }): Promise<Department> {
  return request<Department>(`${INSTITUTION_API}/Organizations/me/departments`, { method: 'POST', body: JSON.stringify(body) }, token)
}
