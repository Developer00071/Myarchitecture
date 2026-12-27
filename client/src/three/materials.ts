import * as THREE from 'three'
import type { Design } from '../types'

type Paint = (c: CanvasRenderingContext2D, size: number, random: () => number) => void

function seeded(seed: number) {
  return () => {
    seed = (seed * 16807) % 2147483647
    return (seed - 1) / 2147483646
  }
}

/** Рисует повторяющуюся текстуру; meters — сколько метров занимает один повтор. */
function texture(meters: number, paint: Paint) {
  const canvas = document.createElement('canvas')
  canvas.width = canvas.height = 512
  paint(canvas.getContext('2d')!, 512, seeded(7))
  const t = new THREE.CanvasTexture(canvas)
  t.wrapS = t.wrapT = THREE.RepeatWrapping
  t.repeat.set(1 / meters, 1 / meters)
  t.colorSpace = THREE.SRGBColorSpace
  t.anisotropy = 8
  return t
}

const shade = (color: string, amount: number) => {
  const c = new THREE.Color(color)
  const hsl = { h: 0, s: 0, l: 0 }
  c.getHSL(hsl)
  return `#${c.setHSL(hsl.h, hsl.s, THREE.MathUtils.clamp(hsl.l + amount, 0, 1)).getHexString()}`
}

const planks = (color: string, rows: number): Paint => (c, s, random) => {
  const h = s / rows
  for (let row = 0; row < rows; row++) {
    const shift = (row % 2) * (s / 2)
    for (let i = 0; i < 2; i++) {
      c.fillStyle = shade(color, (random() - 0.5) * 0.09)
      c.fillRect((shift + (i * s) / 2) % s, row * h, s / 2, h)
    }
    c.globalAlpha = 0.09
    for (let i = 0; i < 14; i++) {
      c.fillStyle = shade(color, -0.2)
      c.fillRect(random() * s, row * h + random() * h, 40 + random() * 180, 1)
    }
    c.globalAlpha = 0.45
    c.fillStyle = shade(color, -0.22)
    c.fillRect(0, row * h, s, 1.5)
    c.fillRect(shift, row * h, 1.5, h)
    c.fillRect((shift + s / 2) % s, row * h, 1.5, h)
    c.globalAlpha = 1
  }
}

/** Шпон: волокна без стыков, для мебели. */
const veneer = (color: string): Paint => (c, s, random) => {
  c.fillStyle = color
  c.fillRect(0, 0, s, s)
  for (let i = 0; i < 260; i++) {
    c.globalAlpha = 0.05 + random() * 0.08
    c.fillStyle = shade(color, random() > 0.5 ? -0.14 : 0.08)
    c.fillRect(0, random() * s, s, 0.6 + random() * 3)
  }
  c.globalAlpha = 1
}

const tiles = (color: string, count: number, joint: number, offset = false): Paint => (c, s, random) => {
  c.fillStyle = shade(color, -0.12)
  c.fillRect(0, 0, s, s)
  const w = s / count, h = offset ? w / 2 : w
  for (let row = 0; row < s / h; row++)
    for (let i = -1; i < count; i++) {
      c.fillStyle = shade(color, (random() - 0.5) * (offset ? 0.09 : 0.03))
      c.fillRect(i * w + (offset && row % 2 ? w / 2 : 0) + joint / 2, row * h + joint / 2, w - joint, h - joint)
    }
}

const speckle = (color: string, strength: number, dots = 9000): Paint => (c, s, random) => {
  c.fillStyle = color
  c.fillRect(0, 0, s, s)
  for (let i = 0; i < dots; i++) {
    c.fillStyle = shade(color, (random() - 0.5) * strength)
    c.fillRect(random() * s, random() * s, 1 + random() * 2, 1 + random() * 2)
  }
}

export type Materials = Record<string, THREE.MeshStandardMaterial>

export function createMaterials(design: Design, flatRoof: boolean): Materials {
  const p = design.palette
  const solid = (color: string, roughness = 0.8, metalness = 0) => new THREE.MeshStandardMaterial({ color, roughness, metalness })
  const mapped = (meters: number, paint: Paint, roughness = 0.85) => new THREE.MeshStandardMaterial({ map: texture(meters, paint), roughness })

  const facade = design.facadeTexture === 'brick' ? mapped(1.04, tiles(p.facade, 4, 7, true), 0.95)
    : design.facadeTexture === 'wood' ? mapped(1.6, planks(p.facade, 10))
    : mapped(2, speckle(p.facade, 0.07), 0.95)

  return {
    facade,
    facadeAccent: mapped(1.6, planks(p.facadeAccent, 12)),
    roof: flatRoof ? mapped(3, speckle(p.roof, 0.05), 0.95) : mapped(1.2, tiles(p.roof, 4, 5, true), 0.75),
    frame: solid(p.frame, 0.5),
    wall: solid(p.wall, 0.95),
    accentWall: solid(p.accentWall, 0.95),
    wallTile: mapped(1.2, tiles(shade(p.tile, 0.08), 4, 3), 0.3),
    floor: mapped(1.8, planks(p.floor, 10), 0.55),
    tile: mapped(1.8, tiles(p.tile, 3, 3), 0.35),
    ceiling: solid('#fbfbf8', 1),
    cut: solid('#10333f', 1),
    wood: mapped(1, veneer(p.furniture), 0.6),
    white: solid('#f4f4f1', 0.5),
    dark: solid('#2a3134', 0.6),
    fabric: mapped(0.5, speckle(p.fabric, 0.1), 1),
    linen: solid('#f1eee6', 1),
    accent: solid(p.accent, 0.8),
    metal: solid(p.metal, 0.35, 0.6),
    steel: solid('#c4cbcd', 0.25, 0.8),
    screen: solid('#0f1a1e', 0.15),
    leaf: solid('#557f50', 0.9),
    leafLight: solid('#7c9c63', 0.9),
    trunk: solid('#6b4f38', 0.9),
    grass: mapped(5, speckle('#a3b78d', 0.13, 16000), 1),
    lawn: mapped(4, speckle('#86a571', 0.14, 16000), 1),
    soil: solid('#6d4f3b', 1),
    paving: mapped(1.6, tiles('#c3c6c1', 4, 5), 0.95),
    asphalt: mapped(3, speckle('#6d777b', 0.08), 1),
    concrete: mapped(2, speckle('#a9afad', 0.06), 0.95),
    deck: mapped(1.6, planks('#a87a50', 12), 0.75),
    red: solid('#b5533c', 0.7),
    blue: solid('#3f7fa6', 0.7),
    baize: solid('#2f7d5b', 1),
    water: new THREE.MeshStandardMaterial({ color: '#4fb3cf', roughness: 0.08, metalness: 0.1, transparent: true, opacity: 0.85 }),
    glass: new THREE.MeshStandardMaterial({ color: '#cfe6ee', roughness: 0.05, metalness: 0.2, transparent: true, opacity: 0.22, depthWrite: false }),
    lamp: new THREE.MeshStandardMaterial({ color: '#fff6df', emissive: '#ffe1a3', emissiveIntensity: 0.5 }),
    cityA: solid('#cfd8da', 1),
    cityB: solid('#e3ddcf', 1),
    cityWindow: solid('#7f9aa6', 0.3),
  }
}
