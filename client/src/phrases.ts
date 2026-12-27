import type { Level, Project, Room } from './types'

const PAIRS: [RegExp, string][] = [
  [/shch|sch/g, 'щ'], [/zh/g, 'ж'], [/kh/g, 'х'], [/ch/g, 'ч'], [/sh/g, 'ш'], [/ts/g, 'ц'], [/yo|ye/g, 'е'], [/yu/g, 'ю'], [/ya/g, 'я'],
  [/([аеиоуыэюяaeiou])y/g, '$1й'], [/y/g, 'ы'],
]
const LETTERS: Record<string, string> = {
  a: 'а', b: 'б', c: 'ц', d: 'д', e: 'е', f: 'ф', g: 'г', h: 'х', i: 'и', j: 'ж', k: 'к', l: 'л', m: 'м', n: 'н',
  o: 'о', p: 'п', q: 'к', r: 'р', s: 'с', t: 'т', u: 'у', v: 'в', w: 'в', x: 'х', z: 'з', "'": 'ь', ё: 'е',
}
const clean = (text: string) => PAIRS.reduce((s, [from, to]) => s.replace(from, to), text.toLowerCase()).replace(/[a-z'ё]/g, (c) => LETTERS[c])

const COMMAND = /(?:^|\s)(?:покажи|пере[йы]ди|за[йы]ди|зайти|иди|по[йы]дем|отведи|спустись|спустис|спуститься|поднимись|поднимис|подняться)\s+(.*)/
const ORDINALS: [RegExp, number][] = [[/перв/, 0], [/втор/, 1], [/трет/, 2], [/четверт/, 3]]

function levelIn(phrase: string): number | null {
  if (/подвал|цокол/.test(phrase)) return -1
  if (!/этаж/.test(phrase)) return null
  const digit = phrase.match(/(\d+)(?:-?[а-я]+)?\s*этаж/)
  return digit ? Number(digit[1]) - 1 : ORDINALS.find(([stem]) => stem.test(phrase))?.[1] ?? null
}

export const stairsOf = (level: Level): Room | null => level.rooms.find((r) => r.type === 'Stairs') ?? null

/** «Покажи кухню» и «зайди в подвал» ведут в дом; null — это не просьба пройтись, а правка проекта. */
export function destination(text: string, project: Project): { room: Room | null } | { missing: string } | null {
  const phrase = clean(text).match(COMMAND)?.[1]
  if (!phrase) return null
  const wanted = levelIn(phrase)
  const level = project.building.levels.find((l) => l.index === wanted)
  if (wanted !== null && !level) return { missing: wanted < 0 ? 'В этом доме нет подвала. Скажите «добавь подвал», и он появится.' : `Этажа ${wanted + 1} в этом доме нет. Скажите «добавь этаж», и он появится.` }

  const words = phrase.split(/[^а-я0-9]+/).filter((w) => (w.length > 3 && !/^(подвал|цокол|этаж|перв|втор|трет|четверт)/.test(w)) || (wanted === null && /^\d+$/.test(w)))
  let best: Room | null = null, score = 0
  for (const room of (level ? [level] : project.building.levels).flatMap((l) => l.rooms)) {
    const name = room.name.toLowerCase().replaceAll('ё', 'е').split(/[^а-я0-9]+/)
    const same = (w: string) => name.some((n) => (/^\d+$/.test(w) ? n === w : n.length > 3 && n.slice(0, 4) === w.slice(0, 4)))
    const s = words.filter(same).length
    if (s > score && words.some((w) => !/^\d+$/.test(w) && same(w))) { best = room; score = s }
  }
  if (best) return { room: best }
  return level ? { room: level.index === 0 ? null : stairsOf(level) } : null
}
