import type { Project } from '../types'

/** Участок сверху: дом, гараж, терраса и всё, что стоит во дворе. Улица внизу. */
export function SitePlan({ project }: { project: Project }) {
  const { building } = project
  const { plot, items } = project.site!
  const ground = building.levels.find((l) => l.index === 0)!
  const annexes = ground.rooms.filter((r) => r.type === 'Garage' || r.type === 'Terrace')
  const unit = Math.max(plot.width, plot.depth) / 30
  const areas = [
    { name: 'Дом', bounds: { x: 0, z: 0, width: building.width, depth: building.depth }, kind: 'house' },
    ...annexes.map((r) => ({ name: r.type === 'Garage' ? 'Гараж' : 'Терраса', bounds: r.bounds, kind: r.type.toLowerCase() })),
    ...items.map((i) => ({ name: i.name, bounds: i.bounds, kind: i.type.toLowerCase() })),
  ]
  return (
    <svg className="plan site-plan" viewBox={`${plot.x - 2.4 * unit} ${plot.z - unit} ${plot.width + 3.4 * unit} ${plot.depth + 4.4 * unit}`} role="img" aria-label="План участка">
      <rect className="site-plot" x={plot.x} y={plot.z} width={plot.width} height={plot.depth} strokeWidth={0.12 * unit} />
      <rect className="site-street" x={plot.x - 2.4 * unit} y={plot.z + plot.depth + 1.7 * unit} width={plot.width + 3.4 * unit} height={1.7 * unit} />
      {areas.map(({ name, bounds: b, kind }) => {
        const words = name.split(' ')
        const long = Math.max(...words.map((w) => w.length))
        const vertical = b.width < b.depth * 0.55
        const [w, h] = vertical ? [b.depth, b.width] : [b.width, b.depth]
        const size = Math.max(0.62 * unit, Math.min(0.95 * unit, (w * 0.92) / (long * 0.6), (h * 0.9) / (words.length * 1.15)))
        const cx = b.x + b.width / 2, cy = b.z + b.depth / 2
        return (
          <g key={name}>
            <rect className={`site-item is-${kind}`} x={b.x} y={b.z} width={b.width} height={b.depth} rx={kind === 'fountain' || kind === 'jacuzzi' ? b.width / 2 : 0} />
            <text className={kind === 'house' ? 'is-light' : ''} fontSize={size} transform={vertical ? `rotate(-90 ${cx} ${cy})` : undefined}>
              {words.map((word, i) => <tspan key={i} x={cx} y={cy + (i - (words.length - 1) / 2) * size * 1.12 + size * 0.35}>{word}</tspan>)}
            </text>
          </g>
        )
      })}
      <g className="plan-size">
        <text fontSize={0.95 * unit} x={plot.x + plot.width / 2} y={plot.z + plot.depth + 1.25 * unit}>{plot.width.toLocaleString('ru-RU', { maximumFractionDigits: 1 })} м</text>
        <text fontSize={0.95 * unit} transform={`translate(${plot.x - 0.7 * unit} ${plot.z + plot.depth / 2}) rotate(-90)`}>{plot.depth.toLocaleString('ru-RU', { maximumFractionDigits: 1 })} м</text>
        <text className="is-light" fontSize={0.95 * unit} x={plot.x + plot.width / 2} y={plot.z + plot.depth + 2.9 * unit}>Улица</text>
      </g>
    </svg>
  )
}
