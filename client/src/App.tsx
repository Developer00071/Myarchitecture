import { useCallback, useEffect, useState } from 'react'
import { createProject, loadProject, refineProject } from './api'
import { readSetting, rememberProject, writeSetting } from './storage'
import type { ProjectResult } from './types'
import { Landing } from './ui/Landing'
import { Workspace } from './ui/Workspace'
import { canSpeak, speak, stopSpeaking } from './voice'

const idFromUrl = () => location.pathname.match(/^\/p\/([0-9a-f-]{36})$/i)?.[1] ?? null
const errorText = (e: unknown) => (e instanceof Error ? e.message : 'Что-то пошло не так. Повторите ещё раз.')

export function App() {
  const [id, setId] = useState(idFromUrl)
  const [result, setResult] = useState<ProjectResult | null>(null)
  const [busy, setBusy] = useState<string | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [speaking, setSpeaking] = useState(false)
  const [voiceOn, setVoiceOn] = useState(() => readSetting('voice', true))

  const say = useCallback((text: string) => { setSpeaking(true); speak(text, () => setSpeaking(false)) }, [])
  const hush = useCallback(() => { stopSpeaking(); setSpeaking(false) }, [])

  useEffect(() => {
    const sync = () => { hush(); setError(null); setId(idFromUrl()) }
    window.addEventListener('popstate', sync)
    return () => window.removeEventListener('popstate', sync)
  }, [hush])

  useEffect(() => {
    if (!id) { setResult(null); return }
    if (result?.project.id === id) return
    let current = true
    setBusy('Открываем проект…')
    loadProject(id)
      .then((r) => { if (current) { setResult(r); setError(null) } })
      .catch((e) => { if (current) { setError(errorText(e)); history.replaceState(null, '', '/'); setId(null) } })
      .finally(() => { if (current) setBusy(null) })
    return () => { current = false }
  }, [id])

  useEffect(() => {
    document.title = result ? `${result.project.title} — MyArchitecture` : 'MyArchitecture'
    if (result) rememberProject(result.project)
  }, [result])

  const submit = async (text: string) => {
    setBusy(result ? 'Перестраиваем…' : 'Строим…')
    setError(null)
    hush()
    try {
      const next = result ? await refineProject(result.project.id, text) : await createProject(text)
      setResult(next)
      if (!result) { history.pushState(null, '', `/p/${next.project.id}`); setId(next.project.id) }
      if (voiceOn) say(next.narration)
    } catch (e) {
      setError(errorText(e))
    } finally {
      setBusy(null)
    }
  }

  const goHome = () => { hush(); history.pushState(null, '', '/'); setId(null); setError(null) }

  if (id && !result) return <div className="splash" role="status">{busy ?? 'Открываем проект…'}</div>
  if (!result || !id) return <Landing busy={busy} error={error} onSubmit={submit} />
  return (
    <Workspace
      result={result} busy={busy} error={error} onSubmit={submit} onHome={goHome}
      speaking={speaking} onSpeak={() => {
        if (speaking) hush()
        else if (canSpeak()) say(result.narration)
        else setError('В этом браузере нет русского голоса. Откройте сайт в Chrome или Edge либо добавьте русский язык в настройках речи Windows.')
      }}
      voiceOn={voiceOn} onToggleVoice={() => { if (voiceOn) hush(); writeSetting('voice', !voiceOn); setVoiceOn(!voiceOn) }}
    />
  )
}
