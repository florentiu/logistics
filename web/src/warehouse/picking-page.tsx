import { createColumnHelper } from '@tanstack/react-table'
import { IconRoute } from '@tabler/icons-react'
import { useMemo, useState } from 'react'
import {
  useGetApiPicksSuspense,
  usePostApiPicksIdLoad,
  usePostApiPicksIdPick,
  usePostApiPicksIdRefill,
  usePostApiPicksPrepare,
  usePostApiPicksRefill,
  type OpenPickEntry,
  type PickedEntry,
  type PickLineEntry,
} from '../api/generated.ts'
import { AddressLink } from '../shell/address-link.tsx'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { count, dayTimeOf, formatNumber } from '../ui/format.ts'
import list from '../ui/list.module.css'
import { StatusChip } from '../ui/statuses.tsx'
import { StepButton } from '../ui/step-button.tsx'
import { toast } from '../ui/toast.ts'
import styles from './picking-page.module.css'

const quantityOf = (line: PickLineEntry) => `${formatNumber(line.quantity)} ${line.unit}`.trim()
const positionsOf = (pick: OpenPickEntry) => (pick.lines.length === 1 ? 'O poziție' : count(pick.lines.length, 'poziție', 'poziții'))
const idOf = (pick: { id: number }) => String(pick.id)

/** Culegerea unei comenzi: cât s-a cules de pe fiecare raft (implicit, tot); marfa trece în zona de expediere. */
function PickDialog({ pick, onClose }: { pick: OpenPickEntry; onClose: () => void }) {
  const picking = usePostApiPicksIdPick()

  async function submit(form: FormData) {
    // cantitatea se trimite pe poziția din listă, cu versiunea listei văzute (pozițiile sunt ale ei)
    const picked = Object.fromEntries(pick.lines.filter((line) => line.location).map((line) => [line.index, Number(form.get(`picked-${line.index}`))]))
    await picking.mutateAsync({ id: pick.id, data: { picked, version: pick.version } })
    toast(`${pick.order}: culeasă, la expediere.`)
  }

  return (
    <ActionDialog title={`Culegerea comenzii ${pick.order}`} submit="Culeasă" onClose={onClose} onSubmit={submit}>
      <ul className={styles.lines} aria-label="Produse de cules">
        {pick.lines.map((line) => (
          <li key={line.index}>
            <div>
              <strong>{line.name}</strong>
              <span className={list.meta}>
                {line.location ? (
                  <>
                    Raft <span className={list.code}>{line.location}</span> · De cules {quantityOf(line)}
                  </>
                ) : (
                  <span className={list.code}>{line.sku}</span>
                )}
              </span>
            </div>
            {line.location ? (
              <label className={styles.picked}>
                Cules
                <input
                  type="number"
                  name={`picked-${line.index}`}
                  inputMode="decimal"
                  defaultValue={line.quantity}
                  min={0}
                  max={line.quantity}
                  step="any"
                  aria-label={`Cules: ${line.name}, raft ${line.location}`}
                />
              </label>
            ) : (
              <span className={styles.missing}>Lipsă stoc · {quantityOf(line)}</span>
            )}
          </li>
        ))}
      </ul>
      <p>Marfa culeasă trece de pe raft în zona de expediere.</p>
    </ActionDialog>
  )
}

/** Pe ce rafturi e marfa unei liste, în ordinea culegerii; lipsurile la urmă, în roșu. */
function Route({ pick }: { pick: OpenPickEntry }) {
  return (
    <>
      {pick.routed && <StatusChip title="în ordinea traseului" tone="accent" />}
      <ul className={styles.route}>
        {pick.lines.map((line) => (
          <li key={line.index} className={line.location ? undefined : styles.missing}>
            <span className={`${list.code} ${styles.where}`}>{line.location ?? 'lipsă stoc'}</span>
            <span>{line.name}</span>
            <span className={styles.quantity}>{quantityOf(line)}</span>
          </li>
        ))}
      </ul>
    </>
  )
}

function OpenActions({ pick, open }: { pick: OpenPickEntry; open: (pick: OpenPickEntry) => void }) {
  const refill = usePostApiPicksIdRefill()
  return (
    <div className={styles.actions}>
      {pick.refillable && (
        <StepButton
          className={list.secondary}
          title="Marfa care lipsea a intrat între timp"
          onRun={async () => {
            const done = (await refill.mutateAsync({ id: pick.id })).pick
            return `${pick.order}: ${done.incomplete ? 'completată în parte, mai lipsesc produse.' : 'completată din stoc.'}`
          }}
        >
          Caută în stoc
        </StepButton>
      )}
      <AddressLink className={list.secondary} href={`/warehouse/locations?view=3d&pick=${pick.id}`} title="Pe unde merge stivuitorul: traseul simulat în 3D">
        <IconRoute size={16} aria-hidden="true" /> Traseu
      </AddressLink>
      <button type="button" className={list.primary} onClick={() => open(pick)}>
        <span className={list.wide}>Culeasă</span>
        <span className={list.narrow}>Deschide lista</span>
      </button>
    </div>
  )
}

const openColumn = createColumnHelper<ListFeatures, OpenPickEntry>()

/** Coloanele listelor de cules; pe ecran îngust, clientul, pozițiile, lipsurile și ora trec sub comandă. */
function openColumns(choose: (pick: OpenPickEntry) => void) {
  return openColumn.columns([
    openColumn.accessor('order', {
      header: 'Comanda',
      meta: { className: styles.order },
      cell: ({ row: { original: pick } }) => (
        <>
          <span className={`${list.code} ${list.strong}`}>{pick.order}</span>
          <span className={list.narrow}>
            <span className={list.meta}>{pick.client}</span>
            <span className={list.meta}>{positionsOf(pick)}</span>
            {pick.missing > 0 && <StatusChip title={`${formatNumber(pick.missing)} fără stoc`} tone="danger" />}
            <span className={list.meta}>Listă făcută {dayTimeOf(pick.createdAt)}</span>
          </span>
        </>
      ),
    }),
    openColumn.accessor('client', { header: 'Client', meta: { className: `${list.wide} ${styles.client}` } }),
    openColumn.accessor('lines', { header: 'De pe rafturi', meta: { className: list.wide }, cell: ({ row }) => <Route pick={row.original} /> }),
    openColumn.accessor('createdAt', { header: 'Făcută', meta: { className: `${list.wide} ${styles.time}` }, cell: (info) => <span className={list.code}>{dayTimeOf(info.getValue())}</span> }),
    openColumn.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: styles.openActions },
      cell: ({ row }) => <OpenActions pick={row.original} open={choose} />,
    }),
  ])
}

function LoadButton({ pick }: { pick: PickedEntry }) {
  const load = usePostApiPicksIdLoad()
  return (
    <StepButton
      className={list.secondary}
      onRun={async () => {
        await load.mutateAsync({ id: pick.id })
        return `${pick.order}: încărcată, a ieșit din depozit.`
      }}
    >
      Încărcată
    </StepButton>
  )
}

const pickedColumn = createColumnHelper<ListFeatures, PickedEntry>()

/** Coloanele celor culese; pe ecran îngust, clientul, ora, cine și lipsurile trec sub comandă. */
const pickedColumns = pickedColumn.columns([
  pickedColumn.accessor('order', {
    header: 'Comanda',
    meta: { className: styles.order },
    cell: ({ row: { original: pick } }) => (
      <>
        <span className={`${list.code} ${list.strong}`}>{pick.order}</span>
        <span className={list.narrow}>
          <span className={list.meta}>{pick.client}</span>
          <span className={list.meta}>{[pick.pickedAt ? dayTimeOf(pick.pickedAt) : '', pick.picker].filter(Boolean).join(' ')}</span>
          {pick.incomplete && <StatusChip title="Culeasă cu lipsuri" tone="danger" />}
        </span>
      </>
    ),
  }),
  pickedColumn.accessor('client', { header: 'Client', meta: { className: list.wide } }),
  pickedColumn.accessor('pickedAt', {
    header: 'Culeasă',
    meta: { className: `${list.wide} ${styles.time}` },
    cell: (info) => <span className={list.code}>{info.getValue() ? dayTimeOf(info.getValue()!) : ''}</span>,
  }),
  pickedColumn.accessor('picker', { header: 'Cine', meta: { className: `${list.wide} ${styles.picker}` } }),
  pickedColumn.accessor('incomplete', {
    header: 'Lipsuri',
    meta: { className: `${list.wide} ${styles.short}` },
    cell: (info) => (info.getValue() ? <StatusChip title="incompletă" tone="danger" /> : <span className={styles.none}>—</span>),
  }),
  pickedColumn.display({
    id: 'actions',
    header: () => <span className="visually-hidden">Acțiuni</span>,
    meta: { className: styles.pickedActions },
    cell: ({ row }) => <LoadButton pick={row.original} />,
  }),
])

/**
 * Culegere: comenzile fără listă de culegere (și „Fă listele”), listele de cules, cu rafturile în ordinea
 * culegerii, „Culeasă” și, dacă lipsurile se pot completa acum, „Caută în stoc”; apoi ce e cules și așteaptă
 * încărcarea, cu „Încărcată”.
 */
export function PickingPage() {
  const { data: picks } = useGetApiPicksSuspense() // încărcate deja de rută
  const prepare = usePostApiPicksPrepare()
  const refillAll = usePostApiPicksRefill()
  const [picking, setPicking] = useState<OpenPickEntry | null>(null)
  const columns = useMemo(() => openColumns(setPicking), [])
  const pending =
    picks.pending === 0
      ? `Toate comenzile din ultimele ${picks.horizonDays} zile au listă de culegere.`
      : `${picks.pending === 1 ? 'O comandă' : count(picks.pending, 'comandă', 'comenzi')} fără listă de culegere (din ultimele ${picks.horizonDays} zile)`

  return (
    <div className={styles.page}>
      <title>Culegere · Logistics</title>
      <div className={styles.toolbar}>
        <span>{pending}</span>
        <span className={styles.tools}>
          {picks.refill > 0 && (
            <StepButton
              className={list.secondary}
              onRun={async () => {
                const { refilled } = await refillAll.mutateAsync()
                return refilled === 1 ? 'O listă completată din stoc.' : `${count(refilled, 'listă completată', 'liste completate')} din stoc.`
              }}
            >
              Completează lipsurile ({formatNumber(picks.refill)})
            </StepButton>
          )}
          {picks.pending > 0 && (
            <StepButton
              className={list.primary}
              onRun={async () => {
                const { prepared } = await prepare.mutateAsync()
                return prepared === 1 ? 'O listă de culegere făcută.' : `${count(prepared, 'listă de culegere făcută', 'liste de culegere făcute')}.`
              }}
            >
              Fă listele de culegere
            </StepButton>
          )}
        </span>
      </div>

      <section className={list.panel} aria-labelledby="picking-open">
        <header className={styles.head}>
          <h2 id="picking-open">De cules</h2>
          <span>{formatNumber(picks.open.length)}</span>
        </header>
        <DataTable columns={columns} data={picks.open} rowId={idOf} label="Liste de cules" empty="Nicio listă de cules. Listele se fac din comenzile cu produse din depozit." />
      </section>

      <section className={list.panel} aria-labelledby="picking-picked">
        <header className={styles.head}>
          <h2 id="picking-picked">La expediere</h2>
          <span>{formatNumber(picks.picked.length)}</span>
        </header>
        <DataTable columns={pickedColumns} data={picks.picked} rowId={idOf} label="Liste la expediere" empty="Nimic în zona de expediere." />
      </section>

      {picking && <PickDialog pick={picking} onClose={() => setPicking(null)} />}
    </div>
  )
}
