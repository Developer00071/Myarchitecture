import type { Level, Project, Rect, Room } from '../types'

export type ItemKind =
  | 'sofa' | 'armchair' | 'coffeeTable' | 'tvUnit' | 'rug' | 'plant' | 'floorLamp' | 'fireplace'
  | 'counter' | 'fridge' | 'diningTable' | 'bed' | 'singleBed' | 'wardrobe' | 'desk' | 'bookshelf' | 'toyBox'
  | 'tub' | 'shower' | 'toilet' | 'sink' | 'rack' | 'washer' | 'boiler' | 'bench' | 'console'
  | 'treadmill' | 'weightBench' | 'dumbbells' | 'saunaBench' | 'saunaStove' | 'screen' | 'cinemaSeats'
  | 'billiard' | 'prayerRug' | 'workbench' | 'car' | 'loungeSet' | 'cafeSet' | 'pool'

/** Центр задней кромки предмета, поворот и размеры. Предмет «смотрит» в локальное +Z. */
export interface Item { kind: ItemKind; level: number; x: number; z: number; rot: number; w: number; d: number; solid: boolean }

type Side = 'back' | 'front' | 'left' | 'right'
interface Box { x0: number; z0: number; x1: number; z1: number }

const overlaps = (a: Box, b: Box, gap = 0) => a.x0 < b.x1 + gap && b.x0 < a.x1 + gap && a.z0 < b.z1 + gap && b.z0 < a.z1 + gap
const opposite: Record<Side, Side> = { back: 'front', front: 'back', left: 'right', right: 'left' }

export function itemBox(i: Item): Box {
  const sin = Math.round(Math.sin(i.rot)), cos = Math.round(Math.cos(i.rot))
  const cx = i.x + (sin * i.d) / 2, cz = i.z + (cos * i.d) / 2
  const hx = sin ? i.d / 2 : i.w / 2, hz = sin ? i.w / 2 : i.d / 2
  return { x0: cx - hx, x1: cx + hx, z0: cz - hz, z1: cz + hz }
}

/** Расставляет предметы вдоль стен, не перекрывая двери и проходы; высокие предметы не ставит под окна. */
class RoomLayout {
  readonly items: Item[] = []
  private readonly taken: Box[] = []
  private readonly windows: Record<Side, [number, number][]> = { back: [], front: [], left: [], right: [] }
  readonly in: Box

  constructor(room: Room, private readonly level: Level) {
    const b: Rect = room.bounds
    this.in = { x0: b.x + 0.07, z0: b.z + 0.07, x1: b.right - 0.07, z1: b.bottom - 0.07 }
    for (const wall of level.walls) {
      if (wall.roomA !== room.id && wall.roomB !== room.id) continue
      const side: Side = wall.isVertical ? (wall.roomB === room.id ? 'left' : 'right') : wall.roomB === room.id ? 'back' : 'front'
      for (const o of wall.openings) {
        const from = (wall.isVertical ? wall.z1 : wall.x1) + o.offset
        const to = from + o.width
        if (o.kind === 'Window') { if (o.sill < 1.3) this.windows[side].push([from, to]); continue }
        const reach = o.kind === 'GarageGate' ? 0.2 : o.kind === 'Passage' ? 0.5 : 0.85
        this.taken.push(
          side === 'back' ? { x0: from, x1: to, z0: this.in.z0, z1: this.in.z0 + reach }
          : side === 'front' ? { x0: from, x1: to, z0: this.in.z1 - reach, z1: this.in.z1 }
          : side === 'left' ? { z0: from, z1: to, x0: this.in.x0, x1: this.in.x0 + reach }
          : { z0: from, z1: to, x0: this.in.x1 - reach, x1: this.in.x1 })
      }
    }
  }

  get width() { return this.in.x1 - this.in.x0 }
  get depth() { return this.in.z1 - this.in.z0 }

  wall(kind: ItemKind, w: number, d: number, sides: Side[], options: { tall?: boolean; at?: number; solid?: boolean; front?: number } = {}): Item | null {
    const { tall = false, at = 0.5, solid = true, front = 0 } = options
    for (const side of sides) {
      const along = side === 'back' || side === 'front'
      const start = along ? this.in.x0 : this.in.z0
      const length = along ? this.width : this.depth
      if (length < w) continue
      const goal = start + w / 2 + (length - w) * at
      const spots: number[] = []
      for (let c = start + w / 2; c <= start + length - w / 2 + 0.001; c += 0.1) spots.push(c)
      spots.push(goal)
      spots.sort((a, b) => Math.abs(a - goal) - Math.abs(b - goal))
      for (const c of spots) {
        if (tall && this.windows[side].some(([a, b]) => a < c + w / 2 && b > c - w / 2)) continue
        const item: Item = {
          kind, level: this.level.index, w, d, solid,
          x: along ? c : side === 'left' ? this.in.x0 : this.in.x1,
          z: along ? (side === 'back' ? this.in.z0 : this.in.z1) : c,
          rot: side === 'back' ? 0 : side === 'front' ? Math.PI : side === 'left' ? Math.PI / 2 : -Math.PI / 2,
        }
        if (this.fits(itemBox({ ...item, d: d + front }))) return this.keep(item)
      }
    }
    return null
  }

  /** Ставит предмет на свободное место, ближайшее к точке (по умолчанию — к центру комнаты). */
  free(kind: ItemKind, w: number, d: number, options: { gap?: number; x?: number; z?: number; solid?: boolean; turn?: boolean } = {}): Item | null {
    const { gap = 0.45, solid = true, turn = false } = options
    const gx = options.x ?? (this.in.x0 + this.in.x1) / 2, gz = options.z ?? (this.in.z0 + this.in.z1) / 2
    let best: Item | null = null, distance = Infinity
    for (const rot of turn ? [0, Math.PI / 2] : [0]) {
      const hx = rot ? d / 2 : w / 2, hz = rot ? w / 2 : d / 2
      for (let x = this.in.x0 + hx + gap; x <= this.in.x1 - hx - gap + 0.001; x += 0.15)
        for (let z = this.in.z0 + hz + gap; z <= this.in.z1 - hz - gap + 0.001; z += 0.15) {
          const far = (x - gx) ** 2 + (z - gz) ** 2 + (rot ? 0.01 : 0)
          if (far >= distance) continue
          if (this.taken.some((t) => overlaps(t, { x0: x - hx, x1: x + hx, z0: z - hz, z1: z + hz }, gap))) continue
          distance = far
          best = { kind, level: this.level.index, w, d, solid, rot, x: rot ? x - d / 2 : x, z: rot ? z : z - d / 2 }
        }
    }
    return best && this.keep(best)
  }

  /** Ставит предмет перед другим, на заданном расстоянии. */
  before(anchor: Item, kind: ItemKind, w: number, d: number, distance: number, solid = true): Item | null {
    const item: Item = {
      kind, level: this.level.index, w, d, solid, rot: anchor.rot,
      x: anchor.x + Math.sin(anchor.rot) * (anchor.d + distance), z: anchor.z + Math.cos(anchor.rot) * (anchor.d + distance),
    }
    const box = itemBox(item)
    if (!solid) return box.x0 > this.in.x0 && box.x1 < this.in.x1 && box.z0 > this.in.z0 && box.z1 < this.in.z1 ? (this.items.push(item), item) : null
    return this.fits(box) ? this.keep(item) : null
  }

  /** Ставит предмет в центр комнаты, оставляя вокруг ровную дорожку. */
  center(kind: ItemKind, w: number, d: number): Item {
    return this.keep({ kind, level: this.level.index, w, d, solid: true, rot: 0, x: (this.in.x0 + this.in.x1) / 2, z: (this.in.z0 + this.in.z1 - d) / 2 })
  }

  sideOf(item: Item): Side {
    return Math.abs(item.rot) < 0.1 ? 'back' : Math.abs(item.rot) > 3 ? 'front' : item.rot > 0 ? 'left' : 'right'
  }

  private fits(b: Box) {
    return b.x0 >= this.in.x0 - 0.01 && b.x1 <= this.in.x1 + 0.01 && b.z0 >= this.in.z0 - 0.01 && b.z1 <= this.in.z1 + 0.01
      && !this.taken.some((t) => overlaps(t, b, -0.01))
  }

  private keep(item: Item) {
    this.items.push(item)
    this.taken.push(itemBox(item))
    return item
  }
}

const every: Side[] = ['back', 'left', 'right', 'front']

function seating(r: RoomLayout, big: boolean, tvSides: Side[] = ['right', 'back', 'left']) {
  const tv = r.wall('tvUnit', big ? 2 : 1.4, 0.42, tvSides, { tall: true, at: 0.7 })
  const facing = tv ? opposite[r.sideOf(tv)] : 'left'
  const at = tv ? (tv.rot === 0 || Math.abs(tv.rot) > 3 ? (tv.x - r.in.x0) / r.width : (tv.z - r.in.z0) / r.depth) : 0.6
  const sides: Side[] = [facing, 'front', 'left', 'back', 'right']
  const sofa = (big ? r.wall('sofa', 2.6, 0.95, sides, { at }) : null) ?? r.wall('sofa', 1.9, 0.9, sides, { at }) ?? r.wall('sofa', 1.5, 0.85, sides, { at })
  if (sofa) {
    r.before(sofa, 'rug', big ? 2.8 : 2, big ? 1.9 : 1.4, 0.15, false)
    if (big) r.before(sofa, 'coffeeTable', 1.1, 0.6, 0.55)
  }
}

function furnishRoom(room: Room, level: Level, project: Project): Item[] {
  const r = new RoomLayout(room, level)
  const area = room.area
  switch (room.type) {
    case 'Living': case 'Lounge': case 'Studio':
      if (room.type === 'Living' && project.brief.features.includes('Fireplace')) r.wall('fireplace', 1.4, 0.45, ['left', 'back', 'right'], { tall: true, at: 0.5 })
      if (room.type === 'Studio') {
        r.wall('bed', area > 18 ? 1.6 : 1.4, 2.05, ['left', 'front', 'back'], { at: 0 })
        r.wall('wardrobe', 1.4, 0.6, every, { tall: true, at: 0 })
      }
      seating(r, area > 17)
      if (area > 20) r.wall('armchair', 0.85, 0.85, ['front', 'left', 'back'], { at: 0.95 })
      r.wall('floorLamp', 0.4, 0.4, ['front', 'left', 'back'], { at: 0 })
      r.wall('plant', 0.5, 0.5, ['front', 'left', 'back', 'right'], { at: 1 })
      if (area > 34) r.wall('bookshelf', 1.6, 0.35, every, { tall: true, at: 0.2 })
      break
    case 'Kitchen': {
      const runs: Side[] = r.width >= r.depth ? ['back', 'left', 'right'] : ['left', 'back', 'right']
      r.wall('fridge', 0.7, 0.68, ['left', 'right', 'back'], { tall: true, at: 0 })
      for (const length of [3.6, 3, 2.4, 1.8, 1.2]) if (r.wall('counter', length, 0.62, runs, { at: 0, front: length > 2 ? 0.6 : 0.3 })) break
      if (!r.free('diningTable', area > 18 ? 2.2 : 1.6, area > 14 ? 1.9 : 1.6, { gap: 0.3, turn: true, x: r.in.x0 + r.width * 0.65 })) r.free('diningTable', 1.1, 1.3, { gap: 0.1, turn: true })
      r.wall('plant', 0.45, 0.45, every, { at: 1 })
      break
    }
    case 'MasterBedroom': case 'GuestRoom': case 'Bedroom': {
      const wide = room.type === 'MasterBedroom' ? 1.8 : 1.6
      const sides: Side[] = room.type === 'MasterBedroom' ? ['left', 'right', 'back', 'front'] : ['right', 'left', 'front', 'back']
      const bed = r.wall('bed', wide + (area > 11 ? 1 : 0), 2.1, sides, { front: 0.5 }) ?? r.wall('bed', 1.4, 2.05, sides) ?? r.wall('singleBed', 0.9, 2, every, { at: 1 })
      if (bed && area > 11) r.before(bed, 'rug', wide + 0.8, 1, -0.7, false)
      r.wall('wardrobe', area > 13 ? 2 : 1.2, 0.6, every, { tall: true, at: 1 })
      if (area > 15) r.wall('desk', 1.2, 0.6, ['front', 'left', 'back', 'right'], { at: 0, front: 0.6 })
      r.wall('plant', 0.4, 0.4, every, { at: 1 })
      break
    }
    case 'ChildrenRoom':
      r.wall('singleBed', 0.95, 2, ['right', 'front', 'back', 'left'], { at: 1 })
      if (area > 15) r.wall('singleBed', 0.95, 2, ['right', 'front', 'back', 'left'], { at: 0 })
      r.wall('desk', 1.2, 0.6, ['front', 'back', 'left'], { at: 0.3, front: 0.6 })
      r.wall('wardrobe', 1.2, 0.55, every, { tall: true, at: 0 })
      r.wall('toyBox', 0.9, 0.45, every)
      r.free('rug', 1.5, 1.5, { gap: 0.1, solid: false })
      break
    case 'Bathroom': case 'Ensuite':
      if (!r.wall('tub', 1.65, 0.75, ['back', 'front', 'right', 'left'], { at: 1 }))
        r.wall('shower', 0.9, 0.9, ['back', 'front', 'right', 'left'], { at: 1, tall: true }) ?? r.wall('shower', 0.8, 0.7, every, { at: 1, tall: true })
      r.wall('sink', 0.8, 0.48, ['right', 'left', 'back', 'front'], { at: 0.4, tall: true, front: 0.4 }) ?? r.wall('sink', 0.55, 0.42, every, { tall: true })
      r.wall('toilet', 0.4, 0.68, ['left', 'right', 'back', 'front'], { front: 0.3 }) ?? r.wall('toilet', 0.4, 0.62, every)
      if (area > 9) r.wall('shower', 0.9, 0.9, every, { at: 0, tall: true })
      break
    case 'Wardrobe':
      r.wall('rack', Math.min(2.4, Math.max(r.width, r.depth) - 0.2), 0.5, r.width > r.depth ? ['back', 'front'] : ['right', 'left'], { tall: true })
      if (Math.min(r.width, r.depth) > 1.9) r.wall('rack', Math.min(2, Math.max(r.width, r.depth) - 0.4), 0.5, r.width > r.depth ? ['front', 'back'] : ['left', 'right'], { tall: true, at: 1 })
      break
    case 'Pantry':
      r.wall('bookshelf', Math.min(1.8, r.width - 0.1), 0.4, ['back', 'front'], { tall: true })
      r.wall('bookshelf', Math.min(1.6, r.depth - 1), 0.4, ['right', 'left'], { tall: true })
      break
    case 'Laundry':
      r.wall('washer', 1.25, 0.62, ['back', 'front', 'right', 'left'], { at: 1 })
      r.wall('bookshelf', 0.8, 0.35, every, { tall: true, at: 1 })
      break
    case 'Boiler':
      r.wall('boiler', 0.7, 0.6, ['back', 'front', 'right'], { tall: true, at: 1 })
      r.wall('bookshelf', 0.8, 0.35, ['right', 'left'], { tall: true, at: 1 })
      break
    case 'Office': case 'Library': case 'Workshop':
      r.wall(room.type === 'Workshop' ? 'workbench' : 'desk', 1.5, 0.7, ['front', 'back', 'left', 'right'], { front: 0.7 })
      r.wall('bookshelf', 2, 0.35, ['right', 'left', 'back', 'front'], { tall: true }) ?? r.wall('bookshelf', 1.1, 0.35, every, { tall: true })
      if (room.type === 'Library') r.wall('bookshelf', 2, 0.35, every, { tall: true })
      if (area > 11 && room.type !== 'Workshop') r.wall('armchair', 0.85, 0.85, every, { at: 1 })
      r.wall('plant', 0.45, 0.45, every, { at: 1 })
      break
    case 'Gym':
      r.wall('dumbbells', 1.4, 0.45, ['left', 'back', 'right'])
      r.wall('treadmill', 0.8, 1.7, ['front', 'back', 'right'], { at: 0.2 })
      if (area > 16) r.wall('treadmill', 0.8, 1.7, ['front', 'back', 'right'], { at: 0.5 })
      r.free('weightBench', 1.3, 1.3)
      break
    case 'Sauna':
      r.wall('saunaBench', Math.max(r.width, 1.4), 1.05, ['back', 'front', 'right'], { tall: true })
      r.wall('saunaStove', 0.5, 0.45, ['right', 'left', 'front', 'back'], { tall: true, at: 1 })
      break
    case 'Cinema': {
      const screen = r.wall('screen', Math.min(3, r.width - 0.4), 0.15, ['back', 'front', 'left'], { tall: true })
      if (screen) {
        r.before(screen, 'cinemaSeats', Math.min(3, r.width - 1), 0.95, 2.1)
        r.before(screen, 'cinemaSeats', Math.min(3, r.width - 1), 0.95, 3.7)
      }
      break
    }
    case 'GameRoom':
      r.free('billiard', 2.4, 1.35, { gap: 0.6, turn: true })
      r.wall('sofa', 1.9, 0.9, every)
      break
    case 'PrayerRoom':
      r.wall('bookshelf', 1, 0.3, every, { tall: true, at: 1 })
      r.free('prayerRug', 0.75, 1.2, { gap: 0.1, solid: false })
      break
    case 'WinterGarden':
      for (const at of [0, 1, 0.5]) { r.wall('plant', 0.6, 0.6, ['front'], { at }); r.wall('plant', 0.6, 0.6, ['left', 'right'], { at }) }
      r.free('cafeSet', 1.4, 0.9, { gap: 0.2 })
      break
    case 'Entrance':
      r.wall('wardrobe', Math.min(1.8, r.depth - 1), 0.5, ['left', 'right'], { tall: true })
      r.wall('bench', 1, 0.4, ['right', 'left'])
      break
    case 'Hall':
      r.wall('console', 1.1, 0.3, ['front', 'back'], { at: 0.6 })
      break
    case 'Pool':
      r.center('pool', room.bounds.width - 1.8, room.bounds.depth - 1.6)
      break
    case 'Garage': case 'Parking':
      r.wall('car', 1.9, 4.5, ['back'], { at: r.width > 5 ? 0.15 : 0.5 })
      if (r.width > 5) r.wall('car', 1.9, 4.5, ['back'], { at: 0.85 })
      r.wall('bookshelf', 1.4, 0.4, ['right', 'left', 'back'], { tall: true, at: 0 })
      break
    case 'Terrace':
      r.wall('loungeSet', Math.min(2.6, r.width - 1), Math.min(2, r.depth - 0.3), ['back', 'left'], { at: 0.9 })
      r.wall('plant', 0.6, 0.6, ['back'], { at: 0 })
      break
    case 'Balcony':
      r.wall('cafeSet', 1.4, 0.8, ['left', 'right', 'front'], { at: 0 })
      r.wall('plant', 0.4, 0.4, ['right'], { at: 1 })
      break
  }
  return r.items
}

export const furnish = (project: Project): Item[] =>
  project.building.levels.flatMap((level) => level.rooms.flatMap((room) => furnishRoom(room, level, project)))
