import { useState, type FormEvent } from 'react'
import { login, register } from '../api'
import { errorText } from '../App'
import { Link } from '../router'
import type { Account } from '../types'

export function AuthPage({ mode, isFirst, onEnter }: { mode: 'login' | 'register'; isFirst: boolean; onEnter: (user: Account) => void }) {
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState<string | null>(null)
  const [shown, setShown] = useState(false)
  const isNew = mode === 'register'

  const submit = async (e: FormEvent<HTMLFormElement>) => {
    e.preventDefault()
    const data = new FormData(e.currentTarget)
    const field = (name: string) => String(data.get(name) ?? '')
    setBusy(true)
    setError(null)
    try {
      onEnter(isNew ? await register(field('name'), field('email'), field('password')) : await login(field('email'), field('password')))
    } catch (e) {
      setError(errorText(e))
      setBusy(false)
    }
  }

  return (
    <main className="page page-narrow">
      <header className="page-head"><Link to="/" className="wordmark">MyArchitecture</Link></header>
      <h1>{isNew ? 'Регистрация' : 'Вход'}</h1>
      <p className="page-lead">
        {isNew && isFirst ? 'Вы регистрируетесь первым, поэтому станете администратором сайта.' : 'Ваши проекты сохранятся, и их можно будет открыть с любого устройства.'}
      </p>
      <form className="form" onSubmit={submit}>
        {isNew && <label>Имя<input name="name" autoComplete="name" required maxLength={80} /></label>}
        <label>Почта<input name="email" type="email" autoComplete="email" required maxLength={200} /></label>
        <label>
          Пароль{isNew && <small>Не короче 8 символов</small>}
          <input name="password" type={shown ? 'text' : 'password'} autoComplete={isNew ? 'new-password' : 'current-password'} required minLength={isNew ? 8 : undefined} maxLength={128} />
        </label>
        <label className="check"><input type="checkbox" checked={shown} onChange={(e) => setShown(e.target.checked)} />Показать пароль</label>
        {error && <p className="form-error" role="alert">{error}</p>}
        <button className="primary" disabled={busy}>{busy ? 'Секунду…' : isNew ? 'Зарегистрироваться' : 'Войти'}</button>
      </form>
      {isNew
        ? <p>Уже есть учётная запись? <Link to="/login" className="link">Войти</Link></p>
        : <><p>Впервые здесь? <Link to="/register" className="link">Зарегистрироваться</Link></p><p className="hint">Забыли пароль? Администратор сайта может выдать временный.</p></>}
    </main>
  )
}
