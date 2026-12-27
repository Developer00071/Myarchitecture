import { useSyncExternalStore, type MouseEvent, type ReactNode } from 'react'

const listeners = new Set<() => void>()
const notify = () => { for (const l of listeners) l() }
window.addEventListener('popstate', notify)

export const usePath = () => useSyncExternalStore((l) => { listeners.add(l); return () => listeners.delete(l) }, () => location.pathname)

export function navigate(to: string, replace = false) {
  if (to === location.pathname) return
  if (replace) history.replaceState(null, '', to)
  else history.pushState(null, '', to)
  notify()
}

export function Link({ to, className, children }: { to: string; className?: string; children: ReactNode }) {
  const go = (e: MouseEvent) => {
    if (e.ctrlKey || e.metaKey || e.shiftKey || e.button !== 0) return
    e.preventDefault()
    navigate(to)
  }
  return <a href={to} className={className} onClick={go}>{children}</a>
}
