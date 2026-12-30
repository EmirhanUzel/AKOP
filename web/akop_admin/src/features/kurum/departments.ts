import { IDENTITY_API, INSTITUTION_API, request } from '../../core/api/http'

/** Kurum birimi ve sorumlu olduğu ihbar kategorileri ("kurum şablonu"). */
export type Department = {
  id: string
  name: string
  categoryCodes: string[]
}

export async function fetchDepartments(token: string): Promise<Department[]> {
  return request<Department[]>(`${INSTITUTION_API}/Organizations/me/departments`, {}, token)
}

/** Giriş yapan birim hesabının biriminin adı. */
export async function fetchOwnDepartmentName(token: string): Promise<string> {
  const [me, departments] = await Promise.all([
    request<{ departmentId: string | null }>(`${IDENTITY_API}/Users/me`, {}, token),
    fetchDepartments(token),
  ])
  const own = departments.find((d) => d.id === me.departmentId)
  if (!own) throw new Error('Hesabınızın birimi bulunamadı.')
  return own.name
}

export async function createDepartment(token: string, body: { name: string; categoryCodes: string[] }): Promise<Department> {
  return request<Department>(`${INSTITUTION_API}/Organizations/me/departments`, { method: 'POST', body: JSON.stringify(body) }, token)
}
