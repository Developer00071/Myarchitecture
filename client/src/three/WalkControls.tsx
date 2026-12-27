import { useFrame, useThree } from '@react-three/fiber'
import { useEffect, useRef } from 'react'
import * as THREE from 'three'
import type { Project, Room } from '../types'
import type { HouseModel } from './buildHouse'
import { move } from './movement'

export interface WalkState { x: number; z: number; yaw: number; level: number; room: Room | null }
/** Отклонение экранного джойстика, −1…1. */
export const joystick = { x: 0, y: 0 }

const EYE = 1.62
const WALK = 2.7
const RUN = 5

function spawnPoint(project: Project, roomId: string | null) {
  const { building } = project
  const ground = building.levels.find((l) => l.index === 0)!
  const all = building.levels.flatMap((l) => l.rooms.map((room) => ({ room, level: l })))
  const target = all.find((r) => r.room.id === roomId)
  if (!target) {
    const entrance = ground.rooms.find((r) => r.type === 'Entrance')
    if (entrance) return { x: entrance.bounds.x + entrance.bounds.width / 2, z: entrance.bounds.bottom - 0.7, y: 0, yaw: 0 }
    const hall = ground.rooms.find((r) => r.type === 'Hall')!.bounds
    return { x: hall.right - 0.6, z: hall.z + hall.depth / 2, y: 0, yaw: Math.PI / 2 }
  }

  // Встаём в дверях и смотрим в глубину комнаты.
  const { room, level } = target
  const b = room.bounds
  const cx = b.x + b.width / 2, cz = b.z + b.depth / 2
  const look = (x: number, z: number) => Math.atan2(-(cx - x), -(cz - z))
  if (room.type === 'Stairs') {
    const hall = level.rooms.find((r) => r.type === 'Hall')!.bounds
    const x = level.index < building.staircase!.topLevel ? b.x + b.width / 4 : b.x + (b.width * 3) / 4
    return { x, z: hall.z + hall.depth / 2, y: level.elevation, yaw: -Math.PI / 2 }
  }
  for (const wall of level.walls) {
    const mine = wall.roomA === room.id || wall.roomB === room.id
    const outdoor = room.isOutdoor && wall.isExterior
    if (!mine && !outdoor) continue
    const opening = wall.openings.find((o) => (room.isOutdoor ? o.kind === 'GlassDoor' : o.kind === 'Door' || o.kind === 'Passage'))
    if (!opening) continue
    const at = (wall.isVertical ? wall.z1 : wall.x1) + opening.offset + opening.width * (room.isOutdoor ? 0.75 : 0.5)
    let x = wall.isVertical ? wall.x1 : at, z = wall.isVertical ? at : wall.z1
    x += wall.isVertical ? Math.sign(cx - x) * 0.45 : 0
    z += wall.isVertical ? 0 : Math.sign(cz - z) * (room.isOutdoor ? 0.7 : 0.45)
    if (room.isOutdoor) return { x, z, y: level.elevation, yaw: cz < 0 ? 0 : Math.PI }
    return { x, z, y: level.elevation, yaw: look(x, z) }
  }
  return { x: cx, z: cz, y: level.elevation, yaw: 0 }
}

export function WalkControls({ project, house, target, onMove }: {
  project: Project; house: HouseModel
  /** Комната, в которую надо перенестись; stamp меняется при каждом запросе. */
  target: { roomId: string | null; stamp: number }
  onMove: (state: WalkState) => void
}) {
  const { camera, gl } = useThree()
  const light = useRef<THREE.PointLight>(null)
  const me = useRef({ x: 0, y: 0, z: 0, yaw: 0, pitch: 0, eye: 0, step: 0 })
  const keys = useRef(new Set<string>())

  useEffect(() => {
    const p = spawnPoint(project, target.roomId)
    Object.assign(me.current, p, { pitch: -0.05, eye: p.y })
  }, [project, target])

  useEffect(() => {
    const canvas = gl.domElement
    const down = (e: KeyboardEvent) => {
      if (e.target instanceof HTMLInputElement || e.target instanceof HTMLTextAreaElement) return
      if (e.code.startsWith('Arrow') || e.code === 'Space') e.preventDefault()
      keys.current.add(e.code)
    }
    const up = (e: KeyboardEvent) => keys.current.delete(e.code)
    const clear = () => keys.current.clear()
    let drag: number | null = null, lastX = 0, lastY = 0
    const turn = (dx: number, dy: number, speed: number) => {
      me.current.yaw -= dx * speed
      me.current.pitch = THREE.MathUtils.clamp(me.current.pitch - dy * speed, -1.35, 1.35)
    }
    const press = (e: PointerEvent) => {
      drag = e.pointerId; lastX = e.clientX; lastY = e.clientY
      if (e.pointerType === 'mouse') (canvas.requestPointerLock() as Promise<void> | undefined)?.catch?.(() => {})
    }
    const aim = (e: PointerEvent) => {
      if (document.pointerLockElement === canvas) turn(e.movementX, e.movementY, 0.0022)
      else if (drag === e.pointerId) { turn(e.clientX - lastX, e.clientY - lastY, 0.0045); lastX = e.clientX; lastY = e.clientY }
    }
    const release = (e: PointerEvent) => { if (drag === e.pointerId) drag = null }
    window.addEventListener('keydown', down)
    window.addEventListener('keyup', up)
    window.addEventListener('blur', clear)
    canvas.addEventListener('pointerdown', press)
    window.addEventListener('pointermove', aim)
    window.addEventListener('pointerup', release)
    window.addEventListener('pointercancel', release)
    return () => {
      window.removeEventListener('keydown', down)
      window.removeEventListener('keyup', up)
      window.removeEventListener('blur', clear)
      canvas.removeEventListener('pointerdown', press)
      window.removeEventListener('pointermove', aim)
      window.removeEventListener('pointerup', release)
      window.removeEventListener('pointercancel', release)
      if (document.pointerLockElement === canvas) document.exitPointerLock()
      for (const d of house.doors) d.pivot.rotation.y = d.pivot.userData.closed
    }
  }, [gl, house])

  useFrame((_, delta) => {
    const m = me.current, k = keys.current
    const dt = Math.min(delta, 0.05)
    const on = (...codes: string[]) => (codes.some((c) => k.has(c)) ? 1 : 0)
    m.yaw += (on('ArrowLeft', 'KeyQ') - on('ArrowRight', 'KeyE')) * 1.9 * dt
    let forward = on('KeyW', 'ArrowUp') - on('KeyS', 'ArrowDown') - joystick.y
    let side = on('KeyD') - on('KeyA') + joystick.x
    const size = Math.hypot(forward, side)
    if (size > 1) { forward /= size; side /= size }
    if (size > 0.05) {
      const distance = (on('ShiftLeft', 'ShiftRight') ? RUN : WALK) * dt
      const sin = Math.sin(m.yaw), cos = Math.cos(m.yaw)
      const steps = Math.ceil(distance / 0.1)
      for (let i = 0; i < steps; i++) move(m, (-sin * forward + cos * side) * distance / steps, (-cos * forward - sin * side) * distance / steps, house, project)
      m.step += distance
    }

    m.eye += (m.y - m.eye) * Math.min(1, dt * 11)
    camera.position.set(m.x, m.eye + EYE + Math.sin(m.step * 4.2) * 0.012, m.z)
    camera.rotation.set(m.pitch, m.yaw, 0, 'YXZ')

    for (const d of house.doors) {
      const near = Math.abs(d.y - m.y) < 1.4 && Math.hypot(d.x - m.x, d.z - m.z) < 1.5
      const goal = near ? d.swing : (d.pivot.userData.closed as number)
      d.pivot.rotation.y += (goal - d.pivot.rotation.y) * Math.min(1, dt * 7)
    }

    const level = [...project.building.levels].reverse().find((l) => m.y > l.elevation - 0.5) ?? project.building.levels[0]
    const room = level.rooms.find((r) => m.x >= r.bounds.x && m.x <= r.bounds.right && m.z >= r.bounds.z && m.z <= r.bounds.bottom) ?? null
    if (light.current) {
      const b = room?.bounds
      light.current.visible = !!room && !room.isOutdoor
      if (b) light.current.position.set(b.width > 6 ? m.x : b.x + b.width / 2, level.elevation + 2.3, b.z + b.depth / 2)
    }
    onMove({ x: m.x, z: m.z, yaw: m.yaw, level: level.index, room })
  })

  return <pointLight ref={light} intensity={7} distance={11} decay={1.6} color="#ffe9c7" />
}
