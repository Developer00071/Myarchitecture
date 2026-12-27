import { lazy, Suspense, useEffect, useState } from 'react'
import { Link } from '../router'
import { readSetting, recentProjects, writeSetting } from '../storage'
import type { Account, ProjectResult } from '../types'
import { VoiceInput } from './VoiceInput'

const HouseScene = lazy(() => import('../three/HouseScene').then((m) => ({ default: m.HouseScene })))

type Kind = 'house' | 'flat'
const KINDS = {
  house: {
    name: 'Дом', sample: '/sample.json', title: 'Расскажите, какой дом вы хотите', placeholder: 'Или напишите словами',
    lead: 'Назовите землю или площадь, этажи и всё, что важно. Получите план с размерами, расчёт материалов и дом, по которому можно пройтись.',
    examples: ['6 соток, два этажа, подвал, терраса и гараж', '10 соток, дом из кирпича, 5 спален, бассейн и сауна в подвале', '8 соток, кухня на первом этаже, все спальни на втором'],
  },
  flat: {
    name: 'Квартира', sample: '/sample-flat.json', title: 'Расскажите, какая квартира вам нужна', placeholder: 'Или напишите словами',
    lead: 'Назовите площадь, этаж и число комнат. Получите планировку с размерами, расчёт отделки и квартиру, по которой можно пройтись.',
    examples: ['80 квадратов, пятый этаж, три комнаты', 'Студия 35 квадратов в скандинавском стиле', '130 квадратов, два уровня, четыре комнаты и кабинет'],
  },
} as const
const NAMED = /(^|[^а-яё])(кварт|студи|дом|коттедж|вилл|сот[ок]|участ)|\b(kvart|studi|dom|sot[ok]|uchast)/i

export function Landing({ user, busy, error, onSubmit }: { user: Account | null; busy: string | null; error: string | null; onSubmit: (text: string) => void }) {
  const [kind, setKind] = useState<Kind>(() => (readSetting<string>('kind', 'house') === 'flat' ? 'flat' : 'house'))
  const [samples, setSamples] = useState<Partial<Record<Kind, ProjectResult>>>({})
  const { title, lead, placeholder, examples, sample: source } = KINDS[kind]
  const sample = samples[kind]
  const [wide, setWide] = useState(() => innerWidth > 900)
  const recent = recentProjects()

  useEffect(() => {
    if (!sample) fetch(source).then((r) => (r.ok ? r.json() : null)).then((s) => { if (s) setSamples((all) => ({ ...all, [kind]: s })) }).catch(() => {})
  }, [kind, sample, source])

  useEffect(() => {
    const resize = () => setWide(innerWidth > 900)
    window.addEventListener('resize', resize)
    return () => window.removeEventListener('resize', resize)
  }, [])

  // «80 квадратов, три комнаты» при выбранной квартире — это квартира; названное вслух важнее выбора.
  const submit = (text: string) => onSubmit(kind === 'flat' && !NAMED.test(text.replace(/умн\S*\s+дом\S*/gi, '')) ? `Квартира, ${text}` : text)

  return (
    <main className="landing">
      <div className="landing-scene" aria-hidden="true">
        <Suspense fallback={null}>
          {sample && <HouseScene key={kind} project={sample.project} view={kind === 'flat' ? 0 : 'all'} turntable shift={wide ? [0.23, 0.02] : [0, 0]} />}
        </Suspense>
      </div>
      <header className="landing-head"><span className="wordmark">MyArchitecture</span>
        <nav>{user ? <>{user.isAdmin && <Link to="/admin">Управление сайтом</Link>}<Link to="/my">Мои проекты</Link></> : <><Link to="/login">Войти</Link><Link to="/register">Регистрация</Link></>}</nav>
      </header>
      <section className="landing-body">
        <div className="kinds" role="group" aria-label="Что строим">
          {(['house', 'flat'] as const).map((k) => <button key={k} aria-pressed={k === kind} onClick={() => { setKind(k); writeSetting('kind', k) }}>{KINDS[k].name}</button>)}
        </div>
        <h1>{title}</h1>
        <p className="lead">{lead}</p>
        <VoiceInput large busy={busy} error={error} placeholder={placeholder} action="Построить" onSubmit={submit} />
        <div className="examples">
          <p>Например:</p>
          <ul>{examples.map((e) => <li key={e}><button disabled={!!busy} onClick={() => submit(e)}>{e}</button></li>)}</ul>
        </div>
        {recent.length > 0 && (
          <nav className="recent" aria-label="Недавние проекты">
            <p>Вы недавно строили:</p>
            <ul>{recent.slice(0, 3).map((r) => <li key={r.id}><Link to={`/p/${r.id}`}>{r.title}</Link></li>)}</ul>
          </nav>
        )}
      </section>
    </main>
  )
}
