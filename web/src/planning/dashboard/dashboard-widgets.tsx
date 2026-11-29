import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, type ReactNode, type Ref } from 'react'
import type { DashboardLayout, DashboardResponse, DashboardWidgetKind, PlanResponse } from '../../api/generated.ts'
import { Button } from '../../components/ui/button.tsx'
import { AddressLink } from '../../shell/address-link.tsx'
import { AttentionRows, AttentionSummary } from '../../shell/attention-list.tsx'
import { DataTable, type ListFeatures } from '../../ui/data-table.tsx'
import { count, formatDecimal } from '../../ui/format.ts'
import { Icon } from '../../ui/icon.tsx'
import type { DashboardData } from './dashboard-data.ts'

const integer = (value: number) => formatDecimal(value, 0)
const volume = (value: number) => `${formatDecimal(value, 1)} m³`
const desktop = 'num d-none d-sm-table-cell'
const idOf = (row: { id: string }) => row.id

function transportMethods(settings: PlanResponse['settings']) {
  return [
    { id: 'flota', title: 'Flota proprie', short: 'Flotă', lane: 'flota' },
    ...settings.carriers.map(({ id, name, color }) => ({ id, title: name, short: name, lane: `carrier-${color}` })),
    { id: 'neplanificat', title: 'Neplanificate', short: 'Nepl.', lane: 'neplanificat' },
  ]
}

type TransportMethod = ReturnType<typeof transportMethods>[number]
type MethodRow = TransportMethod & PlanResponse['totals'][string]
type Zone = PlanResponse['byZone'][number]

const methodColumn = createColumnHelper<ListFeatures, MethodRow>()
const zoneColumn = createColumnHelper<ListFeatures, Zone>()

const methodColumns = methodColumn.columns([
  methodColumn.accessor('title', {
    header: 'Metodă',
    cell: ({ row: { original: method } }) => (
      <>
        <span className="d-inline-flex align-items-center gap-2">
          <span className={`method-dot lane-${method.lane}`} /> {method.title}
        </span>
        <span className="dash-table-detail d-sm-none">
          {count(method.parcels, 'colet', 'colete')} · {volume(method.m3)}
        </span>
      </>
    ),
  }),
  methodColumn.accessor('count', { header: 'Comenzi', meta: { className: 'num' }, cell: (info) => integer(info.getValue()) }),
  methodColumn.accessor('parcels', { header: 'Colete', meta: { className: desktop }, cell: (info) => integer(info.getValue()) }),
  methodColumn.accessor('m3', { header: 'Volum', meta: { className: desktop }, cell: (info) => volume(info.getValue()) }),
  methodColumn.accessor('cost', {
    header: 'Cost estimat',
    meta: { className: 'num', cellClassName: 'num dash-cost' },
    cell: ({ row: { original: method } }) => (method.id === 'neplanificat' ? '—' : `~${integer(method.cost)} lei`),
  }),
])

// câte comenzi are zona pe o metodă; lipsa cheii înseamnă niciuna
const ordersIn = (zone: Zone, method: string) => zone.lanes[method] ?? 0

/** Coloanele zonelor: numele, totalul, apoi câte una pe metodă, deci pe fiecare transportator din setări. */
function zoneColumns(methods: TransportMethod[]) {
  return zoneColumn.columns([
    zoneColumn.accessor('name', {
      header: 'Zonă',
      cell: ({ row: { original: zone } }) => (
        <>
          {zone.name}
          {zone.total > 0 && (
            <div className="dash-zone-methods d-sm-none">
              {methods
                .filter(({ id }) => ordersIn(zone, id))
                .map(({ id, title, lane }) => (
                  <span key={id}>
                    <span className={`method-dot lane-${lane}`} /> {title} <strong>{integer(ordersIn(zone, id))}</strong>
                  </span>
                ))}
            </div>
          )}
        </>
      ),
    }),
    zoneColumn.accessor('total', {
      header: 'Total',
      meta: { className: 'num', cellClassName: 'num fw-semibold' },
      cell: (info) => (info.getValue() ? integer(info.getValue()) : '—'),
    }),
    ...methods.map(({ id, title, short, lane }) =>
      zoneColumn.accessor((zone) => ordersIn(zone, id), {
        id,
        header: () => (
          <span className="d-inline-flex align-items-center gap-1" title={title}>
            <span className={`method-dot lane-${lane}`} /> {short}
          </span>
        ),
        meta: { className: desktop, cellClassName: (zone) => (ordersIn(zone, id) ? desktop : `${desktop} cell-muted`) },
        cell: (info) => (info.getValue() ? integer(info.getValue()) : '—'),
      }),
    ),
  ])
}

// Tabelele sunt chiar corpul cardului: își au singure derularea și numele pentru cititoarele de ecran.
function Methods({ plan, label }: { plan: PlanResponse; label: string }) {
  const rows = transportMethods(plan.settings).map((method) => ({ ...method, ...plan.totals[method.id] }))
  return (
    <DataTable regionClassName="dash-card-body" tableClassName="table app-table" columns={methodColumns} data={rows} rowId={idOf} label={label} empty="" />
  )
}

function Fleet({ vehicles }: { vehicles: PlanResponse['vehicles'] }) {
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

function Zones({ plan, label }: { plan: PlanResponse; label: string }) {
  const columns = useMemo(() => zoneColumns(transportMethods(plan.settings)), [plan.settings])
  return (
    <DataTable regionClassName="dash-card-body" tableClassName="table app-table" columns={columns} data={plan.byZone} rowId={idOf} label={label} empty="" />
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
  const label = methods ? 'Tabel metode de transport' : 'Tabel zone'
  const failed = <p className="dash-empty">Planul nu s-a putut încărca.</p>
  return (
    <section className="app-card dash-card" aria-labelledby={titleId}>
      <header className="app-card-head">
        <h2 id={titleId}>{kind.title}</h2>
        {action}
      </header>
      {fleet ? (
        <div className="dash-card-body app-card-body" aria-busy={busy || undefined}>
          {data.plan ? <Fleet vehicles={data.plan.vehicles} /> : busy ? <RowSkeleton attention={false} /> : failed}
        </div>
      ) : data.plan ? (
        methods ? (
          <Methods plan={data.plan} label={label} />
        ) : (
          <Zones plan={data.plan} label={label} />
        )
      ) : (
        <div className="dash-card-body" role="region" aria-label={label} aria-busy={busy || undefined} tabIndex={0}>
          {busy ? <TableSkeleton methods={methods} /> : failed}
        </div>
      )}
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
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      className="dash-widget-hide"
                      aria-label={`Ascunde ${kind.title}`}
                      disabled={editor.saving}
                      onClick={() => editor.onHide(id)}
                    >
                      <Icon name="x" /> Ascunde
                    </Button>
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
