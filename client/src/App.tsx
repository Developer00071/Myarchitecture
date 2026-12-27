import { lazy, Suspense, useCallback, useEffect, useRef, useState } from 'react'
import { copyProject, createProject, loadAccount, loadProject, refineProject } from './api'
import { navigate, usePath } from './router'
import { readSetting, rememberProject, writeSetting } from './storage'
import type { Account, AccountState, ProjectResult } from './types'
import { AdminPage } from './ui/AdminPage'
import { AuthPage } from './ui/AuthPage'
import { Landing } from './ui/Landing'
import { MyPage } from './ui/MyPage'
import { canSpeak, speak, stopSpeaking } from './voice'

// 3D-сцена тяжёлая: страницам входа и управления она не нужна.
const Workspace = lazy(() => import('./ui/Workspace').then((m) => ({ default: m.Workspace })))

export const errorText = (e: unknown) => (e instanceof Error ? e.message : 'Что-то пошло не так. Повторите ещё раз.')
const isAuth = (path: string) => path === '/login' || path === '/register'

export function App() {
  const path = usePath()
  const id = path.match(/^\/p\/([0-9a-f-]{36})$/i)?.[1] ?? null
  const [account, setAccount] = useState<AccountState | null>(null)
  const [result, setResult] = useState<ProjectResult | null>(null)
  const [busy, setBusy] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [speaking, setSpeaking] = useState(false)
  const [voiceOn, setVoiceOn] = useState(() => readSetting('voice', true))
  const cameFrom = useRef('/my')

  const say = useCallback((text: string) => { setSpeaking(true); speak(text, () => setSpeaking(false)) }, [])
  const hush = useCallback(() => { stopSpeaking(); setSpeaking(false) }, [])

  useEffect(() => { loadAccount().then(setAccount).catch(() => setAccount({ user: null, isFirst: false })) }, [])
  // Ошибка создания проекта показана на стартовой странице, поэтому при уходе с неё больше не нужна.
  useEffect(() => {
    if (!isAuth(path)) cameFrom.current = path === '/' ? '/my' : path
    return () => { hush(); setError(null) }
  }, [path, hush])

  useEffect(() => {
    if (!id || result?.project.id === id) return
    let current = true
    setResult(null)
    setBusy('Открываем проект…')
    loadProject(id)
      .then((r) => { if (current) setResult(r) })
      .catch((e) => { if (current) { navigate('/', true); setTimeout(() => setError(errorText(e))) } })
      .finally(() => { if (current) setBusy(null) })
    return () => { current = false }
  }, [id, result])

  useEffect(() => {
    const titles: Record<string, string> = { '/login': 'Вход', '/register': 'Регистрация', '/my': 'Мои проекты', '/admin': 'Управление сайтом' }
    const title = id ? result?.project.title : titles[path]
    document.title = title ? `${title} — MyArchitecture` : 'MyArchitecture'
  }, [id, path, result])
  useEffect(() => { if (result) rememberProject(result.project) }, [result])

  const run = async (label: string, action: () => Promise<ProjectResult>, narrate = true) => {
    setBusy(label)
    setError(null)
    hush()
    try {
      const next = await action()
      setResult(next)
      navigate(`/p/${next.project.id}`)
      // Переход на новый адрес останавливает прежний рассказ, поэтому начинаем после него.
      if (narrate && voiceOn) setTimeout(() => say(next.narration))
    } catch (e) {
      setError(errorText(e))
    } finally {
      setBusy(null)
    }
  }

  const enter = (user: Account) => {
    setAccount({ user, isFirst: false })
    // Права на открытый проект могли измениться: загрузим его заново.
    setResult(null)
    navigate(cameFrom.current, true)
  }
  const leave = () => { setAccount({ user: null, isFirst: false }); setResult(null); navigate('/', true) }

  if (isAuth(path)) return <AuthPage key={path} mode={path === '/login' ? 'login' : 'register'} isFirst={account?.isFirst ?? false} onEnter={enter} />
  if (path === '/my' || path === '/admin') {
    if (!account) return <div className="splash" role="status">Открываем…</div>
    if (!account.user) return <AuthPage mode="login" isFirst={account.isFirst} onEnter={enter} />
    return path === '/my' ? <MyPage user={account.user} onLeave={leave} /> : <AdminPage user={account.user} />
  }
  if (!id) return <Landing user={account?.user ?? null} busy={busy} error={error} onSubmit={(text) => run('Строим…', () => createProject(text))} />
  if (result?.project.id !== id) return <div className="splash" role="status">Открываем проект…</div>
  return (
    <Suspense fallback={<div className="splash" role="status">Открываем проект…</div>}><Workspace
      result={result} user={account?.user ?? null} busy={busy} error={error}
      onSubmit={(text) => run('Перестраиваем…', () => refineProject(id, text))}
      onCopy={() => run('Сохраняем копию…', () => copyProject(id), false)}
      speaking={speaking} onSpeak={() => {
        if (speaking) hush()
        else if (canSpeak()) say(result.narration)
        else setError('В этом браузере нет русского голоса. Откройте сайт в Chrome или Edge либо добавьте русский язык в настройках речи Windows.')
      }}
      voiceOn={voiceOn} onToggleVoice={() => { if (voiceOn) hush(); writeSetting('voice', !voiceOn); setVoiceOn(!voiceOn) }}
    /></Suspense>
  )
}
