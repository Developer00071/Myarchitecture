import type { ProjectResult } from './types'

async function request(path: string, text?: string): Promise<ProjectResult> {
  let response: Response
  try {
    response = await fetch(`/api/projects${path}`, text === undefined ? undefined : {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ text }),
    })
  } catch {
    throw new Error('Сервер не отвечает. Проверьте, что он запущен, и повторите.')
  }
  if (response.ok) return response.json()
  const problem = await response.json().catch(() => null)
  throw new Error(problem?.title && response.status < 500 ? problem.detail ?? problem.title : 'Сервер не смог построить проект. Повторите через минуту.')
}

export const createProject = (text: string) => request('/', text)
export const refineProject = (id: string, text: string) => request(`/${id}/refine`, text)
export const loadProject = (id: string) => request(`/${id}`)
