import { useCallback, useEffect, useRef, useState } from 'react'

interface RecognitionResult { readonly isFinal: boolean; readonly [index: number]: { transcript: string } }
interface Recognition {
  lang: string; continuous: boolean; interimResults: boolean
  onresult: ((e: { results: ArrayLike<RecognitionResult> }) => void) | null
  onerror: ((e: { error: string }) => void) | null
  onend: (() => void) | null
  start(): void; stop(): void; abort(): void
}

const Engine = (window as unknown as Record<string, new () => Recognition>).SpeechRecognition
  ?? (window as unknown as Record<string, new () => Recognition>).webkitSpeechRecognition

const ERRORS: Record<string, string> = {
  'not-allowed': 'Браузер не пускает к микрофону. Разрешите доступ в адресной строке или напишите текстом.',
  'service-not-allowed': 'В этом браузере распознавание речи отключено. Напишите текстом или откройте сайт в Chrome.',
  'audio-capture': 'Микрофон не найден. Подключите его или напишите текстом.',
  network: 'Распознаванию речи нужен интернет, а связи нет. Напишите текстом.',
  'no-speech': 'Ничего не слышно. Нажмите на микрофон и говорите чуть громче.',
}

const PAUSE = 2400

/** Слушает, пока человек говорит, и отдаёт всю фразу после паузы или нажатия на кнопку. */
export function useVoiceInput(onPhrase: (text: string) => void) {
  const [listening, setListening] = useState(false)
  const [heard, setHeard] = useState('')
  const [error, setError] = useState<string | null>(null)
  const recognition = useRef<Recognition | null>(null)
  const deliver = useRef(onPhrase)
  deliver.current = onPhrase

  const start = useCallback(() => {
    if (!Engine) { setError(ERRORS['service-not-allowed']); return }
    stopSpeaking()
    const r = new Engine()
    let text = '', timer = 0
    r.lang = 'ru-RU'
    r.continuous = true
    r.interimResults = true
    r.onresult = (e) => {
      text = Array.from(e.results).map((x) => x[0].transcript.trim()).join(' ')
      setHeard(text)
      clearTimeout(timer)
      timer = window.setTimeout(() => r.stop(), PAUSE)
    }
    r.onerror = (e) => { if (e.error !== 'aborted') setError(ERRORS[e.error] ?? 'Не удалось распознать речь. Попробуйте ещё раз или напишите текстом.') }
    r.onend = () => {
      clearTimeout(timer)
      recognition.current = null
      setListening(false)
      setHeard('')
      if (text.trim()) deliver.current(text.trim())
    }
    setError(null)
    setHeard('')
    recognition.current = r
    try { r.start(); setListening(true) } catch { setError('Микрофон занят. Подождите секунду и нажмите ещё раз.') }
  }, [])

  const stop = useCallback(() => recognition.current?.stop(), [])
  useEffect(() => () => { if (recognition.current) { recognition.current.onend = null; recognition.current.abort() } }, [])

  return { listening, heard, error, start, stop }
}

const synth = 'speechSynthesis' in window ? window.speechSynthesis : null
synth?.getVoices()

/** Есть ли в браузере русский голос. */
export const canSpeak = () => !!synth?.getVoices().some((v) => v.lang.startsWith('ru'))

/** Читает текст по предложениям: длинную фразу Chrome обрывает через 15 секунд. */
export function speak(text: string, onEnd: () => void) {
  if (!synth) { onEnd(); return }
  synth.cancel()
  const voices = synth.getVoices().filter((v) => v.lang.startsWith('ru'))
  const voice = voices.find((v) => /natural|google/i.test(v.name)) ?? voices[0]
  const parts = text.match(/[^.!?]+[.!?]+/g) ?? [text]
  parts.forEach((part, i) => {
    const u = new SpeechSynthesisUtterance(part.trim())
    u.lang = 'ru-RU'
    if (voice) u.voice = voice
    if (i === parts.length - 1) { u.onend = onEnd; u.onerror = onEnd }
    synth.speak(u)
  })
}

export const stopSpeaking = () => synth?.cancel()
