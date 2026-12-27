import { useCallback, useEffect, useState } from 'react'
import { deleteProject, loadAdmin, resetPassword, setBlocked, setRole } from '../api'
import { errorText } from '../App'
import { Link } from '../router'
import type { Account, AdminOverview } from '../types'
import { ConfirmButton } from './ConfirmButton'
import { day } from './MyPage'

const STEP = 50
const matches = (query: string, ...fields: (string | null)[]) => fields.some((f) => f?.toLowerCase().includes(query.trim().toLowerCase()))

export function AdminPage({ user }: { user: Account }) {
  const [data, setData] = useState<AdminOverview | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [password, setPassword] = useState<{ name: string; value: string } | null>(null)
  const [tab, setTab] = useState<'users' | 'projects'>('users')
  const [query, setQuery] = useState('')
  const [limit, setLimit] = useState(STEP)
  const [busy, setBusy] = useState(false)

  const load = useCallback(() => loadAdmin().then(setData).catch((e) => setError(errorText(e))), [])
  useEffect(() => { load() }, [load])

  const act = async (action: () => Promise<unknown>) => {
    setBusy(true)
    setError(null)
    try { await action(); await load() } catch (e) { setError(errorText(e)) }
    setBusy(false)
  }

  const users = data?.users.filter((u) => matches(query, u.name, u.email)) ?? []
  const projects = data?.projects.filter((p) => matches(query, p.title, p.owner)) ?? []
  const total = tab === 'users' ? users.length : projects.length

  return (
    <main className="page">
      <header className="page-head">
        <Link to="/" className="wordmark">MyArchitecture</Link>
        <nav><Link to="/my">Мои проекты</Link></nav>
      </header>
      <h1>Управление сайтом</h1>
      {error && <p className="form-error" role="alert">{error}</p>}
      {!data && !error && <p role="status">Загружаем…</p>}
      {data && (
        <>
          <p className="page-lead">За последнюю неделю строили и меняли проектов: {data.projectsThisWeek}.</p>
          {password && (
            <div className="secret" role="status">
              <p>Временный пароль, {password.name}: <code>{password.value}</code></p>
              <p>Передайте его лично. Второй раз он не покажется. Сменить его можно на странице «Мои проекты».</p>
              <button className="small" onClick={() => setPassword(null)}>Скрыть</button>
            </div>
          )}
          <div className="admin-bar">
            <div className="tabs" role="tablist">
              <button role="tab" aria-selected={tab === 'users'} onClick={() => { setTab('users'); setLimit(STEP) }}>Пользователи, {data.users.length}</button>
              <button role="tab" aria-selected={tab === 'projects'} onClick={() => { setTab('projects'); setLimit(STEP) }}>Проекты, {data.projects.length}</button>
            </div>
            <input type="search" value={query} onChange={(e) => { setQuery(e.target.value); setLimit(STEP) }} placeholder={tab === 'users' ? 'Имя или почта' : 'Название или владелец'} aria-label="Поиск" />
          </div>
          <ul className="rows">
            {tab === 'users' && users.slice(0, limit).map((u) => (
              <li key={u.id} className={u.isBlocked ? 'is-off' : ''}>
                <div className="row-main">
                  <strong>{u.name}{u.role === 'Admin' && <em>администратор</em>}{u.isBlocked && <em className="is-off">доступ закрыт</em>}</strong>
                  <span>{u.email}. Проектов: {u.projects}. С {day(u.createdAt)}</span>
                </div>
                {u.id === user.id ? <span className="hint">Это вы</span> : (
                  <div className="row-actions">
                    <button className="small" disabled={busy} onClick={() => act(() => setBlocked(u.id, !u.isBlocked))}>{u.isBlocked ? 'Открыть доступ' : 'Закрыть доступ'}</button>
                    <ConfirmButton
                      label={u.role === 'Admin' ? 'Убрать из администраторов' : 'Сделать администратором'} question={u.role === 'Admin' ? 'Точно убрать?' : 'Дать полный доступ?'}
                      disabled={busy} onConfirm={() => act(() => setRole(u.id, u.role === 'Admin' ? 'User' : 'Admin'))}
                    />
                    <ConfirmButton label="Новый пароль" question="Сбросить старый?" disabled={busy} onConfirm={() => act(async () => setPassword({ name: u.name, value: (await resetPassword(u.id)).password }))} />
                  </div>
                )}
              </li>
            ))}
            {tab === 'projects' && projects.slice(0, limit).map((p) => (
              <li key={p.id}>
                <div className="row-main"><Link to={`/p/${p.id}`}>{p.title}</Link><span>{p.owner ?? 'Гость'}, {day(p.updatedAt)}</span></div>
                <ConfirmButton label="Удалить" question="Удалить навсегда?" disabled={busy} onConfirm={() => act(() => deleteProject(p.id))} />
              </li>
            ))}
          </ul>
          {total === 0 && <p>Ничего не найдено.</p>}
          {total > limit && <button className="small" onClick={() => setLimit(limit + STEP)}>Показать ещё</button>}
        </>
      )}
    </main>
  )
}
