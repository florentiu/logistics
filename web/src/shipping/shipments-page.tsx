import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState, type FormEvent } from 'react'
import { usePostApiShipmentsIdGenerate, usePostApiShipmentsTrack, useGetApiShipmentsSuspense, type ShipmentEntry } from '../api/generated.ts'
import { apiAddress } from '../api/http.ts'
import { Button } from '../components/ui/button.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { count, dayTimeOf, formatNumber, rangeOf, timeOf } from '../ui/format.ts'
import { MethodBadge } from '../ui/method-badge.tsx'
import { Pager } from '../ui/pager.tsx'
import { RowMenu } from '../ui/row-menu.tsx'
import { StatusChip, StatusFilter, StatusMenu } from '../ui/statuses.tsx'
import { StepButton } from '../ui/step-button.tsx'
import { ShipmentDialog, type Dialog } from './shipment-dialogs.tsx'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'

const route = getRouteApi('/_app/shipments')

/** Cererea la transportator rămasă fără rezultat: ce și când s-a cerut, și dacă o lămurește omul. */
function Pending({ shipment }: { shipment: ShipmentEntry }) {
  const pending = shipment.pending
  if (!pending) return null
  return (
    <div className={pending.unanswered ? 'small text-danger' : 'small cell-muted'}>
      {pending.title} cerută la {timeOf(pending.at)} · {pending.unanswered ? 'fără răspuns, de lămurit' : 'se așteaptă răspunsul'}
    </div>
  )
}

/** Ce se poate face cu o expediere acum (serverul spune ce), apoi meniul ei. */
function RowActions({ shipment, open }: { shipment: ShipmentEntry; open: (dialog: Dialog) => void }) {
  const generate = usePostApiShipmentsIdGenerate()

  return (
    <div className="list-action-group d-inline-flex gap-1">
      {shipment.action === 'resolve' && (
        <Button
          type="button"
          variant="destructive"
          size="sm"
          onClick={() => open({ kind: 'resolve', shipment })}
          title="Verifică la transportator ce s-a întâmplat, apoi spune aici"
        >
          Lămurește
        </Button>
      )}
      {shipment.action === 'waiting' && (
        <Button type="button" variant="outline" size="sm" disabled>
          Se așteaptă…
        </Button>
      )}
      {shipment.action === 'generate' && (
        <StepButton
          variant="outline"
          size="sm"
          busy="Se generează…"
          title="Generează AWB-ul prin integrarea transportatorului"
          onRun={async () => `AWB ${(await generate.mutateAsync({ id: shipment.id })).shipment.awb} generat pentru ${shipment.orderNumber}.`}
        >
          Generează AWB
        </StepButton>
      )}
      {shipment.action === 'awb' && (
        <Button
          type="button"
          variant="outline"
          size="sm"
          onClick={() => open({ kind: 'awb', shipment })}
          title="Pune AWB-ul de la transportator"
        >
          AWB
        </Button>
      )}
      {shipment.action === 'label' && (
        <Button asChild variant="outline" size="sm">
          <a
            href={apiAddress(`/api/shipments/${shipment.id}/label`)}
            target="_blank"
            rel="noopener"
            title="Eticheta PDF de lipit pe colet"
          >
            Etichetă
          </a>
        </Button>
      )}
      <RowMenu
        id={String(shipment.id)}
        label={`Mai mult pentru ${shipment.orderNumber}`}
        groups={[
          ...(shipment.next.length > 0
            ? [
                {
                  title: 'Treci în',
                  items: shipment.next.map((step) => ({ label: step.label, onSelect: () => open({ kind: 'status', shipment, step }) })),
                },
              ]
            : []),
          { items: [{ label: 'Pașii expedierii', onSelect: () => open({ kind: 'events', shipment }) }] },
        ]}
      />
    </div>
  )
}

const column = createColumnHelper<ListFeatures, ShipmentEntry>()
const idOf = (shipment: ShipmentEntry) => String(shipment.id)

/** Coloanele tabelului; pe ecran îngust, clientul, localitatea și starea trec sub comandă. */
function columnsFor(open: (dialog: Dialog) => void) {
  return column.columns([
    column.accessor('orderNumber', {
      header: 'Comanda',
      cell: ({ row: { original: shipment } }) => (
        <>
          <span className="mono fw-medium">{shipment.orderNumber}</span>
          <div className="list-identity-detail d-sm-none">
            {shipment.client && <div>{shipment.client}</div>}
            {shipment.place && <div className="cell-muted">{shipment.place}</div>}
            <StatusChip title={shipment.status.title} tone={shipment.status.tone} />
          </div>
        </>
      ),
    }),
    column.accessor('client', {
      header: 'Client',
      meta: { className: 'd-none d-sm-table-cell' },
      cell: (info) => (
        <span className="cell-clip" title={info.getValue() ?? ''}>
          {info.getValue() ?? '—'}
        </span>
      ),
    }),
    column.accessor('place', {
      header: 'Localitate',
      meta: { className: 'd-none d-sm-table-cell' },
      cell: (info) => (
        <span className="cell-clip is-short" title={info.getValue() ?? ''}>
          {info.getValue() ?? '—'}
        </span>
      ),
    }),
    column.accessor('carrier', {
      header: 'Transportator',
      cell: (info) => <MethodBadge color={info.getValue().color}>{info.getValue().name}</MethodBadge>,
    }),
    column.accessor('parcels', { header: 'Colete', meta: { className: 'num' }, cell: (info) => formatNumber(info.getValue()) }),
    column.accessor('awb', {
      header: 'AWB',
      meta: { cellClassName: 'mono' },
      cell: ({ row: { original: shipment } }) =>
        shipment.awb && shipment.trackingUrl ? (
          <a href={shipment.trackingUrl} target="_blank" rel="noopener" title="Urmărește la transportator">
            {shipment.awb}
          </a>
        ) : (
          (shipment.awb ?? '—')
        ),
    }),
    column.accessor('status', {
      header: 'Stare',
      cell: ({ row: { original: shipment } }) => (
        <>
          <StatusChip title={shipment.status.title} tone={shipment.status.tone} />
          <Pending shipment={shipment} />
        </>
      ),
    }),
    column.accessor('updatedAt', {
      header: 'Actualizată',
      meta: { cellClassName: 'cell-muted' },
      cell: (info) => (
        <span className="cell-muted" title={dayTimeOf(info.getValue(), true)}>
          {dayTimeOf(info.getValue())}
        </span>
      ),
    }),
    column.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: 'list-row-actions' },
      cell: ({ row }) => <RowActions shipment={row.original} open={open} />,
    }),
  ])
}

/** „Actualizează stările”: întreabă transportatorii cu integrare unde au ajuns coletele. */
function TrackButton() {
  const track = usePostApiShipmentsTrack()

  async function run() {
    const { changed } = await track.mutateAsync()
    return changed
      ? `${count(changed, 'expediere', 'expedieri')} ${changed === 1 ? 'și-a' : 'și-au'} schimbat starea.`
      : 'Nicio stare nouă de la transportatori.'
  }

  return (
    <StepButton
      variant="outline"
      size="sm"
      className="list-tools"
      busy="Se întreabă…"
      title="Întreabă transportatorii cu integrare unde au ajuns coletele (se face și singur, la 15 minute)"
      onRun={run}
    >
      Actualizează stările
    </StepButton>
  )
}

/**
 * Expedieri: meniul stărilor (cu câte expedieri are fiecare) și lista, cu căutarea (comandă, client sau
 * AWB), transportatorul și paginile; pentru fiecare expediere, ce se poate face acum: AWB-ul, eticheta,
 * altă stare, lămurirea unei cereri la transportator, pașii ei.
 */
export function ShipmentsPage() {
  const search = route.useSearch()
  const { data: shipments } = useGetApiShipmentsSuspense(search) // încărcate deja de rută
  const navigate = route.useNavigate()
  const [dialog, setDialog] = useState<Dialog | null>(null)
  const columns = useMemo(() => columnsFor(setDialog), [])
  const chosen = shipments.statuses.find((status) => status.value === shipments.status)
  const filtered = Boolean(search.q || search.carrier)

  function filter(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const form = new FormData(event.currentTarget)
    const value = (name: string) => String(form.get(name) ?? '').trim() || undefined
    void navigate({ search: { status: value('status'), q: value('q'), carrier: value('carrier') } })
  }

  return (
    <div className="list-page list-with-status">
      <title>Expedieri · Logistics</title>
      <StatusMenu statuses={shipments.statuses} chosen={shipments.status ?? null} total={shipments.total} label="Stările expedierilor" />

      <section className="list-panel list-panel-compact app-card" aria-label="Lista expedierilor">
        <form
          key={JSON.stringify(search)}
          className="list-filters list-filters-compact"
          onSubmit={filter}
          onChange={(event) => event.target instanceof HTMLSelectElement && event.currentTarget.requestSubmit()}
          aria-label="Filtre pentru expedieri"
        >
          <div className="list-filter list-search">
            <label htmlFor="shipments-query">Căutare</label>
            <Input
              size="sm"
              type="search"
              id="shipments-query"
              name="q"
              defaultValue={search.q ?? ''}
              placeholder="Comandă, client sau AWB"
            />
          </div>
          <StatusFilter id="shipments-status" statuses={shipments.statuses} chosen={shipments.status ?? null} total={shipments.total} />
          <div className="list-filter">
            <label htmlFor="shipments-carrier">Transportator</label>
            <NativeSelect size="sm" id="shipments-carrier" name="carrier" defaultValue={search.carrier ?? ''}>
              <option value="">Toți transportatorii</option>
              {shipments.carriers.map((carrier) => (
                <option key={carrier.value} value={carrier.value}>
                  {carrier.title}
                </option>
              ))}
            </NativeSelect>
          </div>
          <div className="list-filter-actions">
            <Button type="submit" size="sm">
              Caută
            </Button>
            {filtered && (
              <Button asChild variant="outline" size="sm">
                <Link to="/shipments" search={{ status: shipments.status ?? undefined }}>
                  Resetează filtrele
                </Link>
              </Button>
            )}
          </div>
          {shipments.tracking && <TrackButton />}
        </form>

        <DataTable
          tableClassName="table table-striped table-hover align-middle app-table shipments-table list-actions-compact"
          columns={columns}
          data={shipments.shipments}
          rowId={idOf}
          label="Tabel expedieri"
          empty={
            shipments.total === 0
              ? 'Nicio expediere încă. Apar aici când confirmi planul: câte una pentru fiecare comandă trimisă printr-un transportator.'
              : 'Nicio expediere pentru filtrele alese.'
          }
        />

        <footer className="list-footer">
          <span className="small text-body-secondary">
            {rangeOf(shipments.page, shipments.perPage, shipments.found)}
            {chosen?.title ?? 'Toate expedierile'} · {formatNumber(shipments.found)}
          </span>
          <Pager page={shipments.page} lastPage={Math.max(Math.ceil(shipments.found / shipments.perPage), 1)} label="Paginile expedierilor" />
        </footer>
      </section>

      {dialog && <ShipmentDialog dialog={dialog} onClose={() => setDialog(null)} />}
    </div>
  )
}
