import { Html, OrbitControls, PerformanceMonitor } from '@react-three/drei'
import { Canvas, useFrame, useThree } from '@react-three/fiber'
import { useEffect, useMemo, useRef, useState } from 'react'
import * as THREE from 'three'
import { RoomEnvironment } from 'three/examples/jsm/environments/RoomEnvironment.js'
import type { OrbitControls as OrbitControlsImpl } from 'three-stdlib'
import type { Project, Room } from '../types'
import { buildHouse, type HouseModel } from './buildHouse'
import { WalkControls, type WalkState } from './WalkControls'

export type View = 'all' | number

interface Props {
  project: Project
  view: View
  evening?: boolean
  /** null — смотрим снаружи; иначе идём внутри, начиная с указанной комнаты. */
  walk?: { roomId: string | null; stamp: number } | null
  selectedRoom?: string | null
  turntable?: boolean
  /** Сдвиг дома в кадре, доли ширины и высоты: освобождает место под текст. */
  shift?: [number, number]
  onMove?: (state: WalkState) => void
  onPickRoom?: (room: Room) => void
}

export function HouseScene(props: Props) {
  // На слабой видеокарте снижаем разрешение, а не частоту кадров.
  const [dpr, setDpr] = useState(1.25)
  return (
    <Canvas
      shadows="percentage" dpr={Math.min(dpr, window.devicePixelRatio)} camera={{ fov: 42, near: 0.08, far: 420 }}
      gl={{ antialias: true, powerPreference: 'high-performance', toneMapping: THREE.NeutralToneMapping, toneMappingExposure: 0.92 }}
    >
      <PerformanceMonitor bounds={() => [28, 52]} flipflops={3} onDecline={() => setDpr((d) => Math.max(0.7, d - 0.2))} onIncline={() => setDpr((d) => Math.min(1.75, d + 0.2))} />
      <Stage {...props} />
    </Canvas>
  )
}

function Stage({ project, view, evening = false, walk = null, selectedRoom = null, turntable = false, shift = [0, 0], onMove, onPickRoom }: Props) {
  const house = useMemo(() => buildHouse(project), [project])
  useEffect(() => () => house.dispose(), [house])
  const { gl, camera } = useThree()
  const walking = !!walk
  useEffect(() => {
    const c = camera as THREE.PerspectiveCamera
    c.fov = walking ? 66 : 42
    c.updateProjectionMatrix()
  }, [camera, walking])

  useEffect(() => {
    house.lamp.emissiveIntensity = evening ? 3.2 : 0.7
    const cut = walk || view === 'all' ? null : view
    house.roof.visible = cut === null
    for (const level of house.levels) {
      level.body.visible = cut === null || level.index <= cut
      level.ceiling.visible = cut === null || level.index < cut
      level.cut.visible = level.index === cut
    }
    // Солнце и стены неподвижны, поэтому карту теней хватает посчитать один раз.
    gl.shadowMap.autoUpdate = false
    gl.shadowMap.needsUpdate = true
  }, [gl, house, view, walk, evening])

  const level = typeof view === 'number' ? project.building.levels.find((l) => l.index === view) : undefined
  return (
    <>
      <Sky evening={evening} />
      <Lights project={project} evening={evening} inside={!!walk} />
      <primitive object={house.root} />
      {walk
        ? <WalkControls project={project} house={house} target={walk} onMove={onMove ?? (() => {})} />
        : <Orbit project={project} house={house} view={view} selectedRoom={selectedRoom} turntable={turntable} shift={shift} />}
      {!walk && !turntable && level?.rooms.map((room) => (
        <Html key={room.id} center position={[room.bounds.x + room.bounds.width / 2, level.elevation + 1.3, room.bounds.z + room.bounds.depth / 2]} zIndexRange={[5, 0]}>
          <button className={`room-tag${room.id === selectedRoom ? ' is-selected' : ''}`} onClick={() => onPickRoom?.(room)}>
            {room.name}<b>{room.area.toLocaleString('ru-RU')} м²</b>
          </button>
        </Html>
      ))}
    </>
  )
}

function Sky({ evening }: { evening: boolean }) {
  const { gl, scene } = useThree()
  useEffect(() => {
    const pmrem = new THREE.PMREMGenerator(gl)
    const target = pmrem.fromScene(new RoomEnvironment(), 0.04)
    scene.environment = target.texture
    return () => { scene.environment = null; target.dispose(); pmrem.dispose() }
  }, [gl, scene])

  const horizon = evening ? '#e9a77c' : '#e6f0f3'
  useEffect(() => {
    scene.environmentIntensity = evening ? 0.16 : 0.42
    scene.fog = new THREE.Fog(horizon, 90, 260)
  }, [scene, evening, horizon])

  const map = useMemo(() => {
    const canvas = document.createElement('canvas')
    canvas.width = 4; canvas.height = 256
    const c = canvas.getContext('2d')!
    const g = c.createLinearGradient(0, 0, 0, 256)
    for (const [stop, color] of evening
      ? [[0, '#1d3350'], [0.32, '#4a5f82'], [0.46, '#c98f86'], [0.5, '#f0b183'], [1, '#e9a77c']] as const
      : [[0, '#7fb4d6'], [0.3, '#b3d5e6'], [0.48, '#e6f0f3'], [1, '#e6f0f3']] as const) g.addColorStop(stop, color)
    c.fillStyle = g
    c.fillRect(0, 0, 4, 256)
    const t = new THREE.CanvasTexture(canvas)
    t.colorSpace = THREE.SRGBColorSpace
    return t
  }, [evening])
  useEffect(() => () => map.dispose(), [map])

  return (
    <mesh scale={350}>
      <sphereGeometry args={[1, 32, 24]} />
      <meshBasicMaterial map={map} side={THREE.BackSide} fog={false} toneMapped={false} depthWrite={false} />
    </mesh>
  )
}

function Lights({ project, evening, inside }: { project: Project; evening: boolean; inside: boolean }) {
  const { building, site } = project
  const light = useRef<THREE.DirectionalLight>(null)
  const cx = building.width / 2, cz = building.depth / 2
  const reach = Math.min(32, Math.max(building.width, building.depth, site ? Math.max(site.plot.width, site.plot.depth) * 0.75 : 0, 12))
  useEffect(() => {
    const l = light.current!
    l.target.position.set(cx, 0, cz)
    l.target.updateMatrixWorld()
    Object.assign(l.shadow.camera, { left: -reach, right: reach, top: reach, bottom: -reach, near: 1, far: 160 })
    l.shadow.camera.updateProjectionMatrix()
  }, [cx, cz, reach])
  const [sx, sy, sz] = evening ? [-46, 16, 34] : [-26, 44, 36]
  return (
    <>
      <hemisphereLight args={evening ? ['#8fa6cf', '#5d5148', inside ? 0.75 : 0.6] : ['#e9f4fb', '#b9b296', inside ? 1.5 : 1.15]} />
      <directionalLight
        ref={light} castShadow position={[cx + sx, sy, cz + sz]} color={evening ? '#ffb27a' : '#fff3dc'} intensity={evening ? 1.5 : 3.1}
        shadow-mapSize={[4096, 4096]} shadow-bias={-0.0003} shadow-normalBias={0.035}
      />
    </>
  )
}

function Orbit({ project, house, view, selectedRoom, turntable, shift }: { project: Project; house: HouseModel; view: View; selectedRoom: string | null; turntable: boolean; shift: [number, number] }) {
  const controls = useRef<OrbitControlsImpl>(null)
  const { camera, size } = useThree()
  const goal = useRef<{ target: THREE.Vector3; position: THREE.Vector3 } | null>(null)
  const { building, site } = project
  // В узком кадре отодвигаемся, чтобы дом помещался по ширине.
  const fit = Math.round(Math.min(2.4, Math.max(1, (1.15 * size.height) / size.width)) * 5) / 5

  useEffect(() => {
    const c = camera as THREE.PerspectiveCamera
    if (shift[0] || shift[1]) c.setViewOffset(size.width, size.height, -shift[0] * size.width, -shift[1] * size.height, size.width, size.height)
    else c.clearViewOffset()
    return () => c.clearViewOffset()
  }, [camera, size, shift[0], shift[1]])

  useEffect(() => {
    const room = selectedRoom ? building.levels.flatMap((l) => l.rooms.map((r) => ({ r, y: l.elevation }))).find((x) => x.r.id === selectedRoom) : null
    const garage = building.levels.flatMap((l) => l.rooms).find((r) => r.type === 'Garage')
    const width = garage ? garage.bounds.right : building.width
    const target = room
      ? new THREE.Vector3(room.r.bounds.x + room.r.bounds.width / 2, room.y, room.r.bounds.z + room.r.bounds.depth / 2)
      : new THREE.Vector3(width / 2, view === 'all' ? building.levels.at(-1)!.elevation * 0.4 + 0.6 : view * building.levelHeight, building.depth / 2)
    const span = Math.max(width, building.depth * 1.25) * fit
    const position = target.clone()
    if (room) position.add(new THREE.Vector3(1.5, 9, 7))
    else if (view === 'all') position.add(new THREE.Vector3(-0.62, 0.52, 1.12).multiplyScalar(span * (turntable ? 1.45 : site ? 1.18 : 1.35)))
    else position.add(new THREE.Vector3(-0.12, 1.3, 0.78).multiplyScalar(span * (turntable ? 1.7 : 1.12)))
    goal.current = { target, position }
    if (camera.position.length() < 0.01 || Math.abs(camera.position.y - 1.62) < 0.2 || !controls.current?.target.lengthSq()) {
      camera.position.copy(position)
      controls.current?.target.copy(target)
      goal.current = null
    }
    camera.rotation.order = 'XYZ'
  }, [house, view, selectedRoom, fit])

  useFrame((_, dt) => {
    const c = controls.current
    if (!goal.current || !c) return
    const t = 1 - Math.exp(-dt * 5)
    camera.position.lerp(goal.current.position, t)
    c.target.lerp(goal.current.target, t)
    if (camera.position.distanceTo(goal.current.position) < 0.05) goal.current = null
  })

  return (
    <OrbitControls
      ref={controls} makeDefault enableDamping dampingFactor={0.08} minDistance={4} maxDistance={90} maxPolarAngle={project.site ? 1.5 : 2.2}
      enableRotate={!turntable} enableZoom={!turntable} enablePan={!turntable} autoRotate={turntable} autoRotateSpeed={0.45} onStart={() => { goal.current = null }}
    />
  )
}
