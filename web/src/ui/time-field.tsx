import { useRef, useState, type KeyboardEvent } from 'react'
import { flushSync } from 'react-dom'
import { popoverSupported, useAnchoredPopover } from './anchored-popover.ts'
import { Icon } from './icon.tsx'
import { inputVariants } from '../components/ui/input-variants.ts'
import { Input } from '../components/ui/input.tsx'

declare module 'react' {
  namespace JSX {
    interface IntrinsicElements {
      'time-field': React.HTMLAttributes<HTMLElement>
    }
  }
}

const DAY = 24 * 60
const TYPING_MS = 900
const pad = (n: number) => String(n).padStart(2, '0')
const text = (minutes: number) => `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}`

/** Minutele din „HH:mm”, sau null. */
function minutesOf(value: string): number | null {
  const match = /^([01]\d|2[0-3]):([0-5]\d)/.exec(value)
  return match ? Number(match[1]) * 60 + Number(match[2]) : null
}

type Props = {
  /** Id-ul câmpului, pentru <label htmlFor>; eticheta are id-ul `${id}-label`. */
  id: string
  /** Eticheta câmpului: numele listei („Alege: ora limită”). */
  label: string
  /** Ora, „HH:mm”. */
  value: string
  onChange: (value: string) => void
  /** Din câte în câte minute sunt orele din listă. */
  step?: number
  invalid?: boolean
  describedBy?: string
}

/**
 * Câmpul de oră al aplicației: un buton cu ora, care deschide lista orelor din `step` în `step` minute (ora
 * câmpului apare și când e între ele). Lista merge din tastatură: săgeți, PageUp / PageDown câte o oră, Home /
 * End, Enter sau spațiu alege, Esc închide, iar cifrele tastate („17”, „1730”) sar la ora potrivită. Fără
 * popover în browser rămâne câmpul nativ.
 */
export function TimeField(props: Props) {
  if (!popoverSupported()) {
    return (
      <Input
        type="time"
        id={props.id}
        value={props.value}
        required
        aria-invalid={props.invalid || undefined}
        aria-describedby={props.describedBy}
        onChange={(event) => props.onChange(event.target.value)}
      />
    )
  }
  return <ListField {...props} />
}

function ListField({ id, label, value, onChange, step = 15, invalid = false, describedBy }: Props) {
  const toggle = useRef<HTMLButtonElement>(null)
  const popover = useRef<HTMLDivElement>(null)
  const list = useRef<HTMLUListElement>(null)
  const typed = useRef({ digits: '', at: -Infinity })
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState<number | null>(null)
  const listId = `${id}-list`
  const current = minutesOf(value)
  const options = [...new Set([...Array.from({ length: Math.ceil(DAY / step) }, (_, i) => i * step), ...(current === null ? [] : [current])])].sort(
    (a, b) => a - b,
  )

  /** Opțiunea activă (sau prima, dacă ora nu e în listă); cu `scroll`, lista se derulează până la ea, nu și pagina. */
  function activate(minutes: number, { scroll = true, center = false } = {}) {
    const target = options.includes(minutes) ? minutes : options[0]!
    setActive(target)
    const box = list.current
    const option = document.getElementById(`${listId}-${target}`)
    if (!scroll || !box || !option) return
    const { offsetTop: top, offsetHeight: height } = option
    if (center) box.scrollTop = top - (box.clientHeight - height) / 2
    else if (top < box.scrollTop) box.scrollTop = top
    else if (top + height > box.scrollTop + box.clientHeight) box.scrollTop = top + height - box.clientHeight
  }

  /** Opțiunea la `delta` poziții de cea activă; în capetele listei rămâne acolo. */
  function move(delta: number) {
    const index = active === null ? -1 : options.indexOf(active)
    activate(options[Math.min(options.length - 1, Math.max(0, index + delta))]!)
  }

  /** Cifrele tastate una după alta („1”, „17”, „173”) sar la prima oră care începe cu ele. */
  function type(digit: string, at: number) {
    const digits = at - typed.current.at > TYPING_MS ? digit : typed.current.digits + digit
    typed.current = { digits, at }
    const found = options.find((option) => text(option).replace(':', '').startsWith(digits))
    if (found !== undefined) activate(found, { center: true })
  }

  /** Alege ora: închide lista, cu focusul înapoi pe buton, și o dă paginii, dacă e alta. */
  function pick(minutes: number | null) {
    if (minutes === null || toggle.current?.matches(':disabled')) return
    if (popover.current?.matches(':popover-open')) {
      popover.current.hidePopover()
      toggle.current?.focus()
    }
    if (text(minutes) !== value) onChange(text(minutes))
  }

  function key(event: KeyboardEvent<HTMLUListElement>) {
    const hour = Math.max(1, Math.round(60 / step))
    const keys: Record<string, () => void> = {
      ArrowDown: () => move(1),
      ArrowUp: () => move(-1),
      PageDown: () => move(hour),
      PageUp: () => move(-hour),
      Home: () => move(-Infinity),
      End: () => move(Infinity),
      Enter: () => pick(active),
      ' ': () => pick(active),
    }
    const action = keys[event.key]
    if (action) {
      event.preventDefault()
      action()
    } else if (event.key === 'Tab') {
      popover.current?.hidePopover() // focusul revine pe buton, apoi Tab merge mai departe
    } else if (/^\d$/.test(event.key)) {
      type(event.key, event.timeStamp)
    }
  }

  /** Ora de acum, rotunjită la pas: lista se deschide acolo când câmpul e gol. */
  function nearest() {
    const now = new Date()
    return (Math.round((now.getHours() * 60 + now.getMinutes()) / step) * step) % DAY
  }

  useAnchoredPopover(open, popover, toggle, { matchWidth: true, focus: list })

  return (
    <time-field>
      <button
        ref={toggle}
        id={id}
        type="button"
        // arată și se așază ca un câmp (stilurile paginilor îl prind ca pe unul)
        data-slot="input"
        className={`${inputVariants()} time-field-toggle`}
        popoverTarget={listId}
        aria-controls={listId}
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-labelledby={`${id}-label ${id}-value`}
        aria-invalid={invalid || undefined}
        aria-describedby={describedBy}
      >
        <span className={current === null ? 'time-field-value is-empty' : 'time-field-value'} id={`${id}-value`}>
          {current === null ? 'Alege ora' : text(current)}
        </span>
        <Icon name="clock" />
      </button>
      <div
        ref={popover}
        className="time-field-popover"
        id={listId}
        popover="auto"
        onToggle={(event) => {
          const opened = event.newState === 'open'
          flushSync(() => setOpen(opened)) // întâi fereastra se așază (înălțimea listei depinde de loc), apoi lista sare la ora câmpului
          if (opened) activate(current ?? nearest(), { center: true })
        }}
      >
        <ul
          ref={list}
          className="time-field-list"
          role="listbox"
          tabIndex={-1}
          aria-label={`Alege: ${label.toLowerCase()}`}
          aria-activedescendant={active === null ? undefined : `${listId}-${active}`}
          onKeyDown={key}
        >
          {options.map((option) => (
            <li
              key={option}
              id={`${listId}-${option}`}
              role="option"
              aria-selected={option === current}
              className={option === active ? 'is-active' : undefined}
              onClick={() => pick(option)}
              onMouseMove={() => activate(option, { scroll: false })}
            >
              {text(option)}
            </li>
          ))}
        </ul>
      </div>
    </time-field>
  )
}
