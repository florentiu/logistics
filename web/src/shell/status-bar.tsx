import { useEffect, useState, type ReactNode } from 'react'
import { useGetApiStatus, type AppResponse, type StatusResponse } from '../api/generated.ts'
import { dayPhase, duration } from '../planning/day-phase.ts'

const REFRESH_MS = 30_000 // starea zilei se citește din nou
const TICK_MS = 15_000 // numărătorile („2 h 10 min până la …”) merg singure

// ora României, oricare ar fi ora calculatorului
const hourMinute = new Intl.DateTimeFormat('ro-RO', { timeZone: 'Europe/Bucharest', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
const withSeconds = new Intl.DateTimeFormat('ro-RO', { timeZone: 'Europe/Bucharest', hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23' })

type Tone = '' | 'accent' | 'success' | 'warning' | 'danger'
type Item = { key: string; tone: Tone; text: ReactNode; title?: string }
type Sync = { at: Date | null; ok: boolean | null }

/** Etapa zilei: până când se primesc comenzi, până când se planifică (roșu în ultima jumătate de oră). */
function phase(status: StatusResponse, now: Date): Item {
  const phase = dayPhase(status, now)
  if (phase.id === 'orders') {
    const text = (
      <>
        Se primesc comenzi · <strong>{duration(phase.remaining)}</strong> până la {phase.until}
      </>
    )
    return { key: 'phase', tone: 'accent', text, title: 'Comenzile de până la ora limită intră în planul de azi.' }
  }
  if (phase.id === 'planning') {
    const text = (
      <>
        Planificare · <strong>{duration(phase.remaining)}</strong> până la {phase.until}
      </>
    )
    return { key: 'phase', tone: phase.remaining <= 30 ? 'danger' : 'warning', text, title: 'Planul de azi trebuie confirmat până la această oră.' }
  }
  return { key: 'phase', tone: '', text: `Planificarea s-a încheiat la ${phase.until}` }
}

/** Planul de azi: confirmat sau ce mai e de rezolvat. */
function plan(status: StatusResponse): Item {
  if (status.confirmedAt) {
    return { key: 'plan', tone: 'success', text: `Plan confirmat la ${hourMinute.format(new Date(status.confirmedAt))}` }
  }
  const open = status.unplanned
  return open > 0
    ? {
        key: 'plan',
        tone: 'danger',
        text: (
          <>
            Plan neconfirmat · <strong>{open}</strong> {open === 1 ? 'neplanificată' : 'neplanificate'}
          </>
        ),
        title: 'Comenzi încă neplanificate în planul de azi',
      }
    : { key: 'plan', tone: 'warning', text: 'Plan neconfirmat · gata de confirmat', title: 'Planul de azi e gata de confirmat' }
}

/** Rutarea, doar când e o problemă: atunci kilometrii și costurile din plan sunt aproximative. */
function routing(status: StatusResponse): Item | null {
  return status.distancesEstimated
    ? {
        key: 'routing',
        tone: 'warning',
        text: 'Distanțe aproximative · rutarea nu răspunde',
        title:
          'Serverul de rutare nu răspunde. Kilometrii, ocolurile și costurile din plan sunt estimate (linie dreaptă × 1,2), iar pe hartă traseele sunt linii drepte.',
      }
    : null
}

/** Legătura cu serverul: când s-a citit ultima dată starea, sau că nu se poate citi. */
function connection(sync: Sync): Item | null {
  if (sync.ok === false) {
    const last = sync.at ? ` Ultima actualizare reușită: ${hourMinute.format(sync.at)}.` : ''
    return { key: 'sync', tone: 'danger', text: 'Fără legătură cu serverul', title: `Starea zilei nu s-a putut citi.${last} Se reîncearcă singur.` }
  }
  return sync.at
    ? { key: 'sync', tone: '', text: `Actualizat la ${withSeconds.format(sync.at)}`, title: 'Starea zilei se citește din nou la fiecare 30 de secunde.' }
    : null
}

/**
 * Bara de status, jos, pe toată lățimea (ca în editoare): etapa zilei, planul de azi, rutarea (doar cu o
 * problemă) și legătura cu serverul; în dreapta, firma și versiunea.
 */
export function StatusBar({ app }: { app: AppResponse }) {
  const { data: status, dataUpdatedAt, isError, isSuccess } = useGetApiStatus({ query: { refetchInterval: REFRESH_MS } })
  // fără răspuns la ultima citire, legătura e pierdută (starea rămâne cea de la ultima citire reușită)
  const sync: Sync = { at: dataUpdatedAt ? new Date(dataUpdatedAt) : null, ok: isError ? false : isSuccess ? true : null }
  const [now, setNow] = useState(() => new Date())

  useEffect(() => {
    const ticking = window.setInterval(() => setNow(new Date()), TICK_MS)
    return () => window.clearInterval(ticking)
  }, [])

  const items: Item[] = status
    ? [phase(status, now), plan(status), routing(status), connection(sync)].filter((item) => item !== null)
    : [connection(sync) ?? { key: 'loading', tone: '', text: 'Se încarcă…' }]

  return (
    <footer className="statusbar" aria-label="Starea aplicației">
      <div className="statusbar-left" aria-live="polite">
        {items.map((item) => {
          const className = item.tone ? `statusbar-item is-${item.tone}` : 'statusbar-item'
          return (
            <span key={item.key} className={className} data-item={item.key} title={item.title}>
              <span className="statusbar-dot" aria-hidden="true" />
              <span>{item.text}</span>
            </span>
          )
        })}
      </div>
      <div className="statusbar-right">
        {app.company && <span className="statusbar-item">{app.company}</span>}
        <span className="statusbar-item">Logistics {app.version}</span>
      </div>
    </footer>
  )
}
