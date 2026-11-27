import { Link, getRouteApi } from '@tanstack/react-router'
import type { CSSProperties, FormEvent } from 'react'
import { useGetApiArrivalsDocksSuspense, type DockSlotEntry } from '../api/generated.ts'
import { DateField } from '../ui/date-field.tsx'
import { count, timeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { StatusChip } from '../ui/statuses.tsx'
import styles from './docks-page.module.css'

const route = getRouteApi('/_app/inbound/docks')

const REFRESH_MS = 60_000 // „acum”, rampele libere și stările se citesc din nou
const HOUR_MS = 3_600_000

/** Legenda culorilor programărilor, în ordinea drumului unei sosiri. */
const legend = [
  ['scheduled', 'Programată'],
  ['late', 'Întârzie'],
  ['at_gate', 'La poartă'],
  ['unloading', 'În descărcare'],
  ['done', 'Recepționată / plecată'],
] as const

/** O programare pe rampa ei: unde e pe fereastră (serverul o așează) și, la clic, sosirea în listă. */
function Slot({ slot, date }: { slot: DockSlotEntry; date: string }) {
  const interval = `${timeOf(slot.expectedAt)}–${timeOf(slot.slotEnd)}`
  const description = `${slot.number} · ${slot.supplier} · ${interval} · ${slot.title}`
  const place = { '--slot-left': `${slot.left}%`, '--slot-width': `${slot.width}%`, '--track': slot.track } as CSSProperties
  return (
    <Link to="/inbound" search={{ date, q: slot.number }} className={`${styles.slot} ${styles[slot.state] ?? ''}`} style={place} title={description} aria-label={description}>
      <span className={styles.heading}>
        <strong className={list.code}>{slot.number}</strong>
        <span className={styles.state}>{slot.title}</span>
      </span>
      <span className={`${styles.time} ${list.code}`}>{interval}</span>
      <span className={styles.supplier}>{slot.supplier}</span>
    </Link>
  )
}

/**
 * Rampe: o linie pe fiecare rampă, cu programările zilei pe ore (cele care se suprapun, pe rânduri
 * separate); azi, și ce se descarcă acum, rampele libere și linia „acum”. Pe ecran îngust, programările
 * sunt listate pe rampă.
 */
export function DocksPage() {
  const search = route.useSearch()
  const { data: docks } = useGetApiArrivalsDocksSuspense(search, { query: { refetchInterval: REFRESH_MS } }) // încărcate deja de rută
  const navigate = route.useNavigate()
  const today = docks.free !== null
  const arrivals = docks.arrivals === 1 ? 'O sosire' : count(docks.arrivals, 'sosire', 'sosiri')
  const free = docks.free === 1 ? 'O rampă liberă acum' : count(docks.free ?? 0, 'rampă liberă acum', 'rampe libere acum')
  const hours = Array.from({ length: docks.hours }, (_, hour) => ({ hour, at: new Date(new Date(docks.start).getTime() + hour * HOUR_MS).toISOString() }))

  function choose(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const date = String(new FormData(event.currentTarget).get('date') ?? '') || undefined
    void navigate({ search: { date } })
  }

  return (
    <section className={list.panel} aria-label="Rampele">
      <title>Rampe · Logistics</title>
      <form key={docks.date} className={`${list.filters} ${styles.toolbar}`} onSubmit={choose} onChange={(event) => event.currentTarget.requestSubmit()} aria-label="Alege ziua">
        <div className={list.filter}>
          <label htmlFor="docks-date">Ziua</label>
          <DateField id="docks-date" name="date" value={docks.date} />
        </div>
        <div className={styles.summary}>
          {today && <strong>{free}</strong>}
          <span>
            {arrivals} · {timeOf(docks.start)}–{timeOf(docks.end)}
          </span>
        </div>
      </form>
      {docks.arrivals > 0 && (
        <div className={styles.legend}>
          {legend.map(([state, title]) => (
            <span key={state} className={`${styles.key} ${styles[state] ?? ''}`}>
              {title}
            </span>
          ))}
        </div>
      )}
      <div className={`${list.table} ${styles.scroll}`} role="region" aria-label="Programul rampelor" tabIndex={0}>
        <div className={styles.board} style={{ '--hours': docks.hours } as CSSProperties}>
          <div className={`${styles.row} ${styles.hours}`} aria-hidden="true">
            <div className={styles.name}>Rampă</div>
            <div className={styles.lane}>
              {hours.map(({ hour, at }) => (
                <span key={hour} className={styles.hour} style={{ left: `${(hour / docks.hours) * 100}%` }}>
                  {timeOf(at)}
                </span>
              ))}
              {docks.now && docks.nowLeft !== null && (
                <span className={`${styles.now} ${styles.nowLabel}`} style={{ left: `${docks.nowLeft}%` }}>
                  <span>{timeOf(docks.now)}</span>
                </span>
              )}
            </div>
          </div>
          {docks.lanes.map((lane) => (
            <section key={lane.number} className={styles.row} aria-labelledby={`dock-heading-${lane.number}`}>
              <header className={styles.name}>
                <h2 id={`dock-heading-${lane.number}`}>{lane.number === 0 ? 'Fără rampă' : `Rampa ${lane.number}`}</h2>
                {lane.active ? (
                  <>
                    <StatusChip title="În descărcare" tone="accent" />
                    <Link
                      to="/inbound/receive/$id"
                      params={{ id: lane.active.id }}
                      className={`${list.code} ${styles.active}`}
                      title={lane.active.number}
                      aria-label={`Recepție ${lane.active.number}`}
                    >
                      {lane.active.number}
                    </Link>
                  </>
                ) : (
                  today && lane.number > 0 && <StatusChip title="Liberă acum" tone="success" />
                )}
              </header>
              <div className={styles.lane} style={{ '--tracks': lane.tracks } as CSSProperties}>
                {lane.slots.map((slot) => (
                  <Slot key={slot.id} slot={slot} date={docks.date} />
                ))}
                {lane.slots.length === 0 && <p className={styles.empty}>Nicio programare.</p>}
                {docks.nowLeft !== null && <span className={styles.now} style={{ left: `${docks.nowLeft}%` }} aria-hidden="true" />}
              </div>
            </section>
          ))}
        </div>
      </div>
    </section>
  )
}
