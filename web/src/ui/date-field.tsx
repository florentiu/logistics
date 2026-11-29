import 'cally'
import { useRef, useState } from 'react'
import { flushSync } from 'react-dom'
import { Button } from '../components/ui/button.tsx'
import { inputVariants } from '../components/ui/input-variants.ts'
import { popoverSupported, useAnchoredPopover } from './anchored-popover.ts'
import { today } from './format.ts'
import { Icon } from './icon.tsx'
import { Input } from '../components/ui/input.tsx'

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

type Props = { id: string; name: string; value: string }

/** Calendarul din main, cu trimiterea filtrelor după alegerea zilei. */
export function DateField(props: Props) {
  if (!popoverSupported()) {
    return (
      <Input
        size="sm"
        key={props.value}
        type="date"
        id={props.id}
        name={props.name}
        defaultValue={props.value}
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

  useAnchoredPopover(open, popover, anchor, { focus: calendar })

  return (
    <date-field>
      <input ref={input} type="date" name={name} value={day} readOnly hidden tabIndex={-1} />
      <div className="input-group input-group-sm date-field-group" ref={anchor}>
        <Button
          type="button"
          variant="outline"
          size="sm"
          className="date-field-step is-previous"
          aria-label="Ziua dinainte"
          disabled={!previous}
          onClick={() => choose(previous)}
        >
          <Icon name="chevron-right" />
        </Button>
        <button
          ref={toggle}
          id={id}
          type="button"
          // arată și se așază ca un câmp (stilurile paginilor îl prind ca pe unul)
          data-slot="input"
          className={`${inputVariants({ size: 'sm' })} date-field-toggle`}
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
        <Button type="button" variant="outline" size="sm" className="date-field-step" aria-label="Ziua următoare" disabled={!next} onClick={() => choose(next)}>
          <Icon name="chevron-right" />
        </Button>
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
          <Button type="button" variant="outline" size="sm" onClick={() => choose(today(), true)}>
            Azi
          </Button>
        </div>
      </div>
    </date-field>
  )
}
