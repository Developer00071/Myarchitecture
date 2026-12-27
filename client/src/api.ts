import type { Account, AccountState, AdminOverview, ProjectResult, ProjectSummary } from './types'

async function call<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  let response: Response
  try {
    response = await fetch(`/api${path}`, {
      method,
      headers: body === undefined ? undefined : { 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body),
    })
  } catch {
    throw new Error('Сервер не отвечает. Проверьте, что он запущен, и повторите.')
  }
  if (response.status === 204) return undefined as T
  if (response.ok) return response.json()
  const problem = await response.json().catch(() => null)
  throw new Error((response.status < 500 && problem?.detail) || 'Сервер не справился с запросом. Повторите через минуту.')
}

export const createProject = (text: string) => call<ProjectResult>('/projects/', 'POST', { text })
export const refineProject = (id: string, text: string) => call<ProjectResult>(`/projects/${id}/refine`, 'POST', { text })
export const copyProject = (id: string) => call<ProjectResult>(`/projects/${id}/copy`, 'POST')
export const loadProject = (id: string) => call<ProjectResult>(`/projects/${id}`)
export const myProjects = () => call<ProjectSummary[]>('/projects/')
export const deleteProject = (id: string) => call<void>(`/projects/${id}`, 'DELETE')

export const loadAccount = () => call<AccountState>('/account/')
export const register = (name: string, email: string, password: string) => call<Account>('/account/register', 'POST', { name, email, password })
export const login = (email: string, password: string) => call<Account>('/account/login', 'POST', { email, password })
export const logout = () => call<void>('/account/logout', 'POST')
export const changePassword = (current: string, next: string) => call<Account>('/account/password', 'POST', { current, next })

export const loadAdmin = () => call<AdminOverview>('/admin/')
export const setBlocked = (id: string, blocked: boolean) => call<void>(`/admin/users/${id}/blocked`, 'POST', { blocked })
export const setRole = (id: string, role: 'User' | 'Admin') => call<void>(`/admin/users/${id}/role`, 'POST', { role })
export const resetPassword = (id: string) => call<{ password: string }>(`/admin/users/${id}/password`, 'POST')
