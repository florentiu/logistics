import { Link, getRouteApi } from '@tanstack/react-router'
import { useGetApiArrivalsIdSuspense } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { dayTimeOf, timeOf } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { ReceiptTable } from './receipt-table.tsx'
import { ReceiveForm } from './receive-form.tsx'

const route = getRouteApi('/_app/inbound/receive/$id')

/**
 * Recepția unei sosiri: avizul, furnizorul, programarea și orele camionului; cât se descarcă, formularul
 * recepției, altfel ce a venit din fiecare produs (și cum s-au lămurit diferențele).
 */
export function ReceivePage() {
  const { id } = route.useParams()
  const { data: arrival } = useGetApiArrivalsIdSuspense(id) // încărcată deja de rută
  const times = [arrival.arrivedAt, arrival.dockedAt, arrival.receivedAt].map((at) => (at ? timeOf(at) : '—')).join(' · ')

  return (
    <div className="receive-page">
      <title>{`Recepție ${arrival.number} · Logistics`}</title>
      <div className="page-toolbar">
        <Button asChild variant="outline" size="sm">
          <Link to="/inbound" search={{ date: arrival.date }}>
            ← Sosirile zilei
          </Link>
        </Button>
        <span className="ms-auto">
          <StatusChip title={arrival.status.title} tone={arrival.status.tone} />
        </span>
      </div>

      <section className="app-card receive-facts" aria-label="Avizul">
        <dl>
          <div>
            <dt>Aviz</dt>
            <dd className="mono fw-medium">{arrival.number}</dd>
          </div>
          <div>
            <dt>Furnizor</dt>
            <dd>
              {arrival.supplier}
              {arrival.supplierCui && <span className="receive-sub mono">CUI {arrival.supplierCui}</span>}
            </dd>
          </div>
          <div>
            <dt>Programată</dt>
            <dd>
              {dayTimeOf(arrival.expectedAt, true)}–{timeOf(arrival.slotEnd)}
            </dd>
          </div>
          <div>
            <dt>Rampa</dt>
            <dd>{arrival.dock ?? '—'}</dd>
          </div>
          <div>
            <dt>Nr. auto</dt>
            <dd className="mono">{arrival.plate ?? '—'}</dd>
          </div>
          <div>
            <dt>La poartă · la rampă · recepție</dt>
            <dd className="mono">{times}</dd>
          </div>
        </dl>
      </section>

      {!arrival.open && !arrival.receivedAt && (
        <p className="alert alert-info small">Recepția se face după ce camionul trage la rampă ({arrival.status.title} acum).</p>
      )}
      {arrival.resolved && (
        <p className="alert alert-success small">
          Diferențe lămurite la {dayTimeOf(arrival.resolved.at)}: {arrival.resolved.note}
        </p>
      )}

      {arrival.open ? <ReceiveForm key={arrival.id} arrival={arrival} /> : <ReceiptTable arrival={arrival} />}
    </div>
  )
}
