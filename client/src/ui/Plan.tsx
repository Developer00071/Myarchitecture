import { useMemo, type Ref } from 'react'
import { furnish, itemBox } from '../three/furnish'
import type { Level, Project, Room } from '../types'

const metres = (v: number) => v.toLocaleString('ru-RU', { minimumFractionDigits: 1, maximumFractionDigits: 1 })

/** Разбивает название на строки, чтобы подпись помещалась в узкую комнату. */
function lines(name: string, width: number, size: number) {
  const limit = Math.max(4, Math.floor((width - 0.2) / (size * 0.56)))
  const result: string[] = []
  for (const word of name.split(/[ ]|(?<=-)/)) {
    const last = result.at(-1)
    if (last && (last + ' ' + word).length <= limit) result[result.length - 1] = last.endsWith('-') ? last + word : `${last} ${word}`
    else result.push(word)
  }
  return { rows: result, longest: Math.max(...result.map((r) => r.length)) }
}

function RoomLabel({ room }: { room: Room }) {
  const { x, z, width, depth } = room.bounds
  const vertical = width < 1.7 && depth > width * 1.4
  const w = vertical ? depth : width, h = vertical ? width : depth
  const base = 0.4
  const first = lines(room.name, w, base)
  const size = Math.min(base, (w - 0.16) / (first.longest * 0.56), (h - 0.1) / ((first.rows.length + 1) * 1.2))
  const cx = x + width / 2, cy = z + depth / 2
  const total = first.rows.length + 1
  return (
    <text className="plan-label" fontSize={size} transform={vertical ? `rotate(-90 ${cx} ${cy})` : undefined}>
      {first.rows.map((row, i) => <tspan key={i} x={cx} y={cy + (i - (total - 1) / 2) * size * 1.18 + size * 0.35}>{row}</tspan>)}
      <tspan className="plan-area" x={cx} y={cy + ((total - 1) / 2) * size * 1.18 + size * 0.35}>{metres(room.area)} м²</tspan>
    </text>
  )
}

export function Plan({ project, level, selected = null, onPick, compact = false, marker }: {
  project: Project; level: Level; selected?: string | null; onPick?: (room: Room) => void
  compact?: boolean; marker?: Ref<SVGGElement>
}) {
  const items = useMemo(() => furnish(project), [project])
  const { building } = project
  const x0 = Math.min(0, ...level.rooms.map((r) => r.bounds.x)), x1 = Math.max(...level.rooms.map((r) => r.bounds.right))
  const z0 = Math.min(0, ...level.rooms.map((r) => r.bounds.z)), z1 = Math.max(...level.rooms.map((r) => r.bounds.bottom))
  const pad = compact ? 0.6 : 1.25

  return (
    <svg className={`plan${compact ? ' plan-compact' : ''}`} viewBox={`${x0 - pad} ${z0 - pad} ${x1 - x0 + pad * 2} ${z1 - z0 + pad * 2}`} role="img" aria-label={`План: ${level.name}`}>
      {level.rooms.map((room) => (
        <rect
          key={room.id} x={room.bounds.x} y={room.bounds.z} width={room.bounds.width} height={room.bounds.depth}
          className={`plan-room${room.isOutdoor ? ' is-outdoor' : ''}${room.isWet ? ' is-wet' : ''}${room.id === selected ? ' is-selected' : ''}`}
          onClick={onPick && (() => onPick(room))}
        />
      ))}
      {!compact && items.filter((i) => i.level === level.index && i.kind !== 'rug').map((item, i) => {
        const b = itemBox(item)
        return <rect key={i} className="plan-item" x={b.x0} y={b.z0} width={b.x1 - b.x0} height={b.z1 - b.z0} rx={0.08} />
      })}
      {building.staircase && level.rooms.filter((r) => r.type === 'Stairs').map(({ bounds: r }) => (
        <g key="stairs" className="plan-stairs">
          {Array.from({ length: 10 }, (_, i) => {
            const y = r.bottom - ((r.depth - building.staircase!.landingDepth) / 9) * i
            return <line key={i} x1={r.x} x2={r.right} y1={y} y2={y} />
          })}
          <line x1={r.x + r.width / 2} x2={r.x + r.width / 2} y1={r.z + building.staircase!.landingDepth} y2={r.bottom} />
        </g>
      ))}
      {level.walls.map((wall, i) => {
        const t = wall.isExterior ? 0.3 : 0.12
        const at = (from: number, to: number, thick: number) => wall.isVertical
          ? { x: wall.x1 - thick / 2, y: wall.z1 + from, width: thick, height: to - from }
          : { x: wall.x1 + from, y: wall.z1 - thick / 2, width: to - from, height: thick }
        return (
          <g key={i}>
            <rect className="plan-wall" {...at(wall.isExterior ? -t / 2 : 0, wall.length + (wall.isExterior ? t / 2 : 0), t)} />
            {wall.openings.map((o, j) => (
              <g key={j}>
                <rect className="plan-gap" {...at(o.offset, o.offset + o.width, t + 0.02)} />
                {(o.kind === 'Window' || o.kind === 'GlassDoor' || o.kind === 'GarageGate') && <rect className={o.kind === 'GarageGate' ? 'plan-gate' : 'plan-window'} {...at(o.offset, o.offset + o.width, 0.1)} />}
                {(o.kind === 'Door' || o.kind === 'EntranceDoor') && (() => {
                  const inward = wall.roomB && level.rooms.find((r) => r.id === wall.roomB)!.type !== 'Hall' ? 1 : -1
                  const w = o.width
                  const [px, py] = wall.isVertical ? [wall.x1, wall.z1 + o.offset] : [wall.x1 + o.offset, wall.z1]
                  const d = wall.isVertical
                    ? `M${px} ${py}h${w * inward}A${w} ${w} 0 0 ${inward > 0 ? 1 : 0} ${px} ${py + w}`
                    : `M${px} ${py}v${w * inward}A${w} ${w} 0 0 ${inward > 0 ? 0 : 1} ${px + w} ${py}`
                  return <path className="plan-door" d={d} />
                })()}
              </g>
            ))}
          </g>
        )
      })}
      {!compact && level.rooms.map((room) => <RoomLabel key={room.id} room={room} />)}
      {!compact && (
        <g className="plan-size">
          <path d={`M0 ${z1 + 0.62}H${building.width}M0 ${z1 + 0.47}v0.3M${building.width} ${z1 + 0.47}v0.3M${x0 - 0.62} 0V${building.depth}M${x0 - 0.77} 0h0.3M${x0 - 0.77} ${building.depth}h0.3`} />
          <text x={building.width / 2} y={z1 + 1.08} fontSize={0.38}>{metres(building.width)} м</text>
          <text fontSize={0.38} transform={`translate(${x0 - 0.78} ${building.depth / 2}) rotate(-90)`}>{metres(building.depth)} м</text>
        </g>
      )}
      {marker && <g ref={marker} className="plan-marker"><path d="M0 -1.5L0.62 0.1H-0.62Z" /><circle r={0.42} /></g>}
    </svg>
  )
}
