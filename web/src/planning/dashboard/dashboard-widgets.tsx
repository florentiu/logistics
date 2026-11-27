import type { ReactNode, Ref } from 'react'
import type { DashboardLayout, DashboardResponse, DashboardWidgetKind } from '../../api/generated.ts'
import { AddressLink } from '../../shell/address-link.tsx'
import { AttentionRows, AttentionSummary } from '../../shell/attention-list.tsx'
import { count, formatDecimal } from '../../ui/format.ts'
import { Icon } from '../../ui/icon.tsx'
import type { DashboardData, DashboardPlan } from './dashboard-data.ts'

const integer = (value: number) => formatDecimal(value, 0)
const volume = (value: number) => `${formatDecimal(value, 1)} m³`
const desktop = 'num d-none d-sm-table-cell'

function transportMethods(settings: DashboardPlan['settings']) {
  return [
    { id: 'flota', title: 'Flota proprie', short: 'Flotă', lane: 'flota' },
    ...settings.carriers.map(({ id, name, color }) => ({ id, title: name, short: name, lane: `carrier-${color}` })),
    { id: 'neplanificat', title: 'Neplanificate', short: 'Nepl.', lane: 'neplanificat' },
  ]
}

function Methods({ plan }: { plan: DashboardPlan }) {
  return (
    <table className="table app-table">
      <thead>
        <tr>
          <th scope="col">Metodă</th>
          <th scope="col" className="num">
            Comenzi
          </th>
          <th scope="col" className={desktop}>
            Colete
          </th>
          <th scope="col" className={desktop}>
            Volum
          </th>
          <th scope="col" className="num">
            Cost estimat
          </th>
        </tr>
      </thead>
      <tbody>
        {transportMethods(plan.settings).map(({ id, title, lane }) => {
          const totals = plan.totals[id]
          return (
            <tr key={id}>
              <td>
                <span className="d-inline-flex align-items-center gap-2">
                  <span className={`method-dot lane-${lane}`} /> {title}
                </span>
                <span className="dash-table-detail d-sm-none">
                  {count(totals.parcels, 'colet', 'colete')} · {volume(totals.m3)}
                </span>
              </td>
              <td className="num">{integer(totals.count)}</td>
              <td className={desktop}>{integer(totals.parcels)}</td>
              <td className={desktop}>{volume(totals.m3)}</td>
              <td className="num dash-cost">{id === 'neplanificat' ? '—' : `~${integer(totals.cost)} lei`}</td>
            </tr>
          )
        })}
      </tbody>
    </table>
  )
}

function Fleet({ vehicles }: { vehicles: DashboardPlan['vehicles'] }) {
  if (!vehicles.length) return <p className="dash-empty">Flota nu are vehicule.</p>
  return vehicles.map((vehicle) => {
    const ratio = vehicle.capacityM3 ? vehicle.m3 / vehicle.capacityM3 : 0
    const percent = Math.max(0, Math.min(100, ratio * 100))
    const tone = ratio > 1 ? ' bg-danger' : ratio >= 0.9 ? ' bg-warning' : ''
    return (
      <div className="fleet-row" key={vehicle.id}>
        <AddressLink href={`/trips?v=${encodeURIComponent(vehicle.id)}`} className="fw-semibold">
          {vehicle.plate}
        </AddressLink>
        <div
          className="progress"
          role="progressbar"
          aria-label={`Volum ${vehicle.plate}`}
          aria-valuenow={Math.round(percent)}
          aria-valuemin={0}
          aria-valuemax={100}
        >
          <div className={`progress-bar${tone}`} style={{ width: `${percent}%` }} />
        </div>
        <span className="fleet-metrics text-body-secondary">
          {integer(ratio * 100)}% volum · {count(vehicle.orders.length, 'oprire', 'opriri')} · {integer(vehicle.km)} km
        </span>
      </div>
    )
  })
}

function Zones({ plan }: { plan: DashboardPlan }) {
  const methods = transportMethods(plan.settings)
  return (
    <table className="table app-table">
      <thead>
        <tr>
          <th scope="col">Zonă</th>
          <th scope="col" className="num">
            Total
          </th>
          {methods.map(({ id, title, short, lane }) => (
            <th key={id} scope="col" className={desktop} title={title}>
              <span className="d-inline-flex align-items-center gap-1">
                <span className={`method-dot lane-${lane}`} /> {short}
              </span>
            </th>
          ))}
        </tr>
      </thead>
      <tbody>
        {plan.byZone.map((zone) => (
          <tr key={zone.id}>
            <td>
              {zone.name}
              {zone.total > 0 && (
                <div className="dash-zone-methods d-sm-none">
                  {methods
                    .filter(({ id }) => zone[id])
                    .map(({ id, title, lane }) => (
                      <span key={id}>
                        <span className={`method-dot lane-${lane}`} /> {title} <strong>{integer(Number(zone[id]))}</strong>
                      </span>
                    ))}
                </div>
              )}
            </td>
            <td className="num fw-semibold">{zone.total ? integer(zone.total) : '—'}</td>
            {methods.map(({ id }) => (
              <td key={id} className={zone[id] ? desktop : `${desktop} cell-muted`}>
                {zone[id] ? integer(Number(zone[id])) : '—'}
              </td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  )
}

function TableSkeleton({ methods }: { methods: boolean }) {
  const columns = ['', 'num', methods ? 'num' : desktop, desktop, desktop]
  return (
    <table className="table app-table dash-skeleton dash-table-skeleton placeholder-glow" aria-hidden="true">
      <thead>
        <tr>
          {columns.map((column, index) => (
            <th key={index} className={column}>
              <span className="placeholder placeholder-sm" />
            </th>
          ))}
        </tr>
      </thead>
      <tbody>
        {Array.from({ length: methods ? 4 : 6 }, (_, row) => (
          <tr key={row}>
            {columns.map((column, index) => (
              <td key={index} className={column}>
                <span className="placeholder placeholder-sm" />
              </td>
            ))}
          </tr>
        ))}
      </tbody>
    </table>
  )
}

function RowSkeleton({ attention }: { attention: boolean }) {
  return (
    <div className="dash-skeleton placeholder-glow" aria-hidden="true">
      {Array.from({ length: 3 }, (_, row) =>
        attention ? (
          <div key={row} className="attention-item">
            <span className="placeholder placeholder-sm w-75" />
            <div className="attention-text">
              <span className="placeholder placeholder-sm w-75" />
              <span className="placeholder placeholder-sm w-50" />
            </div>
          </div>
        ) : (
          <div key={row} className="fleet-row">
            <span className="placeholder placeholder-sm w-50" />
            <span className="progress placeholder" />
            <span className="fleet-metrics placeholder placeholder-sm" />
          </div>
        ),
      )}
    </div>
  )
}

function WidgetCard({ kind, data, action }: { kind: DashboardWidgetKind; data: DashboardData; action?: ReactNode }) {
  if (kind.id === 'attention') {
    const busy = !data.attention && !data.attentionFailed
    return (
      <section className="app-card dash-card attention-panel" aria-labelledby="attention-title">
        <header className="app-card-head">
          <h2 id="attention-title">De rezolvat</h2>
          <span className="caps ms-auto">{data.attention && <AttentionSummary counts={data.attention.counts} />}</span>
          {action}
        </header>
        <div className="dash-card-body dash-attention-list" role="region" aria-label="Operațiuni care cer atenție" aria-busy={busy || undefined} tabIndex={0}>
          {data.attention ? (
            <AttentionRows items={data.attention.items} />
          ) : busy ? (
            <RowSkeleton attention />
          ) : (
            <p className="attention-empty" role="status">
              Lista nu s-a putut încărca.
            </p>
          )}
        </div>
      </section>
    )
  }
  const fleet = kind.id === 'fleet'
  const methods = kind.id === 'methods'
  const busy = !data.plan && !data.planFailed
  const titleId = `dash-${kind.id}-title`
  return (
    <section className="app-card dash-card" aria-labelledby={titleId}>
      <header className="app-card-head">
        <h2 id={titleId}>{kind.title}</h2>
        {action}
      </header>
      <div
        className={fleet ? 'dash-card-body app-card-body' : 'dash-card-body table-scroll'}
        role={fleet ? undefined : 'region'}
        aria-label={fleet ? undefined : methods ? 'Tabel metode de transport' : 'Tabel zone'}
        aria-busy={busy || undefined}
        tabIndex={fleet ? undefined : 0}
      >
        {data.plan ? (
          fleet ? (
            <Fleet vehicles={data.plan.vehicles} />
          ) : methods ? (
            <Methods plan={data.plan} />
          ) : (
            <Zones plan={data.plan} />
          )
        ) : busy ? (
          fleet ? (
            <RowSkeleton attention={false} />
          ) : (
            <TableSkeleton methods={methods} />
          )
        ) : (
          <p className="dash-empty">Planul nu s-a putut încărca.</p>
        )}
      </div>
    </section>
  )
}

type Editor = {
  ref: Ref<HTMLDivElement>
  visible: ReadonlySet<string>
  saving: boolean
  onHide: (id: string) => void
}

export function DashboardWidgets({
  configuration,
  layout,
  data,
  editor,
}: {
  configuration: DashboardResponse
  layout: DashboardLayout
  data: DashboardData
  editor?: Editor
}) {
  const placements = new Map([...layout.widgets].sort((a, b) => a.y - b.y || a.x - b.x).map((widget) => [widget.id, widget]))
  const kinds = new Map(configuration.kinds.map((kind) => [kind.id, kind]))
  const defaults = new Map(configuration.default.widgets.map((widget) => [widget.id, widget]))
  const ids = [...placements.keys(), ...configuration.kinds.filter(({ id }) => !placements.has(id)).map(({ id }) => id)]

  return (
    <div className={editor ? 'dash-widgets grid-stack is-arranging' : 'dash-widgets'} ref={editor?.ref}>
      {ids.map((id) => {
        const kind = kinds.get(id)!
        const place = placements.get(id)
        const size = place ?? defaults.get(id)!
        const visible = editor?.visible.has(id) ?? Boolean(place)
        return (
          <div
            key={id}
            className={visible ? 'dash-widget grid-stack-item' : 'dash-widget'}
            hidden={!visible}
            data-widget={id}
            gs-id={id}
            gs-x={place?.x}
            gs-y={place?.y}
            gs-w={size.w}
            gs-h={size.h}
            gs-min-w={kind.minW}
            gs-min-h={kind.minH}
            style={place && !editor ? { gridArea: `${place.y + 1} / ${place.x + 1} / span ${place.h} / span ${place.w}` } : undefined}
          >
            <div className="grid-stack-item-content">
              <WidgetCard
                kind={kind}
                data={data}
                action={
                  editor && (
                    <button
                      type="button"
                      className="btn btn-sm btn-outline-secondary dash-widget-hide"
                      aria-label={`Ascunde ${kind.title}`}
                      disabled={editor.saving}
                      onClick={() => editor.onHide(id)}
                    >
                      <Icon name="x" /> Ascunde
                    </button>
                  )
                }
              />
            </div>
          </div>
        )
      })}
    </div>
  )
}
