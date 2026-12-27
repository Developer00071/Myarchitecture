import { useEffect, useState } from 'react'

/** Необратимое действие: первое нажатие спрашивает, второе выполняет. */
export function ConfirmButton({ label, question, disabled, onConfirm }: { label: string; question: string; disabled?: boolean; onConfirm: () => void }) {
  const [asked, setAsked] = useState(false)
  useEffect(() => {
    if (!asked) return
    const timer = setTimeout(() => setAsked(false), 5000)
    return () => clearTimeout(timer)
  }, [asked])
  return (
    <button className={`small${asked ? ' is-danger' : ''}`} disabled={disabled} onBlur={() => setAsked(false)} onClick={() => { if (asked) onConfirm(); setAsked(!asked) }}>
      {asked ? question : label}
    </button>
  )
}
