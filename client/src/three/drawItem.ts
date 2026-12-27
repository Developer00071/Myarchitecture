import type { Batch } from './batch'
import type { Item } from './furnish'

const legs = (b: Batch, w: number, d: number, h: number, inset = 0.06, mat = 'dark') => {
  for (const x of [-w / 2 + inset, w / 2 - inset]) for (const z of [inset, d - inset]) b.block(mat, x, 0, z, 0.05, h, 0.05)
}

const chair = (b: Batch, x: number, z: number, rot: number) => b.at(x, 0, z, rot, () => {
  b.block('wood', 0, 0.43, 0, 0.44, 0.05, 0.44)
  b.block('wood', 0, 0.48, -0.2, 0.44, 0.42, 0.04)
  for (const lx of [-0.18, 0.18]) for (const lz of [-0.18, 0.18]) b.block('dark', lx, 0, lz, 0.035, 0.43, 0.035)
})

const pot = (b: Batch, x: number, z: number, size: number) => {
  b.cylinder('white', x, 0, z, size * 0.32, size * 0.7, size * 0.4)
  b.cylinder('trunk', x, size * 0.6, z, 0.02, size)
  b.sphere('leaf', x, size * 1.9, z, size * 0.62, 1.25)
  b.sphere('leafLight', x + size * 0.25, size * 1.5, z + size * 0.15, size * 0.4)
}

const sofaShape = (b: Batch, w: number, d: number, fabric = 'fabric') => {
  b.block(fabric, 0, 0.08, d / 2, w, 0.32, d)
  b.block(fabric, 0, 0.4, 0.12, w, 0.42, 0.24)
  for (const s of [-1, 1]) b.block(fabric, s * (w / 2 - 0.09), 0.4, d / 2, 0.18, 0.2, d)
  const seats = Math.max(1, Math.round((w - 0.36) / 0.8))
  const seat = (w - 0.4) / seats
  for (let i = 0; i < seats; i++) b.block(fabric, -w / 2 + 0.2 + seat * (i + 0.5), 0.4, d / 2 + 0.12, seat - 0.03, 0.1, d - 0.28)
}

const screenPanel = (b: Batch, w: number, y: number, z: number) => {
  b.block('dark', 0, y, z, w, w * 0.56, 0.04)
  b.block('screen', 0, y + 0.02, z + 0.022, w - 0.04, w * 0.56 - 0.04, 0.01)
}

/** Рисует предмет в локальных координатах: задняя кромка на z = 0, лицо в сторону +z. */
export function drawItem(b: Batch, item: Item) {
  const { w, d } = item
  switch (item.kind) {
    case 'sofa':
      sofaShape(b, w, d)
      b.at(-w / 2 + 0.42, 0.5, 0.32, 0.2, () => b.block('accent', 0, 0, 0, 0.42, 0.38, 0.12))
      b.at(w / 2 - 0.42, 0.5, 0.32, -0.2, () => b.block('linen', 0, 0, 0, 0.42, 0.38, 0.12))
      break
    case 'armchair': sofaShape(b, w, d, 'accent'); break
    case 'coffeeTable':
      b.block('wood', 0, 0.36, d / 2, w, 0.05, d)
      b.block('dark', 0, 0, d / 2, w * 0.5, 0.36, d * 0.4)
      b.block('linen', 0.2, 0.41, d / 2, 0.28, 0.03, 0.2)
      break
    case 'tvUnit':
      b.block('wood', 0, 0.1, d / 2, w, 0.38, d)
      b.block('dark', 0, 0, d / 2, w - 0.2, 0.1, d - 0.1)
      screenPanel(b, Math.min(1.45, w - 0.2), 0.85, 0.05)
      break
    case 'rug':
      b.block('linen', 0, 0.002, d / 2, w, 0.012, d)
      b.block('fabric', 0, 0.004, d / 2, w - 0.24, 0.014, d - 0.24)
      b.block('linen', 0, 0.006, d / 2, w - 0.36, 0.015, d - 0.36)
      break
    case 'plant': pot(b, 0, d / 2, w); break
    case 'floorLamp':
      b.cylinder('dark', 0, 0, d / 2, 0.14, 0.03)
      b.cylinder('dark', 0, 0, d / 2, 0.015, 1.45)
      b.cylinder('lamp', 0, 1.4, d / 2, 0.2, 0.28, 0.14)
      break
    case 'fireplace':
      b.block('concrete', 0, 0, d / 2, w, 1.15, d)
      b.block('concrete', 0, 1.15, 0.16, w * 0.6, 1.63, 0.32)
      b.block('screen', 0, 0.28, d - 0.02, w * 0.62, 0.55, 0.06)
      b.block('wood', 0, 1.15, d / 2, w + 0.12, 0.06, d + 0.06)
      for (const x of [-0.16, 0.02, 0.18]) b.sphere('lamp', x, 0.38, d + 0.01, 0.08, 1.4)
      break
    case 'counter': {
      b.block('white', 0, 0.1, d / 2 - 0.01, w, 0.76, d - 0.04)
      b.block('dark', 0, 0, d / 2 - 0.04, w, 0.1, d - 0.12)
      b.block('wood', 0, 0.86, d / 2, w, 0.04, d)
      for (let x = -w / 2 + 0.6; x < w / 2 - 0.1; x += 0.6) b.block('dark', x, 0.1, d - 0.03, 0.008, 0.76, 0.01)
      b.block('screen', -w / 4, 0.9, d / 2, 0.56, 0.008, 0.48)
      b.block('steel', w / 4, 0.9, d / 2, 0.5, 0.012, 0.4)
      b.cylinder('steel', w / 4, 0.9, 0.12, 0.018, 0.3)
      b.block('steel', w / 4, 1.18, 0.2, 0.03, 0.03, 0.18)
      break
    }
    case 'fridge':
      b.block('steel', 0, 0.02, d / 2, w, 1.95, d)
      b.block('dark', 0, 1.2, d + 0.004, w, 0.012, 0.01)
      b.block('dark', w / 2 - 0.08, 0.75, d + 0.02, 0.025, 0.4, 0.03)
      b.block('dark', w / 2 - 0.08, 1.28, d + 0.02, 0.025, 0.4, 0.03)
      break
    case 'diningTable': {
      const tw = w - 0.2, td = Math.max(0.75, d - 0.95)
      b.block('wood', 0, 0.72, d / 2, tw, 0.05, td)
      b.at(0, 0, d / 2 - td / 2, 0, () => legs(b, tw, td, 0.72, 0.1))
      const seats = Math.max(1, Math.floor(tw / 0.62))
      for (let i = 0; i < seats; i++) {
        const x = -tw / 2 + (tw / seats) * (i + 0.5)
        chair(b, x, d / 2 - td / 2 - 0.16, 0)
        chair(b, x, d / 2 + td / 2 + 0.16, Math.PI)
      }
      b.cylinder('accent', 0, 0.77, d / 2, 0.1, 0.09, 0.16)
      break
    }
    case 'bed': case 'singleBed': {
      const tables = item.kind === 'bed' && w > 2.3
      const bw = tables ? w - 1 : w
      b.block('wood', 0, 0, 0.05, bw + 0.08, 1.05, 0.09)
      b.block('wood', 0, 0.08, d / 2 + 0.04, bw, 0.22, d - 0.08)
      b.block('white', 0, 0.3, d / 2 + 0.05, bw - 0.04, 0.2, d - 0.12)
      b.block('fabric', 0, 0.44, d * 0.63, bw + 0.03, 0.09, d * 0.7)
      b.block('accent', 0, 0.45, d * 0.84, bw + 0.05, 0.095, d * 0.22)
      const pillows = item.kind === 'bed' ? [-bw / 4, bw / 4] : [0]
      for (const x of pillows) b.block('linen', x, 0.5, 0.36, Math.min(0.66, bw * 0.42 + 0.12), 0.13, 0.4)
      if (tables) for (const s of [-1, 1]) {
        b.block('wood', s * (bw / 2 + 0.27), 0.05, 0.24, 0.42, 0.42, 0.38)
        b.cylinder('dark', s * (bw / 2 + 0.27), 0.47, 0.2, 0.05, 0.16, 0.02)
        b.cylinder('lamp', s * (bw / 2 + 0.27), 0.63, 0.2, 0.12, 0.17, 0.08)
      }
      break
    }
    case 'wardrobe': {
      b.block('wood', 0, 0, d / 2, w, 2.3, d)
      const doors = Math.max(2, Math.round(w / 0.55))
      for (let i = 1; i < doors; i++) b.block('dark', -w / 2 + (w / doors) * i, 0.05, d, 0.008, 2.2, 0.008)
      for (let i = 0; i < doors; i++) b.block('steel', -w / 2 + (w / doors) * (i + (i % 2 ? 0.12 : 0.88)), 1, d + 0.012, 0.015, 0.25, 0.02)
      break
    }
    case 'desk':
      b.block('wood', 0, 0.71, d / 2, w, 0.04, d)
      legs(b, w, d, 0.71)
      screenPanel(b, 0.62, 0.86, 0.14)
      b.block('dark', 0, 0.75, 0.16, 0.05, 0.14, 0.04)
      b.block('dark', 0, 0.75, d * 0.62, 0.42, 0.015, 0.13)
      chair(b, 0.05, d + 0.22, Math.PI)
      break
    case 'bookshelf': {
      const h = 2.05
      for (const s of [-1, 1]) b.block('wood', s * (w / 2 - 0.015), 0, d / 2, 0.03, h, d)
      b.block('wood', 0, 0, 0.01, w, h, 0.02)
      const colors = ['accent', 'fabric', 'linen', 'red', 'blue', 'dark']
      for (let shelf = 0; shelf < 6; shelf++) {
        b.block('wood', 0, shelf * 0.4, d / 2, w - 0.05, 0.03, d)
        if (shelf === 5) break
        for (let x = -w / 2 + 0.07, i = shelf; x < w / 2 - 0.12; i++) {
          const t = 0.03 + ((i * 7) % 5) * 0.011
          if ((i * 5 + shelf) % 9 < 6) b.block(colors[(i * 3 + shelf) % 6], x, shelf * 0.4 + 0.03, d * 0.5, t, 0.2 + ((i * 11) % 6) * 0.02, d * 0.62)
          x += t + 0.012
        }
      }
      break
    }
    case 'toyBox':
      b.block('white', 0, 0, d / 2, w, 0.5, d)
      for (const [i, m] of ['accent', 'blue', 'red'].entries()) b.block(m, (i - 1) * w * 0.3, 0.08, d - 0.02, w * 0.26, 0.3, 0.06)
      b.sphere('accent', -0.2, 0.6, d / 2, 0.1)
      b.block('blue', 0.15, 0.5, d / 2, 0.16, 0.16, 0.16)
      break
    case 'tub':
      b.block('white', 0, 0, d / 2, w, 0.55, d)
      b.block('water', 0, 0.55, d / 2, w - 0.16, 0.006, d - 0.16)
      b.cylinder('steel', w / 2 - 0.12, 0.55, 0.06, 0.02, 0.22)
      break
    case 'shower':
      b.block('white', 0, 0, d / 2, w, 0.06, d)
      b.block('glass', 0, 0.06, d - 0.01, w, 1.95, 0.02)
      b.block('steel', 0, 2, d - 0.01, w, 0.03, 0.03)
      b.cylinder('steel', 0, 0.9, 0.06, 0.012, 1.2)
      b.cylinder('steel', 0, 2.08, 0.2, 0.12, 0.02)
      break
    case 'toilet':
      b.block('white', 0, 0.38, 0.09, 0.38, 0.42, 0.17)
      b.cylinder('white', 0, 0, d - 0.26, 0.13, 0.36, 0.2)
      b.cylinder('white', 0, 0.36, d - 0.24, 0.21, 0.05)
      break
    case 'sink':
      b.block('wood', 0, 0.35, d / 2, w, 0.45, d)
      b.block('white', 0, 0.8, d / 2, w + 0.02, 0.07, d + 0.02)
      b.cylinder('steel', 0, 0.87, 0.09, 0.015, 0.16)
      b.block('steel', 0, 1.15, 0.015, w * 0.9, 0.85, 0.02)
      break
    case 'rack': {
      for (const s of [-1, 1]) b.block('wood', s * (w / 2 - 0.015), 0, d / 2, 0.03, 2.2, d)
      for (const y of [0.35, 1.95, 2.17]) b.block('wood', 0, y, d / 2, w, 0.03, d)
      b.block('steel', 0, 1.78, d / 2, w - 0.06, 0.025, 0.025)
      const cloth = ['fabric', 'linen', 'accent', 'dark', 'blue', 'white']
      for (let x = -w / 2 + 0.14, i = 0; x < w / 2 - 0.1; x += 0.11, i++) if (i % 6 !== 5) b.block(cloth[(i * 5) % 6], x, 0.8 + (i % 3) * 0.14, d / 2, 0.045, 0.96 - (i % 3) * 0.14, d * 0.8)
      for (let x = -w / 2 + 0.25; x < w / 2 - 0.15; x += 0.42) b.block('linen', x, 0.38, d / 2, 0.32, 0.2, d * 0.7)
      break
    }
    case 'washer':
      for (const s of [-1, 1]) {
        b.block('white', s * 0.31, 0, d / 2, 0.6, 0.85, d)
        b.porthole(s * 0.31, 0.45, d + 0.005)
      }
      b.block('wood', 0, 0.86, d / 2, w, 0.04, d)
      break
    case 'boiler':
      b.cylinder('white', -0.08, 0.15, d / 2, 0.25, 1.35)
      b.block('white', 0, 1.6, 0.17, 0.46, 0.7, 0.32)
      b.cylinder('red', -0.2, 1.5, 0.12, 0.016, 0.9)
      b.cylinder('blue', 0.24, 0.1, 0.12, 0.016, 1.6)
      break
    case 'bench':
      b.block('fabric', 0, 0.38, d / 2, w, 0.1, d)
      legs(b, w, d, 0.38, 0.05, 'wood')
      b.block('steel', 0, 0.9, 0.012, 0.6, 1.2, 0.02)
      break
    case 'console':
      b.block('wood', 0, 0.76, d / 2, w, 0.04, d)
      legs(b, w, d, 0.76, 0.04)
      b.cylinder('accent', -w / 4, 0.8, d / 2, 0.06, 0.24, 0.04)
      b.block('dark', w / 6, 1.25, 0.015, 0.7, 0.5, 0.025)
      b.block('fabric', w / 6, 1.29, 0.03, 0.62, 0.42, 0.01)
      break
    case 'treadmill':
      b.block('dark', 0, 0.06, d / 2, w, 0.14, d)
      b.block('screen', 0, 0.2, d / 2 + 0.1, w - 0.24, 0.01, d - 0.3)
      for (const s of [-1, 1]) b.block('steel', s * (w / 2 - 0.05), 0.2, 0.16, 0.05, 1.05, 0.06)
      b.block('screen', 0, 1.2, 0.16, w - 0.1, 0.25, 0.06)
      break
    case 'weightBench':
      b.block('dark', 0, 0.4, d / 2, 0.32, 0.09, 1.2)
      b.block('steel', 0, 0, d / 2, 0.08, 0.4, 0.9)
      for (const s of [-1, 1]) {
        b.block('steel', s * 0.42, 0, 0.2, 0.05, 1.05, 0.05)
        b.block('dark', s * 0.58, 0.88, 0.2, 0.07, 0.36, 0.36)
      }
      b.block('steel', 0, 1.05, 0.2, w, 0.03, 0.03)
      break
    case 'dumbbells':
      for (const y of [0.25, 0.62]) {
        b.block('steel', 0, y, d / 2, w, 0.03, d)
        for (let x = -w / 2 + 0.16; x < w / 2 - 0.1; x += 0.25) for (const z of [0.12, 0.34]) b.block('dark', x, y + 0.03, z, 0.13, 0.12, 0.12)
      }
      for (const s of [-1, 1]) b.block('steel', s * (w / 2 - 0.02), 0, d / 2, 0.04, 0.8, d)
      break
    case 'saunaBench':
      b.block('floor', 0, 0.42, d * 0.72, w, 0.06, d * 0.55)
      b.block('floor', 0, 0.9, d * 0.24, w, 0.06, d * 0.48)
      b.block('floor', 0, 0, d - 0.03, w, 0.42, 0.04)
      b.block('floor', 0, 0.48, d * 0.46, w, 0.42, 0.04)
      b.block('floor', 0, 1.0, 0.012, w, 1.6, 0.02)
      break
    case 'saunaStove':
      b.block('dark', 0, 0.1, d / 2, w, 0.62, d)
      for (let i = 0; i < 9; i++) b.sphere('concrete', (i % 3 - 1) * 0.14, 0.76, 0.1 + Math.floor(i / 3) * 0.13, 0.085)
      break
    case 'screen':
      b.block('dark', 0, 0.75, 0.03, w, w * 0.56, 0.05)
      b.block('lamp', 0, 0.78, 0.06, w - 0.08, w * 0.56 - 0.06, 0.01)
      break
    case 'cinemaSeats': {
      const n = Math.max(1, Math.floor(w / 0.9))
      for (let i = 0; i < n; i++) b.at((i - (n - 1) / 2) * 0.92, 0, d, Math.PI, () => sofaShape(b, 0.85, d, 'red'))
      break
    }
    case 'billiard':
      b.block('wood', 0, 0.66, d / 2, w, 0.16, d)
      b.block('baize', 0, 0.82, d / 2, w - 0.2, 0.012, d - 0.2)
      b.at(0, 0, 0, 0, () => legs(b, w, d, 0.66, 0.16, 'wood'))
      for (const [x, z, m] of [[0.5, 0.6, 'red'], [0.58, 0.68, 'accent'], [0.6, 0.55, 'blue'], [-0.6, 0.6, 'white']] as const) b.sphere(m, x, 0.862, z, 0.032)
      break
    case 'prayerRug':
      b.block('red', 0, 0.002, d / 2, w, 0.014, d)
      b.block('accent', 0, 0.004, d / 2, w - 0.14, 0.015, d - 0.14)
      b.block('red', 0, 0.006, d / 2, w - 0.2, 0.016, d - 0.2)
      break
    case 'workbench':
      b.block('wood', 0, 0.82, d / 2, w, 0.07, d)
      legs(b, w, d, 0.82, 0.06, 'steel')
      b.block('wood', 0, 1.15, 0.015, w, 0.8, 0.02)
      for (const [i, m] of ['red', 'steel', 'dark', 'blue'].entries()) b.block(m, -w / 2 + 0.25 + i * 0.3, 1.35, 0.045, 0.05, 0.32, 0.03)
      break
    case 'car': {
      b.block('blue', 0, 0.32, d / 2, w - 0.1, 0.5, d)
      b.block('screen', 0, 0.82, d / 2 - 0.25, w - 0.32, 0.42, d * 0.5)
      b.block('blue', 0, 1.24, d / 2 - 0.25, w - 0.36, 0.05, d * 0.42)
      for (const s of [-1, 1]) for (const z of [0.85, d - 0.85]) b.wheel(s * (w / 2 - 0.12), 0.33, z)
      for (const s of [-1, 1]) {
        b.block('lamp', s * 0.6, 0.56, d, 0.32, 0.12, 0.03)
        b.block('red', s * 0.6, 0.58, 0, 0.32, 0.12, 0.03)
      }
      break
    }
    case 'pool': break // чаша рисуется вместе с полом
    case 'loungeSet':
      sofaShape(b, w, 0.85, 'linen')
      b.block('wood', 0, 0.32, Math.min(1.45, d - 0.3), 0.9, 0.05, 0.5)
      b.block('dark', 0, 0, Math.min(1.45, d - 0.3), 0.5, 0.32, 0.3)
      break
    case 'cafeSet':
      b.cylinder('wood', 0, 0.7, d / 2, 0.32, 0.04, 0.32, 24)
      b.cylinder('dark', 0, 0, d / 2, 0.03, 0.7)
      chair(b, -0.5, d / 2, Math.PI / 2)
      chair(b, 0.5, d / 2, -Math.PI / 2)
      break
  }
}
