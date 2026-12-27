import { useState } from 'react'
import { readSetting, writeSetting } from '../storage'
import type { Project, Room } from '../types'

function useMoney(project: Project) {
  const { currencies } = project.estimate
  const [code, setCode] = useState(() => readSetting('currency', 'USD'))
  const currency = currencies.find((c) => c.code === code) ?? currencies[0]
  const format = (usd: number, exact = false) => {
    const value = usd * currency.perUsd
    const step = exact ? (value < 10 ? 0.01 : 1) : 10 ** Math.max(0, Math.floor(Math.log10(Math.max(1, value))) - 2)
    const text = (Math.round(value / step) * step).toLocaleString('ru-RU', { maximumFractionDigits: 2 })
    return currency.code === 'USD' ? `$${text}` : `${text} ${currency.symbol}`
  }
  const picker = (
    <label className="currency">Валюта
      <select value={currency.code} onChange={(e) => { setCode(e.target.value); writeSetting('currency', e.target.value) }}>
        {currencies.map((c) => <option key={c.code} value={c.code}>{c.code === 'USD' ? 'Доллары' : c.code === 'RUB' ? 'Рубли' : c.code === 'UZS' ? 'Сумы' : c.code === 'TJS' ? 'Сомони' : c.code}</option>)}
      </select>
    </label>
  )
  return { format, picker }
}

export function RoomsTab({ project, selected, onPick, onEnter }: { project: Project; selected: string | null; onPick: (r: Room) => void; onEnter: (id: string) => void }) {
  const { format, picker } = useMoney(project)
  return (
    <>
      <div className="tab-intro"><p>Рядом с площадью указана отделка комнаты с проводкой, отоплением и работой.</p>{picker}</div>
      {project.building.levels.map((level) => (
        <section key={level.index} className="room-level">
          <h2>{level.name}</h2>
          <ul>
            {level.rooms.map((room) => (
              <li key={room.id} className={room.id === selected ? 'is-selected' : ''}>
                <button className="room-main" onClick={() => onPick(room)}>
                  <span>{room.name}</span>
                  <b>{room.area.toLocaleString('ru-RU')} м²</b>
                  <em>{format(project.estimate.roomCostsUsd[room.id])}</em>
                </button>
                <button className="link" aria-label={`Зайти: ${room.name}`} onClick={() => onEnter(room.id)}>Зайти</button>
              </li>
            ))}
          </ul>
        </section>
      ))}
    </>
  )
}

export function EstimateTab({ project }: { project: Project }) {
  const { format, picker } = useMoney(project)
  const { estimate, building } = project
  return (
    <>
      <div className="total">
        <p>Примерная стоимость с работой</p>
        <strong>{format(estimate.totalUsd)}</strong>
        <p>Материалы {format(estimate.materialsUsd)}, работа {format(estimate.laborUsd)}. Выходит {format(estimate.totalUsd / building.livingArea)} за квадратный метр.</p>
        {picker}
      </div>
      {estimate.sections.map((s) => (
        <details key={s.name} className="section" open={s === estimate.sections[0]}>
          <summary><span>{s.name}</span><b>{format(s.materialsUsd + s.laborUsd)}</b></summary>
          <table>
            <thead><tr><th scope="col">Материал</th><th scope="col">Сколько</th><th scope="col">Цена</th><th scope="col">Сумма</th></tr></thead>
            <tbody>
              {s.lines.map((l) => (
                <tr key={l.key}><th scope="row">{l.name}</th><td>{l.quantity.toLocaleString('ru-RU')} {l.unit}</td><td>{format(l.priceUsd, true)}</td><td>{format(l.totalUsd)}</td></tr>
              ))}
              <tr><th scope="row">Работа</th><td /><td /><td>{format(s.laborUsd)}</td></tr>
            </tbody>
          </table>
        </details>
      ))}
      <p className="hint">Количество посчитано по вашему плану, цены и курсы взяты из справочника и отличаются от местных. Перед стройкой проект должен проверить инженер.</p>
    </>
  )
}

const SWATCHES: [keyof Project['design']['palette'], string][] = [
  ['facade', 'Фасад'], ['facadeAccent', 'Дерево на фасаде'], ['roof', 'Крыша'], ['frame', 'Рамы'], ['wall', 'Стены'], ['accentWall', 'Акцентная стена'],
  ['floor', 'Паркет'], ['tile', 'Плитка'], ['furniture', 'Мебель'], ['fabric', 'Ткань'], ['accent', 'Акцент'],
]
const MATERIALS: Record<string, string> = { AeratedConcrete: 'газоблок', Brick: 'кирпич', Wood: 'клееный брус', Concrete: 'монолитный бетон' }
const ROOFS = { Flat: 'плоская', Gable: 'двускатная', Hip: 'вальмовая' }

export function DesignTab({ project }: { project: Project }) {
  const { design, building } = project
  return (
    <>
      <h2 className="design-name">{design.name}</h2>
      <p className="design-text">{design.description}</p>
      {project.site && <p className="design-text">Стены: {MATERIALS[project.brief.wallMaterial]}. Крыша: {ROOFS[building.roof]}.</p>}
      <ul className="swatches">{SWATCHES.filter(([k]) => project.site || !['facade', 'facadeAccent', 'roof'].includes(k)).map(([key, label]) => <li key={key}><i style={{ background: design.palette[key] }} />{label}</li>)}</ul>
      <h3>Другой стиль</h3>
      <p className="hint">Скажите «в стиле лофт», «классика», «скандинавский», «восточный», «минимализм» или «современный».</p>
      <h3>Что вы сказали</h3>
      <ol className="said">{project.utterances.map((u, i) => <li key={i}>{u}</li>)}</ol>
    </>
  )
}

type Extra = [feature: string, name: string, phrase: string]
const YARD: Extra[] = [
  ['Pool', 'Бассейн', 'бассейн'], ['Parking', 'Парковка', 'парковку'], ['Jacuzzi', 'Джакузи', 'джакузи'], ['Fountain', 'Фонтан', 'фонтан'],
  ['Gazebo', 'Беседка', 'беседку'], ['Barbecue', 'Мангал', 'мангал'], ['Playground', 'Детская площадка', 'детскую площадку'],
  ['SportsCourt', 'Спортплощадка', 'спортплощадку'], ['Garden', 'Сад и огород', 'огород'],
]
const HOUSE: Extra[] = [
  ['Garage', 'Гараж', 'гараж'], ['Terrace', 'Терраса', 'террасу'], ['Basement', 'Подвал', 'подвал'], ['Attic', 'Мансарда', 'мансарду'], ['SolarPanels', 'Солнечные панели', 'солнечные панели'],
]
const INSIDE: Extra[] = [
  ['Sauna', 'Сауна', 'сауну'], ['Gym', 'Спортзал', 'спортзал'], ['Cinema', 'Кинозал', 'кинозал'], ['GameRoom', 'Игровая', 'игровую'], ['Office', 'Кабинет', 'кабинет'],
  ['Library', 'Библиотека', 'библиотеку'], ['GuestRoom', 'Гостевая', 'гостевую'], ['PrayerRoom', 'Молитвенная комната', 'молитвенную комнату'],
  ['WinterGarden', 'Зимний сад', 'зимний сад'], ['Laundry', 'Постирочная', 'постирочную'], ['Pantry', 'Кладовая', 'кладовую'],
  ['Fireplace', 'Камин', 'камин'], ['UnderfloorHeating', 'Тёплый пол', 'теплый пол'], ['SmartHome', 'Умный дом', 'умный дом'],
]

const ROOM_TYPES = new Set(['Sauna', 'Gym', 'Cinema', 'GameRoom', 'Office', 'Library', 'GuestRoom', 'PrayerRoom', 'WinterGarden', 'Laundry', 'Pantry'])
/** Что можно поставить и в дом, и во двор. */
const YARD_TOO = new Set(['Sauna', 'Pool', 'Parking'])
const plural = (n: number) => (n % 10 === 1 && n % 100 !== 11 ? 'спальня' : [2, 3, 4].includes(n % 10) && ![12, 13, 14].includes(n % 100) ? 'спальни' : 'спален')

/** Выбор этажа для комнат; отправляет те же фразы, которые можно сказать. */
function Places({ project, busy, onSubmit }: { project: Project; busy: boolean; onSubmit: (text: string) => void }) {
  const { levels } = project.building
  const { features, placements = [] } = project.brief
  if (!project.site) return null
  const has = (f: string) => features.includes(f) || (f === 'Sauna' && features.includes('YardSauna'))
  const rooms: [string, string][] = [
    ['Kitchen', 'Кухня'], ['Living', 'Гостиная'],
    ...[...YARD, ...INSIDE].filter(([f]) => (ROOM_TYPES.has(f) || YARD_TOO.has(f)) && has(f)).map(([f, name]): [string, string] => [f, name]),
  ]
  const floors = levels.filter((l) => l.index >= 0)
  const where = (index: number) => (index < 0 ? 'в подвале' : `на ${index + 1}-м этаже`)
  const bedrooms = floors.map((l) => ({ level: l, count: l.rooms.filter((r) => r.type === 'Bedroom' || r.type === 'MasterBedroom').length }))
  const total = bedrooms.reduce((s, b) => s + b.count, 0)
  const change = (index: number, by: number) => {
    const counts = bedrooms.map(({ level, count }) => {
      // Главная спальня, которой назвали этаж, уже учтена отдельно.
      const own = placements.some((p) => p.type === 'MasterBedroom' && p.level === level.index) ? 1 : 0
      const n = Math.max(0, count + (level.index === index ? by : 0) - own)
      return `${n} ${plural(n)} ${where(level.index)}`
    })
    onSubmit([`всего ${total + by} ${plural(total + by)}`, ...counts].join(', '))
  }
  return (
    <section className="extras">
      <h2>Где стоит</h2>
      <ul className="places">
        {rooms.map(([feature, name]) => {
          const level = levels.find((l) => l.rooms.some((r) => r.type === feature))?.index
          const inYard = YARD_TOO.has(feature) && level === undefined && (feature !== 'Sauna' || features.includes('YardSauna'))
          return (
            <li key={feature}>
              <label>{name}
                <select disabled={busy} value={inYard ? 'yard' : level ?? ''} onChange={(e) => onSubmit(`${name.toLowerCase()} ${e.target.value === 'yard' ? 'во дворе' : where(Number(e.target.value))}`)}>
                  {level === undefined && !inYard && <option value="">Не поместилась</option>}
                  {feature !== 'Living' && <option value="-1">Подвал</option>}
                  {feature !== 'Parking' && floors.map((l) => <option key={l.index} value={l.index}>{l.name}</option>)}
                  {YARD_TOO.has(feature) && <option value="yard">Во дворе</option>}
                </select>
              </label>
            </li>
          )
        })}
      </ul>
      <h3>Спальни</h3>
      <ul className="floor-counts">
        {bedrooms.map(({ level, count }) => (
          <li key={level.index}>
            <span>{level.name}</span>
            <button disabled={busy || count === 0 || total === 1} aria-label={`Убрать спальню: ${level.name.toLowerCase()}`} onClick={() => change(level.index, -1)}>−</button>
            <b>{count}</b>
            <button disabled={busy || total >= 12} aria-label={`Добавить спальню: ${level.name.toLowerCase()}`} onClick={() => change(level.index, 1)}>+</button>
          </li>
        ))}
      </ul>
    </section>
  )
}

export function AddTab({ project, busy, error, onSubmit }: { project: Project; busy: boolean; error: string | null; onSubmit: (text: string) => void }) {
  const chosen = project.brief.features
  const group = (title: string, extras: Extra[]) => (
    <section className="extras" key={title}>
      <h2>{title}</h2>
      <div>
        {extras.map(([feature, name, phrase]) => {
          const on = chosen.includes(feature) || (feature === 'Sauna' && chosen.includes('YardSauna'))
          return <button key={feature} aria-pressed={on} disabled={busy} onClick={() => onSubmit(`${on ? 'убери' : 'добавь'} ${phrase}`)}>{name}</button>
        })}
      </div>
    </section>
  )
  return (
    <>
      <p className="hint">Нажмите, чтобы добавить, и ещё раз, чтобы убрать. То же самое можно сказать голосом. План и смета пересчитаются.</p>
      {error && <p className="voice-error" role="alert">{error}</p>}
      {project.notes.length > 0 && <div className="notes"><ul>{project.notes.map((n) => <li key={n}>{n}</li>)}</ul></div>}
      <Places project={project} busy={busy} onSubmit={onSubmit} />
      {project.site && group('Во дворе', YARD)}
      {project.site && group('К дому', HOUSE)}
      {group('Внутри', INSIDE)}
    </>
  )
}
