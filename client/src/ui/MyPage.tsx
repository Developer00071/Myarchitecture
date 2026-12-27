import { useEffect, useState, type FormEvent } from 'react'
import { changePassword, deleteProject, logout, myProjects } from '../api'
import { errorText } from '../App'
import { Link } from '../router'
import { forgetProject } from '../storage'
import type { Account, ProjectSummary } from '../types'
import { ConfirmButton } from './ConfirmButton'

export const day = (iso: string) => new Date(iso).toLocaleDateString('ru-RU', { day: 'numeric', month: 'long', year: 'numeric' })

export function MyPage({ user, onLeave }: { user: Account; onLeave: () => void }) {
  const [projects, setProjects] = useState<ProjectSummary[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  useEffect(() => { myProjects().then(setProjects).catch((e) => setError(errorText(e))) }, [])

  const remove = async (id: string) => {
    try {
      await deleteProject(id)
      forgetProject(id)
      setProjects((list) => list?.filter((p) => p.id !== id) ?? null)
    } catch (e) { setError(errorText(e)) }
  }
  const exit = async () => { try { await logout(); onLeave() } catch (e) { setError(errorText(e)) } }

  return (
    <main className="page">
      <header className="page-head">
        <Link to="/" className="wordmark">MyArchitecture</Link>
        <nav>{user.isAdmin && <Link to="/admin">Управление сайтом</Link>}<button onClick={exit}>Выйти</button></nav>
      </header>
      <h1>Мои проекты</h1>
      <p className="page-lead">{user.name}, {user.email}</p>
      {error && <p className="form-error" role="alert">{error}</p>}
      {!projects && !error && <p role="status">Загружаем…</p>}
      {projects?.length === 0 && <p>Здесь появятся дома и квартиры, которые вы построите.</p>}
      {!!projects?.length && (
        <ul className="rows">
          {projects.map((p) => (
            <li key={p.id}>
              <div className="row-main"><Link to={`/p/${p.id}`}>{p.title}</Link><span>{day(p.updatedAt)}</span></div>
              <ConfirmButton label="Удалить" question="Удалить навсегда?" onConfirm={() => remove(p.id)} />
            </li>
          ))}
        </ul>
      )}
      <Link to="/" className="primary">Построить новый</Link>
      <PasswordForm />
    </main>
  )
}

function PasswordForm() {
  const [message, setMessage] = useState<{ text: string; bad: boolean } | null>(null)
  const [busy, setBusy] = useState(false)
  const submit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    const form = e.currentTarget
    const data = new FormData(form)
    setBusy(true)
    try {
      await changePassword(String(data.get('current')), String(data.get('next')))
      form.reset()
      setMessage({ text: 'Пароль изменён. На других устройствах нужно войти заново.', bad: false })
    } catch (e) { setMessage({ text: errorText(e), bad: true }) }
    setBusy(false)
  }
  return (
    <details className="password">
      <summary>Сменить пароль</summary>
      <form className="form" onSubmit={submit}>
        <label>Текущий пароль<input name="current" type="password" autoComplete="current-password" required maxLength={128} /></label>
        <label>Новый пароль<small>Не короче 8 символов</small><input name="next" type="password" autoComplete="new-password" required minLength={8} maxLength={128} /></label>
        {message && <p className={message.bad ? 'form-error' : 'form-done'} role="status">{message.text}</p>}
        <button className="primary" disabled={busy}>Сменить пароль</button>
      </form>
    </details>
  )
}
