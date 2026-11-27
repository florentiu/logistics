import 'cally'
import { useLayoutEffect, useRef, useState } from 'react'
import { flushSync } from 'react-dom'
import { Icon } from './icon.tsx'

type Calendar = HTMLElementTagNameMap['calendar-date']

declare module 'react' {
  namespace JSX {
    interface IntrinsicElements {
      'date-field': React.HTMLAttributes<HTMLElement>
      'calendar-date': React.HTMLAttributes<Calendar> & {
        locale: string
        'first-day-of-week': string
        'format-weekday': string
        'show-outside-days': ''
        ref: React.Ref<Calendar>
        onchange: (event: Event) => void
        onfocusday: (event: CustomEvent<Date>) => void
      }
      'calendar-month': React.HTMLAttributes<HTMLElement>
    }
  }
}

const DAY_MS = 86_400_000
const weekdays = ['Du', 'Lu', 'Ma', 'Mi', 'Jo', 'Vi', 'Sâ']
const near = new Map([
  [-1, 'Ieri'],
  [0, 'Azi'],
  [1, 'Mâine'],
])
const month = new Intl.DateTimeFormat('ro-RO', { month: 'long', year: 'numeric', timeZone: 'UTC' })
const bucharestDay = new Intl.DateTimeFormat('ro-RO', { year: 'numeric', month: '2-digit', day: '2-digit', timeZone: 'Europe/Bucharest' })

function today() {
  const { year, month, day } = Object.fromEntries(bucharestDay.formatToParts(new Date()).map(({ type, value }) => [type, value]))
  return `${year}-${month}-${day}`
}

function parse(day: string): Date | null {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(day)) return null
  const date = new Date(`${day}T00:00:00Z`)
  return date.getUTCFullYear() > 0 && date.toISOString().slice(0, 10) === day ? date : null
}

function step(day: string, days: number) {
  const date = parse(day) ?? parse(today())!
  date.setUTCDate(date.getUTCDate() + days)
  const next = date.toISOString().slice(0, 10)
  return parse(next) ? next : null
}

function labelOf(day: string) {
  const date = parse(day)
  if (!date) return null
  const distance = (date.getTime() - parse(today())!.getTime()) / DAY_MS
  return `${near.get(distance) ?? weekdays[date.getUTCDay()]}, ${day.split('-').reverse().join('.')}`
}

function headingOf(date: Date) {
  const value = month.format(date)
  return value[0]!.toUpperCase() + value.slice(1)
}

/** Geometria ferestrei din main, raportată la porțiunea vizibilă a ecranului. */
function position(panel: HTMLDivElement, anchor: HTMLDivElement) {
  const viewport = window.visualViewport
  const width = viewport?.width ?? document.documentElement.clientWidth
  const height = viewport?.height ?? window.innerHeight
  const x = viewport?.offsetLeft ?? 0
  const y = viewport?.offsetTop ?? 0
  const box = anchor.getBoundingClientRect()
  const gap = 6
  const margin = 8
  panel.style.setProperty('--picker-viewport-width', `${Math.max(0, width - 2 * margin)}px`)
  panel.style.setProperty('--picker-viewport-height', `${Math.max(0, height - 2 * margin)}px`)
  const { offsetWidth: panelWidth, offsetHeight: panelHeight } = panel
  const above = box.top - y - margin - gap
  const below = y + height - margin - box.bottom - gap
  const top = panelHeight <= below || below >= above ? box.bottom + gap : box.top - gap - panelHeight
  panel.style.top = `${Math.max(y + margin, Math.min(top, y + height - panelHeight - margin))}px`
  panel.style.left = `${Math.max(x + margin, Math.min(box.left, x + width - panelWidth - margin))}px`
  panel.dataset.positioned = ''
}

type Props = { id: string; name: string; value: string }

/** Calendarul din main, cu trimiterea filtrelor după alegerea zilei. */
export function DateField(props: Props) {
  if (typeof HTMLElement === 'undefined' || typeof HTMLElement.prototype.showPopover !== 'function') {
    return (
      <input
        key={props.value}
        type="date"
        id={props.id}
        name={props.name}
        defaultValue={props.value}
        className="form-control form-control-sm"
        onChange={(event) => event.currentTarget.form?.requestSubmit()}
      />
    )
  }
  return <CalendarField {...props} />
}

function CalendarField({ id, name, value }: Props) {
  const input = useRef<HTMLInputElement>(null)
  const toggle = useRef<HTMLButtonElement>(null)
  const anchor = useRef<HTMLDivElement>(null)
  const popover = useRef<HTMLDivElement>(null)
  const calendar = useRef<Calendar>(null)
  const [open, setOpen] = useState(false)
  const [heading, setHeading] = useState('')
  const [draft, setDraft] = useState({ source: value, day: value })
  if (draft.source !== value) setDraft({ source: value, day: value })
  const day = draft.source === value ? draft.day : value
  const label = labelOf(day)
  const previous = step(day, -1)
  const next = step(day, 1)

  function choose(selected: string | null, close = false) {
    if (selected === null || !parse(selected)) return
    if (close && popover.current?.matches(':popover-open')) {
      popover.current.hidePopover()
      toggle.current?.focus()
    }
    if (selected === day) return
    flushSync(() => setDraft({ source: value, day: selected }))
    input.current?.form?.requestSubmit()
  }

  useLayoutEffect(() => {
    if (!open) return
    const panel = popover.current!
    const box = anchor.current!
    const viewport = window.visualViewport
    const place = () => {
      if (panel.matches(':popover-open')) position(panel, box)
    }
    const resize = new ResizeObserver(place)
    place()
    resize.observe(panel)
    window.addEventListener('resize', place)
    window.addEventListener('scroll', place, { capture: true, passive: true })
    viewport?.addEventListener('resize', place)
    viewport?.addEventListener('scroll', place)
    const frame = requestAnimationFrame(() => {
      if (!panel.matches(':popover-open')) return
      place()
      calendar.current?.focus({ preventScroll: true })
    })
    return () => {
      cancelAnimationFrame(frame)
      resize.disconnect()
      window.removeEventListener('resize', place)
      window.removeEventListener('scroll', place, true)
      viewport?.removeEventListener('resize', place)
      viewport?.removeEventListener('scroll', place)
      delete panel.dataset.positioned
    }
  }, [open])

  return (
    <date-field>
      <input ref={input} type="date" name={name} value={day} className="form-control form-control-sm" readOnly hidden tabIndex={-1} />
      <div className="input-group input-group-sm date-field-group" ref={anchor}>
        <button
          type="button"
          className="btn btn-outline-secondary date-field-step is-previous"
          aria-label="Ziua dinainte"
          disabled={!previous}
          onClick={() => choose(previous)}
        >
          <Icon name="chevron-right" />
        </button>
        <button
          ref={toggle}
          id={id}
          type="button"
          className="form-control form-control-sm date-field-toggle"
          popoverTarget={`${id}-calendar`}
          aria-controls={`${id}-calendar`}
          aria-haspopup="dialog"
          aria-expanded={open}
          aria-labelledby={`${id}-label ${id}-value`}
        >
          <span className={label ? 'date-field-value' : 'date-field-value is-empty'} id={`${id}-value`}>
            {label ?? 'Alege ziua'}
          </span>
          <Icon name="calendar-event" />
        </button>
        <button type="button" className="btn btn-outline-secondary date-field-step" aria-label="Ziua următoare" disabled={!next} onClick={() => choose(next)}>
          <Icon name="chevron-right" />
        </button>
      </div>
      <div
        ref={popover}
        className="date-field-popover"
        id={`${id}-calendar`}
        popover="auto"
        role="dialog"
        aria-label="Alege ziua"
        onBeforeToggle={(event) => {
          if (event.newState !== 'open') return
          const element = calendar.current!
          const current = today()
          const focused = day || current
          element.today = current
          element.value = day
          element.focusedDate = focused
          setHeading(headingOf(parse(focused) ?? parse(current)!))
        }}
        onToggle={(event) => setOpen(event.newState === 'open')}
      >
        <calendar-date
          ref={calendar}
          className="date-field-calendar"
          locale="ro-RO"
          first-day-of-week="1"
          format-weekday="short"
          show-outside-days=""
          onchange={(event) => {
            event.stopPropagation()
            choose(calendar.current?.value ?? null, true)
          }}
          onfocusday={({ detail }) => setHeading(headingOf(detail))}
        >
          <span slot="heading" className="date-field-heading" aria-hidden="true">
            {heading}
          </span>
          <span slot="previous">
            <Icon name="chevron-right" />
            <span className="visually-hidden">Luna dinainte</span>
          </span>
          <span slot="next">
            <Icon name="chevron-right" />
            <span className="visually-hidden">Luna următoare</span>
          </span>
          <calendar-month />
        </calendar-date>
        <div className="date-field-actions">
          <button type="button" className="btn btn-sm btn-outline-secondary" onClick={() => choose(today(), true)}>
            Azi
          </button>
        </div>
      </div>
    </date-field>
  )
}
