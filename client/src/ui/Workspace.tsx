import { useCallback, useEffect, useRef, useState } from 'react'
import { HouseScene, type View } from '../three/HouseScene'
import type { WalkState } from '../three/WalkControls'
import type { Project, ProjectResult, Room } from '../types'
import { AddTab, DesignTab, EstimateTab, RoomsTab } from './Tabs'
import { SitePlan } from './SitePlan'
import { Icon } from './Icon'
import { Joystick } from './Joystick'
import { Plan } from './Plan'
import { VoiceInput } from './VoiceInput'

type Tab = 'plan' | 'rooms' | 'estimate' | 'design' | 'add'
const TABS: [Tab, string][] = [['plan', 'План'], ['rooms', 'Комнаты'], ['estimate', 'Смета'], ['design', 'Дизайн'], ['add', 'Добавить']]

/** «Покажи кухню» ведёт в комнату; всё остальное считается правкой проекта. */
function roomFromPhrase(text: string, project: Project): Room | null {
  const phrase = text.toLowerCase().replaceAll('ё', 'е')
  const command = phrase.match(/(?:^|\s)(?:покажи|перейди|зайди|зайти|иди|пойдем|открой|отведи|pokazhi|pereydi|zaydi)\s+(.*)/)
  if (!command) return null
  const words = command[1].split(/[^а-я0-9]+/).filter((w) => w.length > 3 || /^\d+$/.test(w))
  let best: Room | null = null, score = 0
  for (const room of project.building.levels.flatMap((l) => l.rooms)) {
    const name = room.name.toLowerCase().replaceAll('ё', 'е').split(/[^а-я0-9]+/)
    const s = words.filter((w) => name.some((n) => (/^\d+$/.test(w) ? n === w : n.length > 3 && n.slice(0, 4) === w.slice(0, 4)))).length
    if (s > score && words.some((w) => !/^\d+$/.test(w) && name.some((n) => n.slice(0, 4) === w.slice(0, 4)))) { best = room; score = s }
  }
  return best
}

export function Workspace({ result, busy, error, onSubmit, onHome, speaking, onSpeak, voiceOn, onToggleVoice }: {
  result: ProjectResult; busy: string | null; error: string | null
  onSubmit: (text: string) => void; onHome: () => void
  speaking: boolean; onSpeak: () => void; voiceOn: boolean; onToggleVoice: () => void
}) {
  const { project } = result
  const [tab, setTab] = useState<Tab>('plan')
  const [view, setView] = useState<View>('all')
  const [siteShown, setSiteShown] = useState(false)
  const [selected, setSelected] = useState<string | null>(null)
  const [evening, setEvening] = useState(false)
  const [walk, setWalk] = useState<{ roomId: string | null; stamp: number } | null>(null)
  const [here, setHere] = useState<{ level: number; room: Room | null }>({ level: 0, room: null })
  const [panelOpen, setPanelOpen] = useState(() => innerWidth > 900)
  const marker = useRef<SVGGElement>(null)
  const last = useRef<{ level: number; room: string | null }>({ level: 0, room: null })

  useEffect(() => { setSelected(null); setWalk(null); if (!project.site) setSiteShown(false); setView((v) => (v === 'all' || project.building.levels.some((l) => l.index === v) ? v : 'all')) }, [project])

  const enter = useCallback((roomId: string | null = null) => setWalk({ roomId, stamp: Date.now() }), [])
  const leave = useCallback(() => setWalk(null), [])
  const pick = useCallback((room: Room) => {
    const level = project.building.levels.find((l) => l.rooms.some((r) => r.id === room.id))!
    setView(level.index)
    setSiteShown(false)
    setSelected((s) => (s === room.id ? null : room.id))
  }, [project])

  const onMove = useCallback((s: WalkState) => {
    marker.current?.setAttribute('transform', `translate(${s.x} ${s.z}) rotate(${(-s.yaw * 180) / Math.PI})`)
    const room = s.room?.id ?? null
    if (last.current.level === s.level && last.current.room === room) return
    last.current = { level: s.level, room }
    setHere({ level: s.level, room: s.room })
  }, [])

  const handle = (text: string) => {
    const room = roomFromPhrase(text, project)
    if (room) enter(room.id)
    else onSubmit(text)
  }

  const planLevel = project.building.levels.find((l) => l.index === (view === 'all' ? 0 : view)) ?? project.building.levels[0]
  const walkLevel = project.building.levels.find((l) => l.index === here.level) ?? planLevel
  const selectedRoom = project.building.levels.flatMap((l) => l.rooms).find((r) => r.id === selected) ?? null

  return (
    <main className={`workspace${walk ? ' is-walking' : ''}${panelOpen ? ' has-panel' : ''}`}>
      <div className="scene">
        <HouseScene project={project} view={view} evening={evening} walk={walk} selectedRoom={selected} onMove={onMove} onPickRoom={pick} />
        {busy && <div className="scene-busy" role="status">{busy}</div>}
      </div>

      {!walk && (
        <>
          <aside className="panel" aria-label="Проект">
            <header className="panel-head">
              <button className="wordmark" onClick={onHome}>MyArchitecture</button>
              <h1>{project.title}</h1>
              <div className="panel-tools">
                <button className="quiet" onClick={onSpeak}><Icon name={speaking ? 'stop' : 'sound'} />{speaking ? 'Остановить' : 'Рассказать вслух'}</button>
                <button className="quiet" onClick={onToggleVoice} aria-pressed={voiceOn}><Icon name={voiceOn ? 'sound' : 'mute'} />{voiceOn ? 'Голос включён' : 'Голос выключен'}</button>
              </div>
            </header>
            <div className="tabs" role="tablist">
              {TABS.map(([key, label]) => <button key={key} role="tab" aria-selected={tab === key} onClick={() => setTab(key)}>{label}</button>)}
            </div>
            <div className="panel-body" role="tabpanel">
              {tab === 'plan' && (
                <>
                  <div className="plan-head">
                    <h2>{siteShown ? 'Участок' : planLevel.name}</h2>
                    <p>{siteShown ? `${project.site!.sotkas.toLocaleString('ru-RU')} сот.` : `${Math.round(planLevel.rooms.filter((r) => !r.isOutdoor).reduce((s, r) => s + r.area, 0))} м²`}</p>
                  </div>
                  {(project.site || project.building.levels.length > 1) && (
                    <div className="chips" role="group" aria-label="Что на плане">
                      {project.site && <button aria-pressed={siteShown} onClick={() => { setSiteShown(true); setView('all'); setSelected(null) }}>Участок</button>}
                      {project.building.levels.map((l) => <button key={l.index} aria-pressed={!siteShown && l === planLevel} onClick={() => { setSiteShown(false); setView(l.index); setSelected(null) }}>{l.name}</button>)}
                    </div>
                  )}
                  {siteShown ? <SitePlan project={project} /> : <Plan project={project} level={planLevel} selected={selected} onPick={pick} />}
                  {siteShown ? null : selectedRoom
                    ? <p className="picked"><span>{selectedRoom.name}, {selectedRoom.bounds.width.toLocaleString('ru-RU', { maximumFractionDigits: 1 })} × {selectedRoom.bounds.depth.toLocaleString('ru-RU', { maximumFractionDigits: 1 })} м</span><button className="link" onClick={() => enter(selectedRoom.id)}>Зайти в комнату</button></p>
                    : <p className="hint">Нажмите на комнату, чтобы рассмотреть её или зайти внутрь.</p>}
                  {project.notes.length > 0 && <div className="notes"><h3>Что решили за вас</h3><ul>{project.notes.map((n) => <li key={n}>{n}</li>)}</ul></div>}
                </>
              )}
              {tab === 'rooms' && <RoomsTab project={project} selected={selected} onPick={pick} onEnter={enter} />}
              {tab === 'estimate' && <EstimateTab project={project} />}
              {tab === 'design' && <DesignTab project={project} />}
              {tab === 'add' && <AddTab project={project} busy={!!busy} error={error} onSubmit={onSubmit} />}
            </div>
          </aside>

          <div className="scene-top">
            <button className="round only-small" aria-label={panelOpen ? 'Скрыть план и смету' : 'Показать план и смету'} aria-expanded={panelOpen} onClick={() => setPanelOpen(!panelOpen)}><Icon name={panelOpen ? 'close' : 'panel'} /></button>
            <div className="levels" role="group" aria-label="Что показать">
              <button aria-pressed={view === 'all'} onClick={() => { setView('all'); setSelected(null) }}>{project.site ? 'Весь дом' : 'Снаружи'}</button>
              {project.building.levels.map((l) => <button key={l.index} aria-pressed={view === l.index} onClick={() => { setView(l.index); setSiteShown(false); setSelected(null) }}>{l.name}</button>)}
            </div>
            <button className="round" aria-label={evening ? 'Показать днём' : 'Показать вечером'} onClick={() => setEvening(!evening)}><Icon name={evening ? 'sun' : 'moon'} /></button>
          </div>

          <div className="scene-bottom">
            <button className="enter" onClick={() => enter(selected)}><Icon name="walk" />{selectedRoom ? `Зайти: ${selectedRoom.name.toLowerCase()}` : 'Зайти внутрь'}</button>
            <VoiceInput busy={busy} error={error} placeholder="Что изменить? Например: добавь бассейн" action="Изменить" onSubmit={handle} />
          </div>
        </>
      )}

      {walk && (
        <>
          <div className="walk-top">
            <div className="walk-room" aria-live="polite">
              <strong>{here.room?.name ?? 'Двор'}</strong>
              <span>{here.room ? `${here.room.area.toLocaleString('ru-RU')} м², ${walkLevel.name.toLowerCase()}` : `Участок ${project.site?.sotkas.toLocaleString('ru-RU') ?? ''} сот.`}</span>
            </div>
            <button className="round" aria-label={evening ? 'Показать днём' : 'Показать вечером'} onClick={() => setEvening(!evening)}><Icon name={evening ? 'sun' : 'moon'} /></button>
            <button className="leave" onClick={leave}><Icon name="close" />Выйти</button>
          </div>
          <div className="walk-map">
            <Plan project={project} level={walkLevel} selected={here.room?.id} onPick={(room) => enter(room.id)} compact marker={marker} />
            {project.building.levels.length > 1 && (
              <div className="walk-floors">
                {project.building.levels.map((l) => (
                  <button key={l.index} aria-pressed={l.index === here.level} onClick={() => enter(l.rooms.find((r) => r.type === 'Stairs')!.id)}>{l.name}</button>
                ))}
              </div>
            )}
          </div>
          <p className="walk-help">W A S D или стрелки — идти, мышь — смотреть, Shift — быстрее. Нажмите комнату на плане, чтобы оказаться в ней.</p>
          <Joystick />
        </>
      )}
    </main>
  )
}
