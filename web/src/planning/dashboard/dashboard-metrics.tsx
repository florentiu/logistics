import { useEffect, useState, type Ref } from 'react'
import { Button } from '../../components/ui/button.tsx'
import { AddressLink } from '../../shell/address-link.tsx'
import { count, formatDecimal, timeOf } from '../../ui/format.ts'
import { Icon } from '../../ui/icon.tsx'
import { dayPhase, duration, type PlanningHours } from '../day-phase.ts'
import type { PlanResponse } from '../../api/generated.ts'

function PhaseMetric({ hours }: { hours: PlanningHours }) {
  const [now, setNow] = useState(() => new Date())
  useEffect(() => {
    const timer = window.setInterval(() => setNow(new Date()), 30_000)
    return () => window.clearInterval(timer)
  }, [])

  const phase = dayPhase(hours, now)
  const title = phase.id === 'orders' ? 'Se primesc comenzi' : phase.id === 'planning' ? 'Planificare' : 'Planificarea s-a încheiat'
  return (
    <div className="kpi">
      <div className="kpi-label">{title}</div>
      <div className="kpi-value">{phase.id === 'closed' ? phase.until : duration(phase.remaining)}</div>
      {phase.id === 'orders' && <div className="kpi-note">până la {phase.until} se primesc comenzile pentru planul de azi</div>}
      {phase.id === 'planning' && <div className="kpi-note">până la {phase.until} trebuie confirmat planul</div>}
    </div>
  )
}

function Metrics({ plan }: { plan: PlanResponse }) {
  const parcels = plan.orders.reduce((sum, order) => sum + order.parcels, 0)
  const volume = plan.orders.reduce((sum, order) => sum + order.m3, 0)
  const open = plan.totals.neplanificat.count
  const confirmedAt = plan.confirmedAt ? timeOf(plan.confirmedAt) : null
  return (
    <>
      <PhaseMetric hours={plan.settings} />
      <div className="kpi">
        <div className="kpi-label">Comenzi în planul de azi</div>
        <div className="kpi-value">{formatDecimal(plan.orders.length, 0)}</div>
        <div className="kpi-note">
          {count(parcels, 'colet', 'colete')} · {formatDecimal(volume, 1)} m³
          {plan.tomorrow.length > 0 && ` · ${formatDecimal(plan.tomorrow.length, 0)} pentru mâine`}
        </div>
      </div>
      <AddressLink className={`kpi is-link ${open ? 'is-danger' : 'is-success'}`} href="/planning">
        <Icon name="chevron-right" />
        <div className="kpi-label">Comenzi fără transport</div>
        <div className="kpi-value">{formatDecimal(open, 0)}</div>
        <div className="kpi-note">{open ? 'Vezi în Planificare' : 'Toate comenzile au transport'}</div>
      </AddressLink>
      <AddressLink className={confirmedAt ? 'kpi is-link is-success' : 'kpi is-link'} href="/planning">
        <Icon name="chevron-right" />
        <div className="kpi-label">Planul de azi</div>
        <div className="kpi-value">{confirmedAt ? 'Confirmat' : 'Neconfirmat'}</div>
        <div className="kpi-note">{confirmedAt ? `la ${confirmedAt}` : `de confirmat până la ${plan.settings.planningEnd}`}</div>
      </AddressLink>
    </>
  )
}

export function DashboardMetrics({
  plan,
  failed,
  arranging,
  opening,
  arrangeButton,
  onArrange,
}: {
  plan?: PlanResponse
  failed: boolean
  arranging: boolean
  opening: boolean
  arrangeButton: Ref<HTMLButtonElement>
  onArrange?: () => void
}) {
  const busy = !plan && !failed
  return (
    <section className="dash-activity" aria-labelledby="dash-activity">
      <div className="dash-activity-head">
        <h2 className="dash-heading" id="dash-activity">
          Activitatea de azi
        </h2>
        {onArrange && (
          <Button
            ref={arrangeButton}
            type="button"
            variant="outline"
            size="sm"
            className="dash-arrange-start"
            title="Aranjarea e aceeași pentru toți utilizatorii"
            disabled={opening}
            hidden={arranging}
            onClick={onArrange}
          >
            <Icon name="layout-dashboard" /> Aranjează panoul
          </Button>
        )}
      </div>
      <p className={failed ? 'small text-body-secondary mb-0' : 'small text-body-secondary mb-0 visually-hidden'} role="status">
        {failed ? 'Planul nu s-a putut încărca.' : busy ? 'Se încarcă indicatorii…' : ''}
      </p>
      <div className="kpi-grid" aria-busy={busy || undefined}>
        {plan && <Metrics plan={plan} />}
        {busy &&
          Array.from({ length: 4 }, (_, index) => (
            <div key={index} className="kpi kpi-skeleton placeholder-glow" aria-hidden="true">
              <div className="kpi-label">
                <span className="placeholder placeholder-sm" />
              </div>
              <div className="kpi-value">
                <span className="placeholder placeholder-sm" />
              </div>
              <div className="kpi-note">
                <span className="placeholder placeholder-sm" />
              </div>
            </div>
          ))}
      </div>
    </section>
  )
}
