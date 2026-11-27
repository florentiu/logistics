import { useCallback, useEffect, useState, type ReactNode } from 'react'
import { getApiStatus, type AppResponse, type StatusResponse } from '../api/generated.ts'
import { AddressLink } from './address-link.tsx'
import styles from './status-bar.module.css'

const REFRESH_MS = 30_000 // starea zilei se citește din nou
const TICK_MS = 15_000 // numărătorile („2 h 10 min până la …”) merg singure

// ora României, oricare ar fi ora calculatorului
const hourMinute = new Intl.DateTimeFormat('ro-RO', { timeZone: 'Europe/Bucharest', hour: '2-digit', minute: '2-digit', hourCycle: 'h23' })
const withSeconds = new Intl.DateTimeFormat('ro-RO', { timeZone: 'Europe/Bucharest', hour: '2-digit', minute: '2-digit', second: '2-digit', hourCycle: 'h23' })

const minutesOf = (time: string) => {
  const [hours, minutes] = time.split(':').map(Number)
  return hours * 60 + minutes
}

const duration = (minutes: number) => {
  const hours = Math.floor(minutes / 60)
  return hours ? `${hours} h ${minutes % 60} min` : `${minutes} min`
}

type Tone = '' | 'accent' | 'success' | 'warning' | 'danger'
type Item = { key: string; tone: Tone; text: ReactNode; title?: string; href?: string }
type Sync = { at: Date | null; ok: boolean | null }

/** Etapa zilei: până când se primesc comenzi, până când se planifică (roșu în ultima jumătate de oră). */
function phase(status: StatusResponse, now: Date): Item {
  const minutes = minutesOf(hourMinute.format(now))
  const cutoff = minutesOf(status.cutoff)
  const end = minutesOf(status.planningEnd)
  if (minutes < cutoff) {
    const text = (<>Se primesc comenzi · <strong>{duration(cutoff - minutes)}</strong> până la {status.cutoff}</>)
    return { key: 'phase', tone: 'accent', text, title: 'Comenzile de până la ora limită intră în planul de azi.' }
  }
  if (minutes < end) {
    const text = (<>Planificare · <strong>{duration(end - minutes)}</strong> până la {status.planningEnd}</>)
    return { key: 'phase', tone: end - minutes <= 30 ? 'danger' : 'warning', text, title: 'Planul de azi trebuie confirmat până la această oră.' }
  }
  return { key: 'phase', tone: '', text: `Planificarea s-a încheiat la ${status.planningEnd}` }
}

/** Planul de azi: confirmat sau ce mai e de rezolvat (duce la Planificare). */
function plan(status: StatusResponse): Item {
  const href = '/planning'
  if (status.confirmedAt) {
    return { key: 'plan', tone: 'success', text: `Plan confirmat la ${hourMinute.format(new Date(status.confirmedAt))}`, title: 'Deschide Planificarea', href }
  }
  const open = status.unplanned
  return open > 0
    ? { key: 'plan', tone: 'danger', text: (<>Plan neconfirmat · <strong>{open}</strong> {open === 1 ? 'neplanificată' : 'neplanificate'}</>), title: 'Rezolvă comenzile neplanificate în Planificare', href }
    : { key: 'plan', tone: 'warning', text: 'Plan neconfirmat · gata de confirmat', title: 'Confirmă planul în Planificare', href }
}

/** Rutarea, doar când e o problemă: atunci kilometrii și costurile din plan sunt aproximative. */
function routing(status: StatusResponse): Item | null {
  return status.distancesEstimated
    ? {
        key: 'routing',
        tone: 'warning',
        text: 'Distanțe aproximative · rutarea nu răspunde',
        title: 'Serverul de rutare nu răspunde. Kilometrii, ocolurile și costurile din plan sunt estimate (linie dreaptă × 1,2), iar pe hartă traseele sunt linii drepte.',
      }
    : null
}

/** Legătura cu serverul: când s-a citit ultima dată starea, sau că nu se poate citi. */
function connection(sync: Sync): Item | null {
  if (sync.ok === false) {
    const last = sync.at ? ` Ultima actualizare reușită: ${hourMinute.format(sync.at)}.` : ''
    return { key: 'sync', tone: 'danger', text: 'Fără legătură cu serverul', title: `Starea zilei nu s-a putut citi.${last} Se reîncearcă singur.` }
  }
  return sync.at ? { key: 'sync', tone: '', text: `Actualizat la ${withSeconds.format(sync.at)}`, title: 'Starea zilei se citește din nou la fiecare 30 de secunde.' } : null
}

async function load(): Promise<StatusResponse> {
  const response = await getApiStatus()
  if (response.status !== 200) throw new Error('GET /api/status: răspuns neașteptat')
  return response.data
}

/**
 * Bara de status, jos, pe toată lățimea (ca în editoare): etapa zilei, planul de azi, rutarea (doar cu o
 * problemă) și legătura cu serverul; în dreapta, firma și versiunea.
 */
export function StatusBar({ app }: { app: AppResponse }) {
  const [status, setStatus] = useState<StatusResponse | null>(null)
  const [sync, setSync] = useState<Sync>({ at: null, ok: null })
  const [now, setNow] = useState(() => new Date())

  // starea se pune în stare când vine răspunsul; fără răspuns, legătura e pierdută
  const refresh = useCallback(() => {
    load().then(
      (data) => {
        setStatus(data)
        setSync({ at: new Date(), ok: true })
      },
      (error: unknown) => {
        console.error(error)
        setSync((last) => ({ at: last.at, ok: false }))
      },
    )
  }, [])

  useEffect(() => {
    refresh()
    const reading = window.setInterval(() => document.visibilityState === 'visible' && refresh(), REFRESH_MS)
    const ticking = window.setInterval(() => setNow(new Date()), TICK_MS)
    return () => {
      window.clearInterval(reading)
      window.clearInterval(ticking)
    }
  }, [refresh])

  const items: Item[] = status
    ? [phase(status, now), plan(status), routing(status), connection(sync)].filter((item) => item !== null)
    : [connection(sync) ?? { key: 'loading', tone: '', text: 'Se încarcă…' }]

  return (
    <footer className={styles.bar} aria-label="Starea aplicației">
      <div className={styles.left} aria-live="polite">
        {items.map((item) => {
          const className = item.tone ? `${styles.item} ${styles[item.tone]}` : styles.item
          const body = (
            <>
              <span className={styles.dot} aria-hidden="true" />
              <span>{item.text}</span>
            </>
          )
          return item.href ? (
            <AddressLink key={item.key} href={item.href} className={className} data-item={item.key} title={item.title}>
              {body}
            </AddressLink>
          ) : (
            <span key={item.key} className={className} data-item={item.key} title={item.title}>
              {body}
            </span>
          )
        })}
      </div>
      <div className={styles.right}>
        {app.company && <span className={styles.item}>{app.company}</span>}
        <span className={styles.item}>Logistics {app.version}</span>
      </div>
    </footer>
  )
}
