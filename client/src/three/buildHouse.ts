import * as THREE from 'three'
import type { Building, Level, Opening, Project, Rect, Room, Wall } from '../types'
import { Batch } from './batch'
import { drawItem } from './drawItem'
import { furnish, itemBox, type Item } from './furnish'
import { createMaterials } from './materials'
import { createSigns } from './signs'

export interface Collider { x0: number; x1: number; z0: number; z1: number; y0: number; y1: number }
export interface Door { pivot: THREE.Object3D; x: number; y: number; z: number; swing: number }
export interface LevelModel { index: number; body: THREE.Group; ceiling: THREE.Group; cut: THREE.Group }
export interface HouseModel {
  root: THREE.Group; levels: LevelModel[]; roof: THREE.Group; site: THREE.Group
  doors: Door[]; colliders: Collider[]; items: Item[]
  lamp: THREE.MeshStandardMaterial; groundY: number
  floorAt(x: number, z: number, y: number): number
  dispose(): void
}

const INNER = 0.06
const OUTER = 0.26
const CLEAR = 2.8
const GROUND = -0.15

export function buildHouse(project: Project): HouseModel {
  const { building, site } = project
  const materials = createMaterials(project.design, building.roof === 'Flat')
  const colliders: Collider[] = []
  const doors: Door[] = []
  const items = furnish(project)
  const isHouse = project.brief.kind === 'House'
  const groundY = isHouse ? GROUND : -((project.brief.apartmentFloor ?? 5) - 1) * building.levelHeight - 0.4
  const top = building.levels[building.levels.length - 1].index
  const root = new THREE.Group()

  const levels = building.levels.map((level): LevelModel => {
    const body = new Batch(), ceiling = new Batch(), cut = new Batch()
    const y = level.elevation
    drawFloors(body, ceiling, level, building, items)
    const exteriorEnds = new Set(level.walls.filter((w) => w.isExterior).flatMap((w) => [endKey(w, 'start'), endKey(w, 'end')]))
    const model = new THREE.Group()
    for (const wall of level.walls) drawWall(body, cut, model, wall, level, exteriorEnds)
    for (const item of items.filter((i) => i.level === level.index)) {
      body.at(item.x, y, item.z, item.rot, () => drawItem(body, item))
      if (!item.solid) continue
      const box = itemBox(item)
      const m = 0.08
      colliders.push({ x0: box.x0 + m, x1: box.x1 - m, z0: box.z0 + m, z1: box.z1 - m, y0: y, y1: y + 1 })
    }
    for (const room of level.rooms) {
      if (room.type === 'Garage') {
        const g = room.bounds
        ceiling.box('roof', g.x + OUTER + 0.01, building.levelHeight, g.z - OUTER - 0.25, g.right + OUTER + 0.25, building.levelHeight + 0.25, g.bottom + OUTER + 0.25)
      }
      if (room.isOutdoor) drawOutdoor(body, room, level, building, colliders)
      else if (room.type !== 'Stairs') drawLamp(ceiling, room, y)
    }
    if (building.staircase && level.index < top) drawStairs(body, building, level, colliders)
    model.add(body.build(materials))
    const parts = { index: level.index, body: model, ceiling: ceiling.build(materials), cut: cut.build(materials) }
    root.add(parts.body, parts.ceiling, parts.cut)
    return parts
  })

  const roofBatch = new Batch()
  if (isHouse) drawRoof(roofBatch, project)
  const roof = roofBatch.build(materials)
  const signs = createSigns(building)
  for (const level of levels) for (const sign of signs.of(level.index)) level.body.add(sign)
  const siteBatch = new Batch()
  if (site) drawSite(siteBatch, project, colliders)
  else drawCity(siteBatch, project, groundY)
  const siteGroup = siteBatch.build(materials)
  root.add(roof, siteGroup)

  return {
    root, levels, roof, site: siteGroup, doors, colliders, items, lamp: materials.lamp, groundY,
    floorAt: createFloorLookup(project),
    dispose() {
      root.traverse((o) => { if (o instanceof THREE.Mesh) o.geometry.dispose() })
      for (const m of Object.values(materials)) { m.map?.dispose(); m.dispose() }
      signs.dispose()
    },
  }

  /** Стена — два слоя: у каждой стороны своя отделка. Снаружи слой толще и покрыт фасадом. */
  function drawWall(b: Batch, cut: Batch, model: THREE.Group, wall: Wall, level: Level, ends: Set<string>) {
    const y = level.elevation
    const find = (id: string | null) => level.rooms.find((r) => r.id === id) ?? null
    const a = find(wall.roomA), c = find(wall.roomB)
    const start = wall.isVertical ? wall.z1 : wall.x1
    const line = wall.isVertical ? wall.x1 : wall.z1
    const lowSide = a ? INNER : OUTER, highSide = c ? INNER : OUTER

    // u — вдоль стены, v — поперёк
    const box = (batch: Batch, material: string, u0: number, u1: number, v0: number, v1: number, y0: number, y1: number) =>
      wall.isVertical
        ? batch.box(material, line + v0, y + y0, u0, line + v1, y + y1, u1)
        : batch.box(material, u0, y + y0, line + v0, u1, y + y1, line + v1)

    // Наружный слой заходит за угол здания, иначе в углах остаётся щель.
    const from = wall.isExterior && !hasNeighbour('start') ? start - OUTER : start
    const to = wall.isExterior && !hasNeighbour('end') ? start + wall.length + OUTER : start + wall.length
    function hasNeighbour(end: 'start' | 'end') {
      const key = endKey(wall, end)
      return ends.has(key.replace(/start|end/, end === 'start' ? 'end' : 'start'))
    }

    const piece = (u0: number, u1: number, y0: number, y1: number, full: boolean) => {
      if (u1 - u0 < 0.001 || y1 - y0 < 0.001) return
      const o0 = u0 === start ? from : u0, o1 = u1 === start + wall.length ? to : u1
      box(b, wallMaterial(a, 'low'), a ? u0 : o0, a ? u1 : o1, -lowSide, 0, y0, y1)
      box(b, wallMaterial(c, 'high'), c ? u0 : o0, c ? u1 : o1, 0, highSide, y0, y1)
      if (y1 >= 3) box(cut, 'cut', wall.isExterior ? o0 : u0, wall.isExterior ? o1 : u1, -lowSide - 0.002, highSide + 0.002, 3, 3.012)
      if (full || y0 === 0) {
        const c0 = wall.isVertical ? { x0: line - lowSide, x1: line + highSide, z0: u0, z1: u1 } : { x0: u0, x1: u1, z0: line - lowSide, z1: line + highSide }
        // Верх чуть ниже потолка, чтобы не цеплять идущего по лестнице этажом выше.
        colliders.push({ ...c0, y0: y, y1: y + 2.6 })
      }
    }

    const accent = level.rooms.find((r) => r.type === 'Living' || r.type === 'MasterBedroom' || r.type === 'Studio')
    function wallMaterial(room: Room | null, side: 'low' | 'high') {
      if (!room) return 'facade'
      if (room.type === 'Sauna') return 'floor'
      if (room.type === 'Garage' || room.type === 'Parking') return 'concrete'
      if (room.isWet) return 'wallTile'
      return room === accent && wall.isVertical && side === 'high' ? 'accentWall' : 'wall'
    }

    let u = start
    for (const o of wall.openings) {
      const o0 = start + o.offset, o1 = o0 + o.width
      piece(u, o0, 0, 3, true)
      piece(o0, o1, 0, o.sill, false)
      piece(o0, o1, o.sill + o.height, 3, false)
      drawOpening(o, o0, o1)
      u = o1
    }
    piece(u, start + wall.length, 0, 3, true)

    function drawOpening(o: Opening, u0: number, u1: number) {
      const y0 = o.sill, y1 = o.sill + o.height
      const middle = (highSide - lowSide) / 2
      const f = 0.055
      const frame = (material: string, x0: number, x1: number, v = middle, t = 0.035) => {
        box(b, material, x0, x0 + f, v - t, v + t, y0, y1)
        box(b, material, x1 - f, x1, v - t, v + t, y0, y1)
        box(b, material, x0, x1, v - t, v + t, y1 - f, y1)
        if (o.kind !== 'Door' && o.kind !== 'EntranceDoor') box(b, material, x0, x1, v - t, v + t, y0, y0 + f)
      }
      const block = (x0: number, x1: number) => {
        const line0 = wall.isVertical ? { x0: line - 0.1, x1: line + 0.1, z0: x0, z1: x1 } : { x0, x1, z0: line - 0.1, z1: line + 0.1 }
        colliders.push({ ...line0, y0: y, y1: y + 2.4 })
      }

      if (o.kind === 'Passage') return
      if (o.kind === 'Window') {
        const panes = Math.max(1, Math.round(o.width / 1.3))
        for (let i = 0; i < panes; i++) frame('frame', u0 + (o.width / panes) * i, u0 + (o.width / panes) * (i + 1))
        box(b, 'glass', u0 + f, u1 - f, middle - 0.008, middle + 0.008, y0 + f, y1 - f)
        if (y0 > 0.3) {
          if (a) box(b, 'white', u0 - 0.05, u1 + 0.05, -lowSide - 0.12, middle, y0 - 0.03, y0)
          else box(b, 'white', u0 - 0.05, u1 + 0.05, middle, highSide + 0.12, y0 - 0.03, y0)
        }
        if (o.sill < 0.3) block(u0, u1)
        return
      }
      if (o.kind === 'GlassDoor') {
        const half = (u0 + u1) / 2
        frame('frame', u0, u1)
        // Одна створка закрыта, вторая сдвинута за неё.
        frame('frame', u0, half, middle + 0.05, 0.02)
        box(b, 'glass', u0 + f, half - f, middle - 0.02, middle - 0.005, y0 + f, y1 - f)
        box(b, 'glass', u0 + f, half - f, middle + 0.045, middle + 0.06, y0 + f, y1 - f)
        block(u0, half)
        return
      }
      if (o.kind === 'GarageGate') {
        for (let i = 0; i < 4; i++) box(b, 'facadeAccent', u0, u1, middle - 0.03, middle + 0.03, (o.height / 4) * i + 0.01, (o.height / 4) * (i + 1) - 0.01)
        block(u0, u1)
        return
      }

      // Дверь с коробкой; полотно — отдельный объект, чтобы открываться перед человеком.
      const entrance = o.kind === 'EntranceDoor'
      const material = entrance ? 'facadeAccent' : 'white'
      frame(entrance ? 'frame' : 'white', u0, u1, middle, (lowSide + highSide) / 2 + 0.012)
      const leaf = new Batch()
      const width = o.width - 2 * f
      leaf.box(material, 0, 0.01, -0.022, width, o.height - f, 0.022)
      for (const s of [-1, 1]) {
        leaf.box('steel', width - 0.16, 1, s * 0.05 - 0.01, width - 0.05, 1.025, s * 0.05 + 0.01)
        leaf.box('steel', width - 0.075, 0.99, Math.min(0, s * 0.05), width - 0.05, 1.03, Math.max(0, s * 0.05))
      }
      const pivot = leaf.build(materials)
      const base = wall.isVertical ? -Math.PI / 2 : 0
      if (wall.isVertical) pivot.position.set(line + middle, y, u0 + f)
      else pivot.position.set(u0 + f, y, line + middle)
      pivot.rotation.y = base
      model.add(pivot)
      if (entrance && !isHouse) { block(u0, u1); return }
      // Открывается внутрь комнаты, а не в холл.
      const inward = c && c.type !== 'Hall' ? -1 : 1
      const center = (u0 + u1) / 2
      doors.push({
        pivot, y, swing: base + (wall.isVertical ? -inward : inward) * 1.45,
        x: wall.isVertical ? line : center, z: wall.isVertical ? center : line,
      })
      pivot.userData.closed = base
    }
  }
}

const endKey = (w: Wall, end: 'start' | 'end') => {
  const line = w.isVertical ? w.x1 : w.z1
  const at = w.isVertical ? (end === 'start' ? w.z1 : w.z2) : end === 'start' ? w.x1 : w.x2
  return `${w.isVertical ? 'v' : 'h'}:${line}:${at}:${w.roomA ? 'a' : ''}${w.roomB ? 'b' : ''}:${end}`
}

function floorMaterial(room: Room) {
  if (room.type === 'Garage' || room.type === 'Parking' || room.type === 'Boiler' || room.type === 'Workshop') return 'concrete'
  return room.isWet || room.type === 'Kitchen' || room.type === 'Entrance' || room.type === 'WinterGarden' ? 'tile' : 'floor'
}

/** Чаша бассейна: внизу дома она утоплена в пол, а над другим этажом стоит на полу. */
function drawPool(b: Batch, room: Room, pool: Rect, y: number, sunken: boolean) {
  const r = room.bounds, w = 0.12
  const top = sunken ? y + 0.03 : y + 0.55, bottom = sunken ? y - 1.4 : y
  if (sunken) {
    b.box('tile', r.x, y - 0.03, r.z, r.right, y, pool.z)
    b.box('tile', r.x, y - 0.03, pool.bottom, r.right, y, r.bottom)
    b.box('tile', r.x, y - 0.03, pool.z, pool.x, y, pool.bottom)
    b.box('tile', pool.right, y - 0.03, pool.z, r.right, y, pool.bottom)
  } else b.box('tile', r.x, y - 0.03, r.z, r.right, y, r.bottom)
  b.box('white', pool.x, bottom, pool.z, pool.right, top, pool.z + w)
  b.box('white', pool.x, bottom, pool.bottom - w, pool.right, top, pool.bottom)
  b.box('white', pool.x, bottom, pool.z + w, pool.x + w, top, pool.bottom - w)
  b.box('white', pool.right - w, bottom, pool.z + w, pool.right, top, pool.bottom - w)
  b.box('blue', pool.x + w, bottom, pool.z + w, pool.right - w, bottom + 0.02, pool.bottom - w)
  b.box('water', pool.x + w, top - 0.14, pool.z + w, pool.right - w, top - 0.1, pool.bottom - w)
  for (const x of [pool.right - 0.75, pool.right - 0.35]) {
    b.box('steel', x, bottom, pool.bottom - w - 0.05, x + 0.04, y + 0.95, pool.bottom - w - 0.01)
    b.box('steel', x, y + 0.91, pool.bottom - w - 0.05, x + 0.04, y + 0.95, pool.bottom + 0.2)
  }
}

function drawFloors(b: Batch, ceiling: Batch, level: Level, building: Building, items: Item[]) {
  const y = level.elevation
  const stairs = building.staircase
  for (const room of level.rooms) {
    if (room.isOutdoor) continue
    const r = room.bounds
    if (room.type === 'Pool') {
      const box = itemBox(items.find((i) => i.kind === 'pool' && i.level === level.index)!)
      drawPool(b, room, { x: box.x0, z: box.z0, right: box.x1, bottom: box.z1, width: box.x1 - box.x0, depth: box.z1 - box.z0 }, y, level.index === building.levels[0].index)
      ceiling.box('ceiling', r.x, y + CLEAR, r.z, r.right, y + 2.96, r.bottom)
      continue
    }
    const hole = room.type === 'Stairs' && stairs
    if (!hole || level.index === stairs.bottomLevel) b.box(floorMaterial(room), r.x, y - 0.03, r.z, r.right, y, r.bottom)
    if (!hole || level.index === stairs.topLevel) ceiling.box('ceiling', r.x, y + CLEAR, r.z, r.right, y + 2.96, r.bottom)
  }
}

function drawLamp(b: Batch, room: Room, y: number) {
  const { x, z, width, depth } = room.bounds
  const long = width > depth * 2.5 ? Math.round(width / 3) : 1
  for (let i = 0; i < long; i++) {
    const cx = x + (width / long) * (i + 0.5), cz = z + depth / 2
    if (room.type === 'Kitchen' || room.type === 'Living') {
      b.cylinder('dark', cx, y + 2.25, cz, 0.008, 0.55, 0.008, 6)
      b.cylinder('lamp', cx, y + 2.08, cz, 0.24, 0.2, 0.1, 24)
    } else b.cylinder('lamp', cx, y + CLEAR - 0.06, cz, 0.2, 0.06, 0.2, 24)
  }
}

function drawStairs(b: Batch, building: Building, level: Level, colliders: Collider[]) {
  const { bounds: r, landingDepth } = building.staircase!
  const y = level.elevation, h = building.levelHeight
  const middle = r.x + r.width / 2
  const run = (r.depth - landingDepth) / 9, rise = h / 18
  for (let i = 0; i < 9; i++) {
    const up = r.bottom - run * i
    b.box('floor', r.x + 0.06, y + rise * (i + 1) - 0.05, up - run - 0.02, middle - 0.04, y + rise * (i + 1), up)
    b.box('white', r.x + 0.06, y + Math.max(0, rise * i - 0.12), up - run, middle - 0.04, y + rise * (i + 1) - 0.05, up - 0.02)
    const back = r.z + landingDepth + run * i, height = y + h / 2 + rise * (i + 1)
    b.box('floor', middle + 0.04, height - 0.05, back, r.right - 0.06, height, back + run + 0.02)
    b.box('white', middle + 0.04, height - rise - 0.12, back + 0.02, r.right - 0.06, height - 0.05, back + run)
  }
  b.box('floor', r.x + 0.06, y + h / 2 - 0.05, r.z + 0.06, r.right - 0.06, y + h / 2, r.z + landingDepth)
  b.box('white', r.x + 0.06, y + h / 2 - 0.2, r.z + 0.06, r.right - 0.06, y + h / 2 - 0.05, r.z + landingDepth)

  // Рейки между маршами служат перилами.
  const last = level.index + 1 === building.staircase!.topLevel
  const height = h + (last ? 1 : 0)
  for (let z = r.z + landingDepth; z < r.bottom - 0.1; z += 0.13) b.box('wood', middle - 0.025, y, z, middle + 0.025, y + height, z + 0.045)
  if (last) b.box('wood', middle - 0.035, y + height, r.z + landingDepth, middle + 0.035, y + height + 0.05, r.bottom - 0.08)
  colliders.push({ x0: middle - 0.03, x1: middle + 0.03, z0: r.z + landingDepth, z1: r.bottom, y0: y, y1: y + height })
}

function drawOutdoor(b: Batch, room: Room, level: Level, building: Building, colliders: Collider[]) {
  const r = room.bounds, y = level.elevation
  if (room.type === 'Terrace') {
    b.box('deck', r.x, y - 0.16, r.z, r.right, y - 0.02, r.bottom - OUTER)
    const h = 2.6
    for (const x of [r.x + 0.1, r.right - 0.1]) {
      b.block('facadeAccent', x, y - 0.15, r.z + 0.12, 0.14, h, 0.14)
      colliders.push({ x0: x - 0.07, x1: x + 0.07, z0: r.z + 0.05, z1: r.z + 0.19, y0: y - 0.2, y1: y + 2 })
    }
    b.box('facadeAccent', r.x, y + h - 0.15, r.z + 0.04, r.right, y + h + 0.03, r.z + 0.2)
    for (let x = r.x + 0.06; x < r.right; x += 0.45) b.box('facadeAccent', x, y + h + 0.03, r.z - 0.1, x + 0.07, y + h + 0.17, r.bottom - OUTER)
    return
  }
  const z0 = building.depth + OUTER, x0 = r.x - OUTER, x1 = r.right
  b.box('concrete', x0, y - 0.2, z0 - 0.02, x1, y - 0.02, r.bottom)
  b.box('glass', x0 + 0.04, y, r.bottom - 0.06, x1 - 0.04, y + 1, r.bottom - 0.045)
  b.box('glass', x0 + 0.04, y, z0, x0 + 0.055, y + 1, r.bottom - 0.05)
  b.box('glass', x1 - 0.055, y, z0, x1 - 0.04, y + 1, r.bottom - 0.05)
  b.box('frame', x0, y + 1, r.bottom - 0.08, x1, y + 1.05, r.bottom - 0.02)
  for (const x of [x0, x1 - 0.06]) b.box('frame', x, y + 1, z0, x + 0.06, y + 1.05, r.bottom - 0.02)
  colliders.push(
    { x0, x1, z0: r.bottom - 0.1, z1: r.bottom + 0.1, y0: y, y1: y + 1.1 },
    { x0: x0 - 0.05, x1: x0 + 0.06, z0, z1: r.bottom, y0: y, y1: y + 1.1 },
    { x0: x1 - 0.06, x1: x1 + 0.05, z0, z1: r.bottom, y0: y, y1: y + 1.1 },
  )
}

function drawRoof(b: Batch, project: Project) {
  const { width: w, depth: d, levels, levelHeight, roof } = project.building
  const y = (levels[levels.length - 1].index + 1) * levelHeight
  const x0 = -OUTER, z0 = -OUTER, x1 = w + OUTER, z1 = d + OUTER
  const solar = project.brief.features.includes('SolarPanels')
  const o = 0.55

  if (roof === 'Flat') {
    b.box('concrete', x0 - 0.35, y, z0 - 0.35, x1 + 0.35, y + 0.22, z1 + 0.35)
    b.box('roof', x0 - 0.38, y + 0.05, z0 - 0.38, x1 + 0.38, y + 0.3, z1 + 0.38)
    if (solar) for (let x = 1; x + 1.7 < w; x += 1.9) for (const z of [d * 0.3, d * 0.65]) b.at(x, y + 0.3, z, 0, () => {
      b.polygon('screen', [[0, 0.1, 1], [1.7, 0.1, 1], [1.7, 0.6, 0], [0, 0.6, 0]])
      b.polygon('steel', [[0, 0.6, 0], [1.7, 0.6, 0], [1.7, 0, 0], [0, 0, 0]].reverse() as [number, number, number][])
    })
  } else {
    const ax = x0 - o, bx = x1 + o, az = z0 - o, bz = z1 + o
    const rise = Math.min(3.4, (d / 2 + o) * 0.62)
    const mid = d / 2
    const inset = roof === 'Hip' ? Math.min((bx - ax) / 2 - 0.4, d / 2 + o) : 0
    const l: [number, number, number] = [ax + inset, y + rise, mid], r: [number, number, number] = [bx - inset, y + rise, mid]
    b.box('ceiling', ax, y - 0.12, az, bx, y, bz)
    b.box('facadeAccent', ax - 0.02, y - 0.16, az - 0.02, bx + 0.02, y - 0.1, bz + 0.02)
    b.polygon('roof', [[ax, y, bz], [bx, y, bz], r, l])
    b.polygon('roof', [[bx, y, az], [ax, y, az], l, r])
    if (roof === 'Hip') {
      b.polygon('roof', [[ax, y, az], [ax, y, bz], l])
      b.polygon('roof', [[bx, y, bz], [bx, y, az], r])
    } else {
      b.polygon('facadeAccent', [[ax, y, az], [ax, y, bz], l])
      b.polygon('facadeAccent', [[bx, y, bz], [bx, y, az], r])
    }
    if (solar) {
      const slope = rise / (bz - mid)
      const level = (z: number) => y + rise - (z - mid) * slope + 0.05
      const from = ax + inset + 0.3, to = bx - inset - 0.3
      for (let x = from; x + 1.1 < Math.max(to, from + 3.4); x += 1.2)
        b.polygon('screen', [[x, level(mid + 2.4), mid + 2.4], [x + 1.1, level(mid + 2.4), mid + 2.4], [x + 1.1, level(mid + 0.6), mid + 0.6], [x, level(mid + 0.6), mid + 0.6]])
    }
  }
  if (project.brief.features.includes('Fireplace')) b.box('concrete', 0.4, y, d * 0.45, 1, y + 3.6, d * 0.45 + 0.6)
}

function tree(b: Batch, x: number, y: number, z: number, size: number, kind: number) {
  b.at(x, y, z, kind, () => {
    b.cylinder('trunk', 0, 0, 0, 0.09 * size, 1.5 * size, 0.06 * size, 8)
    if (kind % 3 === 0) for (let i = 0; i < 3; i++) b.cylinder('leaf', 0, (0.8 + i * 0.95) * size, 0, (1.15 - i * 0.28) * size, 1.4 * size, 0.04, 9)
    else {
      b.sphere('leaf', 0, 2.3 * size, 0, 1.05 * size, 1.1)
      b.sphere('leafLight', 0.6 * size, 1.95 * size, 0.3 * size, 0.7 * size)
      b.sphere('leaf', -0.55 * size, 2 * size, -0.35 * size, 0.75 * size)
    }
  })
}

function drawSite(b: Batch, project: Project, colliders: Collider[]) {
  const { building, site } = project
  const plot = site!.plot
  const ground = building.levels.find((l) => l.index === 0)!
  const garage = ground.rooms.find((r) => r.type === 'Garage')?.bounds
  const entrance = ground.rooms.find((r) => r.type === 'Entrance')!.bounds
  const terrace = ground.rooms.find((r) => r.type === 'Terrace')?.bounds
  const y = GROUND

  // Газон обходит дом: под ним может быть подвал.
  const far = 160
  const hx0 = 0, hx1 = building.width, hz0 = 0, hz1 = building.depth
  const ring = (material: string, x0: number, z0: number, x1: number, z1: number, height: number) => {
    b.box(material, x0, height - 0.1, z0, x1, height, hz0)
    b.box(material, x0, height - 0.1, hz1, x1, height, z1)
    b.box(material, x0, height - 0.1, hz0, hx0, height, hz1)
    b.box(material, hx1, height - 0.1, hz0, x1, height, hz1)
  }
  ring('grass', plot.x - far, plot.z - far, plot.right + far, plot.bottom + far, y - 0.03)
  ring('lawn', plot.x, plot.z, plot.right, plot.bottom, y)
  ring('concrete', -OUTER - 0.05, -OUTER - 0.05, building.width + OUTER + 0.05, building.depth + OUTER + 0.05, y + 0.11)
  if (garage) b.box('concrete', garage.x, y - 0.1, garage.z - OUTER, garage.right + OUTER, y + 0.1, garage.bottom + OUTER)

  b.box('asphalt', plot.x - far, y - 0.05, plot.bottom + 2, plot.right + far, y - 0.01, plot.bottom + 8)
  b.box('paving', plot.x - far, y - 0.05, plot.bottom, plot.right + far, y, plot.bottom + 1.6)
  const door = entrance.x + entrance.width / 2
  b.box('paving', door - 1, y - 0.05, building.depth + OUTER, door + 1, y + 0.015, plot.bottom)
  b.box('concrete', door - 1, y, building.depth + OUTER, door + 1, y + 0.1, building.depth + OUTER + 1.1)
  // Козырёк над входом; если сверху балкон, он его не задевает.
  b.box('facadeAccent', door - 0.95, 2.45, building.depth + OUTER, door + 0.95, 2.57, building.depth + OUTER + 1.1)
  if (garage) b.box('paving', garage.x + 0.2, y - 0.05, garage.bottom + OUTER, garage.right - 0.2, y + 0.015, plot.bottom)

  const gates: [number, number][] = [[door - 0.9, door + 0.9]]
  if (garage) gates.push([garage.x + 0.2, garage.right - 0.2])
  const parking = site!.items.find((i) => i.type === 'Parking')?.bounds
  if (parking) gates.push([parking.x, parking.right])
  const lift = site!.items.find((i) => i.type === 'CarLift')?.bounds
  if (lift) {
    gates.push([lift.x, Math.min(lift.right, door - 0.95)])
    b.box('paving', lift.x, y - 0.05, lift.bottom, lift.right, y + 0.015, plot.bottom)
  }
  if (site!.hasFence) {
    const section = (x0: number, z0: number, x1: number, z1: number) => {
      const alongX = Math.abs(x1 - x0) > Math.abs(z1 - z0)
      const length = alongX ? x1 - x0 : z1 - z0
      if (length < 0.2) return
      b.box('facade', x0 - 0.1, y, z0 - 0.1, x1 + 0.1, y + 0.5, z1 + 0.1)
      const n = Math.max(1, Math.round(length / 0.16))
      for (let i = 0; i <= n; i++) b.block('facadeAccent', alongX ? x0 + (length * i) / n : x0, y + 0.5, alongX ? z0 : z0 + (length * i) / n, 0.07, 0.95, 0.07)
      colliders.push({ x0: x0 - 0.12, x1: x1 + 0.12, z0: z0 - 0.12, z1: z1 + 0.12, y0: y, y1: y + 1.6 })
    }
    section(plot.x, plot.z, plot.right, plot.z)
    section(plot.x, plot.z, plot.x, plot.bottom)
    section(plot.right, plot.z, plot.right, plot.bottom)
    let x = plot.x
    for (const [g0, g1] of gates.sort((p, q) => p[0] - q[0])) { section(x, plot.bottom, g0, plot.bottom); x = Math.max(x, g1) }
    section(x, plot.bottom, plot.right, plot.bottom)
  }

  for (const item of site!.items) {
    const r = item.bounds
    const cx = r.x + r.width / 2, cz = r.z + r.depth / 2
    const solid = (x0: number, z0: number, x1: number, z1: number) => colliders.push({ x0, x1, z0, z1, y0: y, y1: y + 1.5 })
    switch (item.type) {
      case 'Pool':
        b.box('paving', r.x - 0.5, y, r.z - 0.5, r.right + 0.5, y + 0.05, r.bottom + 0.5)
        b.box('white', r.x, y, r.z, r.right, y + 0.14, r.bottom)
        b.box('blue', r.x + 0.25, y, r.z + 0.25, r.right - 0.25, y + 0.143, r.bottom - 0.25)
        b.box('water', r.x + 0.25, y, r.z + 0.25, r.right - 0.25, y + 0.15, r.bottom - 0.25)
        solid(r.x + 0.1, r.z + 0.1, r.right - 0.1, r.bottom - 0.1)
        break
      case 'Sauna': {
        const h = 2.3, t = y + 0.15 + h
        b.box('concrete', r.x, y, r.z, r.right, y + 0.15, r.bottom)
        b.box('floor', r.x + 0.1, y + 0.15, r.z + 0.1, r.right - 0.1, t, r.bottom - 0.9)
        b.box('deck', r.x + 0.1, y + 0.15, r.bottom - 0.9, r.right - 0.1, y + 0.18, r.bottom)
        for (const x of [r.x + 0.2, r.right - 0.2]) b.block('facadeAccent', x, y + 0.15, r.bottom - 0.12, 0.13, h, 0.13)
        b.box('dark', cx - 0.45, y + 0.18, r.bottom - 0.91, cx + 0.45, y + 2.15, r.bottom - 0.87)
        b.box('cityWindow', cx + 0.9, y + 1.05, r.bottom - 0.91, cx + 1.6, y + 1.75, r.bottom - 0.87)
        const o = 0.3, x0 = r.x - o, x1 = r.right + o, z0 = r.z - o, z1 = r.bottom + o, top = t + r.depth * 0.34
        b.polygon('roof', [[x0, t, z1], [x1, t, z1], [x1, top, cz], [x0, top, cz]])
        b.polygon('roof', [[x1, t, z0], [x0, t, z0], [x0, top, cz], [x1, top, cz]])
        b.polygon('floor', [[x0 + o, t, z0], [x0 + o, t, z1], [x0 + o, top, cz]])
        b.polygon('floor', [[x1 - o, t, z1], [x1 - o, t, z0], [x1 - o, top, cz]])
        b.box('facadeAccent', x0, t - 0.06, z0, x1, t, z1)
        b.block('dark', r.right - 0.9, t + 0.4, r.z + 0.9, 0.22, 1.6, 0.22)
        solid(r.x + 0.1, r.z + 0.1, r.right - 0.1, r.bottom - 0.9)
        break
      }
      case 'Jacuzzi':
        b.box('deck', r.x, y, r.z, r.right, y + 0.12, r.bottom)
        b.cylinder('facadeAccent', cx, y + 0.12, cz, r.width * 0.42, 0.7, r.width * 0.42, 28)
        b.cylinder('white', cx, y + 0.82, cz, r.width * 0.44, 0.06, r.width * 0.44, 28)
        b.cylinder('water', cx, y + 0.86, cz, r.width * 0.36, 0.03, r.width * 0.36, 28)
        solid(r.x + 0.3, r.z + 0.3, r.right - 0.3, r.bottom - 0.3)
        break
      case 'Fountain':
        b.cylinder('concrete', cx, y, cz, r.width * 0.48, 0.42, r.width * 0.48, 28)
        b.cylinder('water', cx, y + 0.42, cz, r.width * 0.42, 0.02, r.width * 0.42, 28)
        b.cylinder('concrete', cx, y + 0.4, cz, 0.14, 0.75, 0.1)
        b.cylinder('concrete', cx, y + 1.1, cz, 0.12, 0.16, r.width * 0.22, 24)
        b.cylinder('water', cx, y + 1.26, cz, r.width * 0.2, 0.02, r.width * 0.2, 24)
        b.cylinder('water', cx, y + 1.27, cz, 0.05, 0.75, 0.015, 8)
        solid(r.x + 0.15, r.z + 0.15, r.right - 0.15, r.bottom - 0.15)
        break
      case 'SportsCourt': {
        b.box('blue', r.x, y - 0.02, r.z, r.right, y + 0.02, r.bottom)
        const line = (x0: number, z0: number, x1: number, z1: number) => b.box('white', x0, y, z0, x1, y + 0.026, z1)
        line(r.x + 0.3, r.z + 0.3, r.right - 0.3, r.z + 0.37)
        line(r.x + 0.3, r.bottom - 0.37, r.right - 0.3, r.bottom - 0.3)
        for (const x of [r.x + 0.3, cx - 0.035, r.right - 0.37]) line(x, r.z + 0.3, x + 0.07, r.bottom - 0.3)
        for (const s of [-1, 1]) {
          const x = s < 0 ? r.x + 0.25 : r.right - 0.25
          b.block('dark', x, y, cz, 0.12, 3, 0.12)
          b.block('white', x - s * 0.32, y + 2.5, cz, 0.05, 0.9, 1.4)
          b.block('red', x - s * 0.58, y + 2.62, cz, 0.42, 0.03, 0.42)
          solid(x - 0.08, cz - 0.08, x + 0.08, cz + 0.08)
        }
        break
      }
      case 'Parking': {
        b.box('paving', r.x, y - 0.02, r.z, r.right, y + 0.02, r.bottom + 0.2)
        const cars = Math.round(r.width / 2.7)
        for (let i = 0; i < cars; i++) {
          const x = r.x + 2.7 * (i + 0.5)
          if (i % 2 === 0) {
            b.at(x, y + 0.02, r.z + 0.35, 0, () => drawItem(b, { kind: 'car', level: 0, x, z: 0, rot: 0, w: 1.9, d: 4.4, solid: true }))
            solid(x - 0.9, r.z + 0.4, x + 0.9, r.z + 4.7)
          }
          if (i) b.box('white', r.x + 2.7 * i - 0.04, y, r.z + 0.3, r.x + 2.7 * i + 0.04, y + 0.026, r.bottom)
        }
        for (const x of [r.x + 0.1, r.right - 0.1]) for (const z of [r.z + 0.1, r.bottom - 0.3]) {
          b.block('frame', x, y, z, 0.11, 2.5, 0.11)
          solid(x - 0.06, z - 0.06, x + 0.06, z + 0.06)
        }
        b.box('roof', r.x - 0.1, y + 2.5, r.z - 0.1, r.right + 0.1, y + 2.62, r.bottom - 0.1)
        break
      }
      case 'CarLift':
        // Платформа вровень с двором; под ней шахта в подземную парковку.
        b.box('steel', r.x, y, r.z, r.right, y + 0.03, r.bottom)
        b.box('asphalt', r.x + 0.12, y, r.z + 0.12, r.right - 0.12, y + 0.045, r.bottom - 0.12)
        for (let z = r.z + 0.3; z < r.bottom - 0.4; z += 0.5) for (const x of [r.x + 0.2, r.right - 0.35]) b.box('accent', x, y, z, x + 0.15, y + 0.05, z + 0.25)
        for (const x of [r.x + 0.06, r.right - 0.06]) {
          b.block('frame', x, y, r.z + 0.06, 0.12, 1.1, 0.12)
          b.block('lamp', x, y + 1.1, r.z + 0.06, 0.12, 0.06, 0.12)
        }
        break
      case 'Gazebo': {
        b.box('deck', r.x, y, r.z, r.right, y + 0.14, r.bottom)
        for (const x of [r.x + 0.1, r.right - 0.1]) for (const z of [r.z + 0.1, r.bottom - 0.1]) b.block('facadeAccent', x, y, z, 0.13, 2.5, 0.13)
        const t = y + 2.5, o = 0.3
        const peak: [number, number, number] = [cx, t + r.width * 0.3, cz]
        const p: [number, number, number][] = [[r.x - o, t, r.bottom + o], [r.right + o, t, r.bottom + o], [r.right + o, t, r.z - o], [r.x - o, t, r.z - o]]
        p.forEach((q, i) => b.polygon('roof', [q, p[(i + 1) % 4], peak]))
        b.polygon('facadeAccent', [...p].reverse())
        b.block('wood', cx, y + 0.85, cz, r.width * 0.4, 0.05, r.depth * 0.4)
        b.block('dark', cx, y + 0.14, cz, 0.12, 0.72, 0.12)
        for (const s of [-1, 1]) b.block('wood', cx, y + 0.54, cz + s * r.depth * 0.34, r.width * 0.6, 0.06, 0.34)
        break
      }
      case 'Barbecue':
        b.box('paving', r.x, y, r.z, r.right, y + 0.03, r.bottom)
        b.box('red', r.x + 0.2, y, r.z + 0.2, r.right - 0.2, y + 0.9, r.z + 0.85)
        b.box('concrete', r.x + 0.15, y + 0.9, r.z + 0.15, r.right - 0.15, y + 0.96, r.z + 0.9)
        b.box('screen', r.x + 0.4, y + 0.96, r.z + 0.3, r.x + 1.1, y + 0.98, r.z + 0.75)
        solid(r.x + 0.2, r.z + 0.2, r.right - 0.2, r.z + 0.85)
        break
      case 'Playground': {
        b.box('soil', r.x, y, r.z, r.right, y + 0.02, r.bottom)
        for (const x of [r.x + 0.4, r.right - 0.6]) for (const s of [-0.5, 0.5]) b.block('red', x, y, cz + s, 0.08, 2.1, 0.08)
        for (const x of [r.x + 0.4, r.right - 0.6]) b.block('red', x, y + 2.05, cz, 0.08, 0.08, 1.08)
        b.box('red', r.x + 0.36, y + 2.1, cz - 0.05, r.right - 0.56, y + 2.18, cz + 0.05)
        for (const k of [0.38, 0.62]) {
          const x = r.x + r.width * k
          b.block('accent', x, y + 0.5, cz, 0.5, 0.05, 0.22)
          for (const s of [-0.22, 0.22]) b.block('steel', x + s, y + 0.55, cz, 0.015, 1.5, 0.015)
        }
        break
      }
      case 'Garden':
        for (let x = r.x + 0.3; x + 0.9 < r.right; x += 1.4) {
          b.box('wood', x, y, r.z + 0.4, x + 0.9, y + 0.22, r.bottom - 0.4)
          b.box('soil', x + 0.05, y, r.z + 0.45, x + 0.85, y + 0.24, r.bottom - 0.45)
          for (let z = r.z + 0.7; z < r.bottom - 0.6; z += 0.5) b.sphere((x * 10 + z * 7) % 3 > 1 ? 'leafLight' : 'leaf', x + 0.45, y + 0.34, z, 0.2)
        }
    }
  }

  // Деревья вдоль забора там, где ничего не построено.
  const busy: Rect[] = site!.items.map((i) => i.bounds)
  const clear = (x: number, z: number) => x > plot.x + 0.7 && x < plot.right - 0.7 && z > plot.z + 0.7 && z < plot.bottom - 0.7
    && (x < -1.9 || x > (garage?.right ?? building.width) + 1.9 || z < (terrace?.z ?? 0) - 1.9 || z > building.depth + 2.2)
    && gates.every(([g0, g1]) => z < building.depth || x < g0 - 1 || x > g1 + 1)
    && busy.every((r) => x < r.x - 1.3 || x > r.right + 1.3 || z < r.z - 1.3 || z > r.bottom + 1.3)
  const planted: [number, number][] = []
  const step = project.brief.features.includes('Garden') ? 2.8 : 4
  for (let i = 0, z = plot.z + 1.4; z < plot.bottom; z += step) for (let x = plot.x + 1.4; x < plot.right; x += step, i++) {
    const px = x + Math.sin(i * 12.9) * 0.5, pz = z + Math.cos(i * 7.3) * 0.5
    const edge = Math.min(px - plot.x, plot.right - px, pz - plot.z, plot.bottom - pz) < 2.6
    if (edge && clear(px, pz)) planted.push([px, pz])
  }
  planted.forEach(([x, z], i) => {
    tree(b, x, y, z, 0.75 + ((i * 37) % 10) * 0.04, i + 1)
    colliders.push({ x0: x - 0.12, x1: x + 0.12, z0: z - 0.12, z1: z + 0.12, y0: y, y1: y + 2 })
  })
  for (let i = 0; i < 26; i++) {
    const angle = i * 2.4, distance = Math.max(plot.width, plot.depth) * 0.75 + 12 + ((i * 53) % 40)
    const x = plot.x + plot.width / 2 + Math.cos(angle) * distance, z = plot.z + plot.depth / 2 + Math.sin(angle) * distance
    if (z < plot.bottom + 1 || z > plot.bottom + 10) tree(b, x, y, z, 1.1 + (i % 5) * 0.12, i)
  }
}

/** Квартира стоит на объёме дома, вокруг — город, который виден из окон. */
function drawCity(b: Batch, project: Project, groundY: number) {
  const { width, depth } = project.building
  b.box('grass', -200, groundY - 0.2, -200, 200 + width, groundY, 200 + depth)
  b.box('asphalt', -200, groundY, depth + 14, 200 + width, groundY + 0.03, depth + 22)
  const tower = (x0: number, z0: number, x1: number, z1: number, height: number, material: string) => {
    b.box(material, x0, groundY, z0, x1, groundY + height, z1)
    for (let y = groundY + 1; y + 1.6 < groundY + height; y += 3) {
      for (let x = x0 + 1; x + 1.5 < x1; x += 3) { b.box('cityWindow', x, y, z0 - 0.03, x + 1.5, y + 1.5, z0); b.box('cityWindow', x, y, z1, x + 1.5, y + 1.5, z1 + 0.03) }
      for (let z = z0 + 1; z + 1.5 < z1; z += 3) { b.box('cityWindow', x0 - 0.03, y, z, x0, y + 1.5, z + 1.5); b.box('cityWindow', x1, y, z, x1 + 0.03, y + 1.5, z + 1.5) }
    }
  }
  if (groundY < -1) tower(-9, -OUTER, width + 5, depth + OUTER, -0.22 - groundY, 'cityB')
  else b.box('concrete', -1, groundY, -1, width + 1, -0.22, depth + 1)
  for (let i = 0; i < 26; i++) {
    const side = i % 2 ? 1 : -1
    const x = -80 + ((i * 47) % 165), z = side > 0 ? depth + 32 + ((i * 29) % 60) : -28 - ((i * 31) % 60)
    const w = 11 + (i % 4) * 3
    tower(x, z, x + w, z + 11, 9 + ((i * 7) % 9) * 3, i % 3 ? 'cityA' : 'cityB')
  }
  for (let i = 0; i < 22; i++) tree(b, -45 + i * 4.6, groundY, i % 2 ? depth + 11 : -9 - (i % 3) * 3, 1.3, i)
}

/** Высота пола под ногами: самая высокая поверхность, на которую можно шагнуть. */
function createFloorLookup({ building, site }: Project) {
  const stairs = building.staircase
  const inside = (r: Rect, x: number, z: number, m = 0) => x >= r.x - m && x <= r.right + m && z >= r.z - m && z <= r.bottom + m
  return (x: number, z: number, y: number) => {
    let best = -Infinity
    const offer = (height: number) => { if (height <= y + 0.45 && height > best) best = height }
    for (const level of building.levels)
      for (const room of level.rooms) {
        if (!inside(room.bounds, x, z, room.isOutdoor ? 0 : 0.05)) continue
        if (room.type === 'Stairs' && level.index !== stairs?.bottomLevel) continue
        offer(level.elevation - (room.isOutdoor ? 0.02 : 0))
      }
    if (stairs && inside(stairs.bounds, x, z)) {
      const { bounds: r, landingDepth } = stairs
      const h = building.levelHeight
      const t = Math.min(1, Math.max(0, (r.bottom - z) / (r.depth - landingDepth)))
      for (let level = stairs.bottomLevel; level < stairs.topLevel; level++)
        offer(level * h + (x < r.x + r.width / 2 ? (t * h) / 2 : h - (t * h) / 2))
    }
    const footprint = x > -OUTER && x < building.width + OUTER && z > -OUTER && z < building.depth + OUTER
    if (site && (!footprint || z > building.depth || z < 0 || x < 0 || x > building.width)) offer(GROUND)
    return best
  }
}
