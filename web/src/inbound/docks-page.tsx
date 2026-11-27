import { Link, getRouteApi } from '@tanstack/react-router'
import type { CSSProperties, FormEvent } from 'react'
import { useGetApiArrivalsDocksSuspense, type DockSlotEntry } from '../api/generated.ts'
import { DateField } from '../ui/date-field.tsx'
import { count, timeOf } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'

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
    <Link to="/inbound" search={{ date, q: slot.number }} className={`dock-slot is-${slot.state}`} style={place} title={description} aria-label={description}>
      <span className="dock-slot-heading">
        <strong className="mono">{slot.number}</strong>
        <span className="dock-slot-state">{slot.title}</span>
      </span>
      <span className="dock-slot-time mono">{interval}</span>
      <span className="dock-slot-supplier">{slot.supplier}</span>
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
    <section className="docks-page" aria-label="Rampele">
      <title>Rampe · Logistics</title>
      <div className="app-card">
        <form key={docks.date} className="list-filters dock-toolbar" onSubmit={choose} aria-label="Alege ziua">
          <div className="list-filter">
            <label id="docks-date-label" htmlFor="docks-date">Ziua</label>
            <DateField id="docks-date" name="date" value={docks.date} />
          </div>
          <div className="list-tools dock-summary">
            {today && <strong className="fw-medium">{free}</strong>}
            <span className="small text-body-secondary">
              {arrivals} · {timeOf(docks.start)}–{timeOf(docks.end)}
            </span>
          </div>
        </form>
        {docks.arrivals > 0 && (
          <div className="dock-legend d-none d-md-flex">
            {legend.map(([state, title]) => (
              <span key={state} className={`dock-key is-${state}`}>
                {title}
              </span>
            ))}
          </div>
        )}
        <div className="list-table dock-scroll" role="region" aria-label="Programul rampelor" tabIndex={0}>
          <div className="dock-board" style={{ '--hours': docks.hours } as CSSProperties}>
            <div className="dock-row dock-hours" aria-hidden="true">
              <div className="dock-name">Rampă</div>
              <div className="dock-lane">
                {hours.map(({ hour, at }) => (
                  <span key={hour} className="dock-hour" style={{ left: `${(hour / docks.hours) * 100}%` }}>
                    {timeOf(at)}
                  </span>
                ))}
                {docks.now && docks.nowLeft !== null && (
                  <span className="dock-now dock-now-label" style={{ left: `${docks.nowLeft}%` }}>
                    <span>{timeOf(docks.now)}</span>
                  </span>
                )}
              </div>
            </div>
            {docks.lanes.map((lane) => (
              <section key={lane.number} className="dock-row" aria-labelledby={`dock-heading-${lane.number}`}>
                <header className="dock-name">
                  <h2 id={`dock-heading-${lane.number}`}>{lane.number === 0 ? 'Fără rampă' : `Rampa ${lane.number}`}</h2>
                  {lane.active ? (
                    <>
                      <StatusChip title="În descărcare" tone="accent" />
                      <Link
                        to="/inbound/receive/$id"
                        params={{ id: lane.active.id }}
                        className="mono dock-active"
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
                <div className="dock-lane" style={{ '--tracks': lane.tracks } as CSSProperties}>
                  {lane.slots.map((slot) => (
                    <Slot key={slot.id} slot={slot} date={docks.date} />
                  ))}
                  {lane.slots.length === 0 && <p className="dock-empty">Nicio programare.</p>}
                  {docks.nowLeft !== null && <span className="dock-now" style={{ left: `${docks.nowLeft}%` }} aria-hidden="true" />}
                </div>
              </section>
            ))}
          </div>
        </div>
      </div>
    </section>
  )
}
