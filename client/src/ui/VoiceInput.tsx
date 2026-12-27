import { useState } from 'react'
import { useVoiceInput } from '../voice'
import { Icon } from './Icon'

/** Микрофон и строка ввода: одна и та же фраза, сказанная или написанная. */
export function VoiceInput({ large = false, busy, error, placeholder, action, onSubmit }: {
  large?: boolean; busy: string | null; error: string | null; placeholder: string; action: string
  onSubmit: (text: string) => void
}) {
  const [text, setText] = useState('')
  const voice = useVoiceInput((phrase) => { setText(phrase); onSubmit(phrase) })
  const message = voice.error ?? error

  return (
    <form
      className={`voice${large ? ' is-large' : ''}${voice.listening ? ' is-listening' : ''}`}
      onSubmit={(e) => { e.preventDefault(); if (text.trim() && !busy) { onSubmit(text.trim()); if (!large) setText('') } }}
    >
      {voice.listening && large && <p className="voice-heard" aria-live="polite">{voice.heard || 'Говорите, я слушаю…'}</p>}
      <div className="voice-row">
        <button
          type="button" className="mic" disabled={!!busy} aria-pressed={voice.listening}
          aria-label={voice.listening ? 'Закончить запись' : 'Сказать голосом'} onClick={voice.listening ? voice.stop : voice.start}
        >
          <Icon name={voice.listening ? 'stop' : 'mic'} />
          {large && <span>{busy ?? (voice.listening ? 'Готово, стройте' : 'Сказать голосом')}</span>}
        </button>
        <label className="voice-field">
          <span className="sr-only">Описание словами</span>
          <input
            value={voice.listening && !large ? voice.heard : text} readOnly={voice.listening} maxLength={2000} enterKeyHint="go"
            placeholder={voice.listening ? 'Слушаю…' : busy && !large ? busy : placeholder} onChange={(e) => setText(e.target.value)}
          />
          <button type="submit" disabled={!text.trim() || !!busy}>{action}</button>
        </label>
      </div>
      {message && <p className="voice-error" role="alert">{message}</p>}
    </form>
  )
}
