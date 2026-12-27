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
