export interface Recent { id: string; title: string }

function read<T>(key: string, fallback: T): T {
  try { return JSON.parse(localStorage.getItem(key) ?? '') as T } catch { return fallback }
}
function write(key: string, value: unknown) {
  try { localStorage.setItem(key, JSON.stringify(value)) } catch { /* приватное окно: просто не запоминаем */ }
}

export const recentProjects = () => read<Recent[]>('recent', [])
export const rememberProject = ({ id, title }: Recent) => write('recent', [{ id, title }, ...recentProjects().filter((r) => r.id !== id)].slice(0, 6))
export const forgetProject = (id: string) => write('recent', recentProjects().filter((r) => r.id !== id))
export const readSetting = <T,>(key: string, fallback: T) => read(key, fallback)
export const writeSetting = write
