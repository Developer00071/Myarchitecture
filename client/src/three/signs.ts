import * as THREE from 'three'
import type { Building } from '../types'

const WIDTH = 0.92, HEIGHT = 0.2

/** Таблички над лестницей: левый марш ведёт вверх, правый — вниз. Без них спуск в подвал легко пройти мимо. */
export function createSigns(building: Building) {
  const stairs = building.staircase
  const materials: THREE.MeshBasicMaterial[] = []
  const plate = (text: string, x: number, y: number, z: number) => {
    const canvas = document.createElement('canvas')
    canvas.width = 368; canvas.height = 80
    const c = canvas.getContext('2d')!
    c.fillStyle = '#10333f'
    c.fillRect(0, 0, canvas.width, canvas.height)
    c.fillStyle = '#ffffff'
    c.textAlign = 'center'
    c.textBaseline = 'middle'
    let size = 48
    do c.font = `600 ${size}px 'Golos Text Variable', system-ui, sans-serif`
    while (c.measureText(text).width > canvas.width - 28 && --size > 20)
    c.fillText(text, canvas.width / 2, canvas.height / 2 + 2)
    const map = new THREE.CanvasTexture(canvas)
    map.colorSpace = THREE.SRGBColorSpace
    map.anisotropy = 4
    const material = new THREE.MeshBasicMaterial({ map, toneMapped: false })
    materials.push(material)
    const mesh = new THREE.Mesh(new THREE.PlaneGeometry(WIDTH, HEIGHT), material)
    mesh.position.set(x, y, z)
    return mesh
  }
  return {
    of(index: number): THREE.Mesh[] {
      const level = building.levels.find((l) => l.index === index)
      if (!stairs || !level) return []
      const { x, width, bottom } = stairs.bounds
      const above = building.levels.find((l) => l.index === index + 1), below = building.levels.find((l) => l.index === index - 1)
      const y = level.elevation + 2.65, z = bottom + 0.075
      return [
        ...(above ? [plate(`↑ ${above.name}`, x + width * 0.26, y, z)] : []),
        ...(below ? [plate(`↓ ${below.name}`, x + width * 0.74, y, z)] : []),
      ]
    },
    dispose() { for (const m of materials) { m.map?.dispose(); m.dispose() } },
  }
}
