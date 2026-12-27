import type { Project } from '../types'
import type { HouseModel } from './buildHouse'

export interface Body { x: number; y: number; z: number }

export const RADIUS = 0.24
const clamp = (v: number, low: number, high: number) => Math.min(high, Math.max(low, v))

/** Делает шаг: скользит вдоль стен и мебели, поднимается и спускается вместе с полом. */
export function move(body: Body, dx: number, dz: number, house: Pick<HouseModel, 'colliders' | 'floorAt'>, project: Project) {
  let x = body.x + dx, z = body.z + dz
  for (let pass = 0; pass < 2; pass++)
    for (const c of house.colliders) {
      if (c.y1 < body.y + 0.35 || c.y0 > body.y + 1.6) continue
      const px = clamp(x, c.x0, c.x1), pz = clamp(z, c.z0, c.z1)
      const ox = x - px, oz = z - pz
      const d = Math.hypot(ox, oz)
      if (d >= RADIUS) continue
      if (d > 0.0001) { x = px + (ox / d) * RADIUS; z = pz + (oz / d) * RADIUS }
      else {
        // Оказались внутри предмета — выходим через ближайшую грань.
        const exits = [x - c.x0, c.x1 - x, z - c.z0, c.z1 - z]
        const i = exits.indexOf(Math.min(...exits))
        if (i === 0) x = c.x0 - RADIUS; else if (i === 1) x = c.x1 + RADIUS
        else if (i === 2) z = c.z0 - RADIUS; else z = c.z1 + RADIUS
      }
    }
  const plot = project.site?.plot
  if (plot) {
    x = clamp(x, plot.x - 6, plot.right + 6)
    z = clamp(z, plot.z - 6, plot.bottom + 9)
  }
  const floor = house.floorAt(x, z, body.y)
  if (floor === -Infinity) return
  body.x = x; body.z = z; body.y = floor
}
