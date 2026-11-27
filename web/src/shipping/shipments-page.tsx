import { Link, getRouteApi } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { IconDots } from '@tabler/icons-react'
import { useMemo, useState, type FormEvent } from 'react'
import {
  usePostApiShipmentsIdGenerate,
  usePostApiShipmentsTrack,
  useGetApiShipmentsSuspense,
  type ShipmentEntry,
  type ShipmentState,
} from '../api/generated.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { count, dayTimeOf, formatNumber, rangeOf, timeOf } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { MethodBadge } from '../ui/method-badge.tsx'
import { Pager } from '../ui/pager.tsx'
import { toast } from '../ui/toast.ts'
import { ShipmentDialog, type Dialog } from './shipment-dialogs.tsx'
import styles from './shipments-page.module.css'

const route = getRouteApi('/shipments')

const messageOf = (error: unknown) => (error instanceof Error ? error.message : String(error))

/** Starea unei expedieri: punctul în culoarea ei și numele. */
function StatusChip({ status }: { status: Pick<ShipmentState, 'title' | 'tone'> }) {
  return (
    <span className={`${styles.chip} ${styles[status.tone] ?? ''}`}>
      <span className={styles.dot} aria-hidden="true" />
      {status.title}
    </span>
  )
}

/** Cererea la transportator rămasă fără rezultat: ce și când s-a cerut, și dacă o lămurește omul. */
function Pending({ shipment }: { shipment: ShipmentEntry }) {
  const pending = shipment.pending
  if (!pending) return null
  return (
    <span className={pending.unanswered ? styles.unanswered : list.meta}>
      {pending.title} cerută la {timeOf(pending.at)} · {pending.unanswered ? 'fără răspuns, de lămurit' : 'se așteaptă răspunsul'}
    </span>
  )
}

/** Meniul „…” al unui rând, lângă butonul lui: stările în care poate trece și pașii expedierii. */
function RowMenu({ shipment, open }: { shipment: ShipmentEntry; open: (dialog: Dialog) => void }) {
  const menu = `shipment-menu-${shipment.id}`
  const anchor = `--shipment-${shipment.id}`
  return (
    <>
      <button
        type="button"
        popoverTarget={menu}
        className={`${list.secondary} ${styles.more}`}
        style={{ anchorName: anchor }}
        aria-label={`Mai mult pentru ${shipment.orderNumber}`}
        title="Mai mult"
      >
        <IconDots size={16} aria-hidden="true" />
      </button>
      <div id={menu} popover="auto" className={styles.menu} style={{ positionAnchor: anchor }}>
        {shipment.next.length > 0 && (
          <>
            <div className={styles.menuTitle}>Treci în</div>
            {shipment.next.map((step) => (
              <button
                key={step.value}
                type="button"
                className={styles.menuItem}
                popoverTarget={menu}
                popoverTargetAction="hide"
                onClick={() => open({ kind: 'status', shipment, step })}
              >
                {step.label}
              </button>
            ))}
            <hr className={styles.menuLine} />
          </>
        )}
        <button type="button" className={styles.menuItem} popoverTarget={menu} popoverTargetAction="hide" onClick={() => open({ kind: 'events', shipment })}>
          Pașii expedierii
        </button>
      </div>
    </>
  )
}

/** Ce se poate face cu o expediere acum (serverul spune ce), apoi meniul ei. */
function RowActions({ shipment, open }: { shipment: ShipmentEntry; open: (dialog: Dialog) => void }) {
  const generate = usePostApiShipmentsIdGenerate()

  async function generateAwb() {
    try {
      const done = await generate.mutateAsync({ id: shipment.id })
      toast(`AWB ${done.shipment.awb} generat pentru ${shipment.orderNumber}.`)
    } catch (error) {
      toast(messageOf(error), 'danger')
    }
  }

  return (
    <div className={styles.actions}>
      {shipment.action === 'resolve' && (
        <button type="button" className={`${list.secondary} ${styles.resolve}`} onClick={() => open({ kind: 'resolve', shipment })} title="Verifică la transportator ce s-a întâmplat, apoi spune aici">
          Lămurește
        </button>
      )}
      {shipment.action === 'waiting' && (
        <button type="button" className={list.secondary} disabled>
          Se așteaptă…
        </button>
      )}
      {shipment.action === 'generate' && (
        <button type="button" className={list.secondary} disabled={generate.isPending} onClick={generateAwb} title="Generează AWB-ul prin integrarea transportatorului">
          {generate.isPending ? 'Se generează…' : 'Generează AWB'}
        </button>
      )}
      {shipment.action === 'awb' && (
        <button type="button" className={list.secondary} onClick={() => open({ kind: 'awb', shipment })} title="Pune AWB-ul de la transportator">
          AWB
        </button>
      )}
      {shipment.action === 'label' && (
        <a className={list.secondary} href={`/api/shipments/${shipment.id}/label`} target="_blank" rel="noopener" title="Eticheta PDF de lipit pe colet">
          Etichetă
        </a>
      )}
      <RowMenu shipment={shipment} open={open} />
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
      meta: { className: styles.order },
      cell: ({ row: { original: shipment } }) => (
        <>
          <span className={`${list.code} ${list.strong}`}>{shipment.orderNumber}</span>
          <span className={styles.narrow}>
            {shipment.client && <span className={list.meta}>{shipment.client}</span>}
            {shipment.place && <span className={list.meta}>{shipment.place}</span>}
            <StatusChip status={shipment.status} />
          </span>
        </>
      ),
    }),
    column.accessor('client', {
      header: 'Client',
      meta: { className: styles.wide },
      cell: (info) => (
        <span className={styles.clip} title={info.getValue() ?? ''}>
          {info.getValue() ?? '—'}
        </span>
      ),
    }),
    column.accessor('place', {
      header: 'Localitate',
      meta: { className: styles.wide },
      cell: (info) => (
        <span className={styles.clip} title={info.getValue() ?? ''}>
          {info.getValue() ?? '—'}
        </span>
      ),
    }),
    column.accessor('carrier', {
      header: 'Transportator',
      meta: { className: styles.carrier },
      cell: (info) => <MethodBadge color={info.getValue().color}>{info.getValue().name}</MethodBadge>,
    }),
    column.accessor('parcels', { header: 'Colete', meta: { className: `${list.num} ${styles.parcels}` }, cell: (info) => formatNumber(info.getValue()) }),
    column.accessor('awb', {
      header: 'AWB',
      meta: { className: styles.awb },
      cell: ({ row: { original: shipment } }) =>
        shipment.awb && shipment.trackingUrl ? (
          <a className={list.code} href={shipment.trackingUrl} target="_blank" rel="noopener" title="Urmărește la transportator">
            {shipment.awb}
          </a>
        ) : (
          <span className={list.code}>{shipment.awb ?? '—'}</span>
        ),
    }),
    column.accessor('status', {
      header: 'Stare',
      meta: { className: styles.status },
      cell: ({ row: { original: shipment } }) => (
        <>
          <StatusChip status={shipment.status} />
          <Pending shipment={shipment} />
        </>
      ),
    }),
    column.accessor('updatedAt', {
      header: 'Actualizată',
      meta: { className: styles.updated },
      cell: (info) => (
        <span className={styles.muted} title={dayTimeOf(info.getValue(), true)}>
          {dayTimeOf(info.getValue())}
        </span>
      ),
    }),
    column.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: styles.actionsColumn },
      cell: ({ row }) => <RowActions shipment={row.original} open={open} />,
    }),
  ])
}

/** „Actualizează stările”: întreabă transportatorii cu integrare unde au ajuns coletele. */
function TrackButton() {
  const track = usePostApiShipmentsTrack()

  async function run() {
    try {
      const { changed } = await track.mutateAsync()
      toast(changed ? `${count(changed, 'expediere', 'expedieri')} ${changed === 1 ? 'și-a' : 'și-au'} schimbat starea.` : 'Nicio stare nouă de la transportatori.')
    } catch (error) {
      toast(messageOf(error), 'danger')
    }
  }

  return (
    <button
      type="button"
      className={`${list.secondary} ${styles.track}`}
      disabled={track.isPending}
      onClick={run}
      title="Întreabă transportatorii cu integrare unde au ajuns coletele (se face și singur, la 15 minute)"
    >
      {track.isPending ? 'Se întreabă…' : 'Actualizează stările'}
    </button>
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
    <div className={styles.layout}>
      <title>Expedieri · Logistics</title>
      <nav className={`${list.panel} ${styles.statuses}`} aria-label="Stările expedierilor">
        <Link
          to="/shipments"
          search={{ q: search.q, carrier: search.carrier }}
          className={styles.statusLink}
          aria-current={shipments.status ? undefined : 'page'}
        >
          <span>Toate</span>
          <span className={styles.count}>{formatNumber(shipments.total)}</span>
        </Link>
        {shipments.statuses.map((status) => (
          <Link
            key={status.value}
            to="/shipments"
            search={{ status: status.value, q: search.q, carrier: search.carrier }}
            className={`${styles.statusLink} ${styles[status.tone] ?? ''} ${status.count === 0 ? styles.none : ''}`}
            aria-current={status.value === shipments.status ? 'page' : undefined}
          >
            <span className={styles.dot} aria-hidden="true" />
            <span>{status.title}</span>
            <span className={styles.count}>{formatNumber(status.count)}</span>
          </Link>
        ))}
      </nav>

      <section className={list.panel} aria-label="Lista expedierilor">
        <form
          key={JSON.stringify(search)}
          className={list.filters}
          onSubmit={filter}
          onChange={(event) => event.target instanceof HTMLSelectElement && event.currentTarget.requestSubmit()}
          aria-label="Filtre pentru expedieri"
        >
          <div className={`${list.filter} ${list.search}`}>
            <label htmlFor="shipments-query">Căutare</label>
            <input type="search" id="shipments-query" name="q" defaultValue={search.q ?? ''} placeholder="Comandă, client sau AWB" />
          </div>
          <div className={styles.narrowFilter}>
            <div className={list.filter}>
              <label htmlFor="shipments-status">Stare</label>
              <select id="shipments-status" name="status" defaultValue={shipments.status ?? ''}>
                <option value="">Toate · {formatNumber(shipments.total)}</option>
                {shipments.statuses.map((status) => (
                  <option key={status.value} value={status.value}>
                    {status.title} · {formatNumber(status.count)}
                  </option>
                ))}
              </select>
            </div>
          </div>
          <div className={list.filter}>
            <label htmlFor="shipments-carrier">Transportator</label>
            <select id="shipments-carrier" name="carrier" defaultValue={search.carrier ?? ''}>
              <option value="">Toți transportatorii</option>
              {shipments.carriers.map((carrier) => (
                <option key={carrier.value} value={carrier.value}>
                  {carrier.title}
                </option>
              ))}
            </select>
          </div>
          <div className={list.filterActions}>
            <button type="submit" className={list.primary}>
              Caută
            </button>
            {filtered && (
              <Link to="/shipments" search={{ status: shipments.status ?? undefined }} className={list.secondary}>
                Resetează filtrele
              </Link>
            )}
          </div>
          {shipments.tracking && <TrackButton />}
        </form>

        <DataTable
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

        <footer className={list.footer}>
          <span className={list.summary}>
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
