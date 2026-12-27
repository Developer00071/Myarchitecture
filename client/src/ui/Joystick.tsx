import { useEffect, useRef, type PointerEvent } from 'react'
import { joystick } from '../three/WalkControls'

const REACH = 44

export function Joystick() {
  const knob = useRef<HTMLDivElement>(null)
  const origin = useRef<[number, number] | null>(null)
  const set = (x: number, y: number) => {
    const length = Math.max(1, Math.hypot(x, y) / REACH)
    joystick.x = x / length / REACH
    joystick.y = y / length / REACH
    if (knob.current) knob.current.style.transform = `translate(${x / length}px, ${y / length}px)`
  }
  useEffect(() => () => { joystick.x = joystick.y = 0 }, [])
  const down = (e: PointerEvent<HTMLDivElement>) => { e.currentTarget.setPointerCapture(e.pointerId); origin.current = [e.clientX, e.clientY] }
  const move = (e: PointerEvent) => { if (origin.current) set(e.clientX - origin.current[0], e.clientY - origin.current[1]) }
  const up = () => { origin.current = null; set(0, 0) }
  return <div className="joystick" aria-hidden="true" onPointerDown={down} onPointerMove={move} onPointerUp={up} onPointerCancel={up}><div ref={knob} /></div>
}
