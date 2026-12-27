import * as THREE from 'three'

interface Buffer { position: number[]; normal: number[]; uv: number[]; index: number[] }

// Грани куба: нормаль, четыре угла, оси развёртки. UV — в метрах, чтобы масштаб текстуры был настоящим.
const FACES: { n: [number, number, number]; c: [number, number, number][]; u: number; v: number }[] = [
  { n: [1, 0, 0], c: [[1, 0, 1], [1, 0, 0], [1, 1, 0], [1, 1, 1]], u: 2, v: 1 },
  { n: [-1, 0, 0], c: [[0, 0, 0], [0, 0, 1], [0, 1, 1], [0, 1, 0]], u: 2, v: 1 },
  { n: [0, 1, 0], c: [[0, 1, 1], [1, 1, 1], [1, 1, 0], [0, 1, 0]], u: 0, v: 2 },
  { n: [0, -1, 0], c: [[0, 0, 0], [1, 0, 0], [1, 0, 1], [0, 0, 1]], u: 0, v: 2 },
  { n: [0, 0, 1], c: [[0, 0, 1], [1, 0, 1], [1, 1, 1], [0, 1, 1]], u: 0, v: 1 },
  { n: [0, 0, -1], c: [[1, 0, 0], [0, 0, 0], [0, 1, 0], [1, 1, 0]], u: 0, v: 1 },
]

/** Складывает тысячи деталей в одну геометрию на материал: сцена рисуется за десятки вызовов. */
export class Batch {
  private readonly buffers = new Map<string, Buffer>()
  private matrix = new THREE.Matrix4()
  private readonly point = new THREE.Vector3()

  /** Выполняет draw в локальных координатах, сдвинутых и повёрнутых вокруг Y. */
  at(x: number, y: number, z: number, rot: number, draw: () => void) {
    const saved = this.matrix
    this.matrix = saved.clone().multiply(new THREE.Matrix4().makeRotationY(rot).setPosition(x, y, z))
    draw()
    this.matrix = saved
  }

  /** Параллелепипед от минимального угла до максимального. */
  box(material: string, x0: number, y0: number, z0: number, x1: number, y1: number, z1: number) {
    if (x1 - x0 < 0.001 || y1 - y0 < 0.001 || z1 - z0 < 0.001) return
    const b = this.buffer(material)
    const min = [x0, y0, z0], max = [x1, y1, z1]
    for (const face of FACES) {
      const start = b.position.length / 3
      for (const corner of face.c) {
        const p = corner.map((c, i) => (c ? max[i] : min[i]))
        this.push(b, p[0], p[1], p[2], face.n[0], face.n[1], face.n[2], p[face.u], p[face.v])
      }
      b.index.push(start, start + 1, start + 2, start, start + 2, start + 3)
    }
  }

  /** Ящик по центру основания: x, z — центр, y — низ. */
  block(material: string, x: number, y: number, z: number, w: number, h: number, d: number) {
    this.box(material, x - w / 2, y, z - d / 2, x + w / 2, y + h, z + d / 2)
  }

  cylinder(material: string, x: number, y: number, z: number, radius: number, height: number, top = radius, segments = 16) {
    this.geometry(material, new THREE.CylinderGeometry(top, radius, height, segments).translate(x, y + height / 2, z))
  }

  sphere(material: string, x: number, y: number, z: number, radius: number, squash = 1, detail = 1) {
    this.geometry(material, new THREE.IcosahedronGeometry(radius, detail).scale(1, squash, 1).translate(x, y, z))
  }

  /** Люк стиральной машины: диск лицом к +z. */
  porthole(x: number, y: number, z: number) {
    this.geometry('steel', new THREE.CylinderGeometry(0.2, 0.2, 0.02, 24).rotateX(Math.PI / 2).translate(x, y, z))
    this.geometry('screen', new THREE.CylinderGeometry(0.15, 0.15, 0.03, 24).rotateX(Math.PI / 2).translate(x, y, z))
  }

  wheel(x: number, y: number, z: number) {
    this.geometry('dark', new THREE.CylinderGeometry(0.33, 0.33, 0.22, 20).rotateZ(Math.PI / 2).translate(x, y, z))
    this.geometry('steel', new THREE.CylinderGeometry(0.18, 0.18, 0.24, 12).rotateZ(Math.PI / 2).translate(x, y, z))
  }

  /** Плоский многоугольник; вершины против часовой стрелки, если смотреть с лицевой стороны. */
  polygon(material: string, points: [number, number, number][]) {
    const b = this.buffer(material)
    const [a, c, d] = points.map((p) => new THREE.Vector3(...p))
    const n = c.clone().sub(a).cross(d.clone().sub(a)).normalize()
    const u = Math.abs(n.y) > 0.99 ? new THREE.Vector3(1, 0, 0) : new THREE.Vector3(0, 1, 0).cross(n).normalize()
    const v = n.clone().cross(u)
    const start = b.position.length / 3
    for (const p of points) {
      const q = new THREE.Vector3(...p)
      this.push(b, q.x, q.y, q.z, n.x, n.y, n.z, q.dot(u), q.dot(v))
    }
    for (let i = 1; i + 1 < points.length; i++) b.index.push(start, start + i, start + i + 1)
  }

  geometry(material: string, geometry: THREE.BufferGeometry) {
    const b = this.buffer(material)
    const start = b.position.length / 3
    const { position, normal, uv } = geometry.attributes
    for (let i = 0; i < position.count; i++)
      this.push(b, position.getX(i), position.getY(i), position.getZ(i), normal.getX(i), normal.getY(i), normal.getZ(i), uv.getX(i), uv.getY(i))
    if (geometry.index) for (let i = 0; i < geometry.index.count; i++) b.index.push(start + geometry.index.getX(i))
    else for (let i = 0; i < position.count; i++) b.index.push(start + i)
    geometry.dispose()
  }

  build(materials: Record<string, THREE.Material>): THREE.Group {
    const group = new THREE.Group()
    for (const [name, b] of this.buffers) {
      const geometry = new THREE.BufferGeometry()
      geometry.setAttribute('position', new THREE.Float32BufferAttribute(b.position, 3))
      geometry.setAttribute('normal', new THREE.Float32BufferAttribute(b.normal, 3))
      geometry.setAttribute('uv', new THREE.Float32BufferAttribute(b.uv, 2))
      geometry.setIndex(b.index)
      const material = materials[name]
      if (!material) throw new Error(`Нет материала ${name}`)
      const mesh = new THREE.Mesh(geometry, material)
      const seeThrough = name === 'glass' || name === 'water' || name === 'lamp'
      mesh.castShadow = !seeThrough
      mesh.receiveShadow = !seeThrough
      group.add(mesh)
    }
    return group
  }

  private buffer(material: string) {
    let b = this.buffers.get(material)
    if (!b) this.buffers.set(material, (b = { position: [], normal: [], uv: [], index: [] }))
    return b
  }

  private push(b: Buffer, x: number, y: number, z: number, nx: number, ny: number, nz: number, u: number, v: number) {
    this.point.set(x, y, z).applyMatrix4(this.matrix)
    b.position.push(this.point.x, this.point.y, this.point.z)
    this.point.set(nx, ny, nz).transformDirection(this.matrix)
    b.normal.push(this.point.x, this.point.y, this.point.z)
    b.uv.push(u, v)
  }
}
