import { lazy, Suspense, useEffect, useState } from 'react'
import { recentProjects } from '../storage'
import type { ProjectResult } from '../types'
import { VoiceInput } from './VoiceInput'

const HouseScene = lazy(() => import('../three/HouseScene').then((m) => ({ default: m.HouseScene })))

const EXAMPLES = [
  '6 соток, два этажа, подвал, терраса и гараж',
  '10 соток, дом из кирпича, 5 спален, бассейн и сауна',
  'Квартира 80 квадратов, пятый этаж, три комнаты',
]

export function Landing({ busy, error, onSubmit }: { busy: string | null; error: string | null; onSubmit: (text: string) => void }) {
  const [sample, setSample] = useState<ProjectResult | null>(null)
  const [wide, setWide] = useState(() => innerWidth > 900)
  const recent = recentProjects()

  useEffect(() => {
    fetch('/sample.json').then((r) => (r.ok ? r.json() : null)).then(setSample).catch(() => {})
    const resize = () => setWide(innerWidth > 900)
    window.addEventListener('resize', resize)
    return () => window.removeEventListener('resize', resize)
  }, [])

  return (
    <main className="landing">
      <div className="landing-scene" aria-hidden="true">
        <Suspense fallback={null}>
          {sample && <HouseScene project={sample.project} view="all" turntable shift={wide ? [0.23, 0.02] : [0, 0]} />}
        </Suspense>
      </div>
      <header className="landing-head"><span className="wordmark">MyArchitecture</span></header>
      <section className="landing-body">
        <h1>Расскажите, какой дом вы хотите</h1>
        <p className="lead">Назовите землю или площадь, этажи и всё, что важно. Получите план с размерами, расчёт материалов и дом, по которому можно пройтись.</p>
        <VoiceInput large busy={busy} error={error} placeholder="Или напишите словами" action="Построить" onSubmit={onSubmit} />
        <div className="examples">
          <p>Например:</p>
          <ul>{EXAMPLES.map((e) => <li key={e}><button disabled={!!busy} onClick={() => onSubmit(e)}>{e}</button></li>)}</ul>
        </div>
        {recent.length > 0 && (
          <nav className="recent" aria-label="Недавние проекты">
            <p>Вы недавно строили:</p>
            <ul>{recent.slice(0, 3).map((r) => <li key={r.id}><a href={`/p/${r.id}`}>{r.title}</a></li>)}</ul>
          </nav>
        )}
      </section>
    </main>
  )
}
