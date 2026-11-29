import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import type { z } from 'zod'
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
import { Button } from '../components/ui/button.tsx'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { amountOf, controlProps } from '../ui/form.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { count, dayTimeOf, formatNumber } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { StepButton } from '../ui/step-button.tsx'
import { toast } from '../ui/toast.ts'
import { locatedLines, pickSchema } from './step-schemas.ts'
import { Input } from '../components/ui/input.tsx'

const quantityOf = (line: PickLineEntry) => `${formatNumber(line.quantity)} ${line.unit}`.trim()
const positionsOf = (pick: OpenPickEntry) => (pick.lines.length === 1 ? 'O poziție' : count(pick.lines.length, 'poziție', 'poziții'))
const idOf = (pick: { id: number }) => String(pick.id)

/** Culegerea unei comenzi: cât s-a cules de pe fiecare raft (implicit, tot); marfa trece în zona de expediere. */
function PickDialog({ pick, onClose }: { pick: OpenPickEntry; onClose: () => void }) {
  const picking = usePostApiPicksIdPick()
  const located = locatedLines(pick)
  const schema = useMemo(() => pickSchema(pick), [pick])
  const form = useForm<z.input<typeof schema>, unknown, z.output<typeof schema>>({
    resolver: zodResolver(schema),
    defaultValues: { picked: located.map((line) => line.quantity) },
  })
  const { errors } = form.formState

  async function submit(values: z.output<typeof schema>) {
    // cantitatea se trimite pe poziția din listă, cu versiunea listei văzute (pozițiile sunt ale ei)
    const picked = Object.fromEntries(located.map((line, index) => [line.index, values.picked[index]!]))
    await picking.mutateAsync({ id: pick.id, data: { picked, version: pick.version } })
    toast(`${pick.order}: culeasă, la expediere.`)
  }

  return (
    <ActionDialog title={`Culegerea comenzii ${pick.order}`} submit="Culeasă" className="pick-dialog" onClose={onClose} form={form} onSubmit={submit}>
      <ul className="quantity-lines" aria-label="Produse de cules">
        {pick.lines.map((line) => (
          <li key={line.index} className="quantity-line">
            <div className="quantity-product">
              <strong>{line.name}</strong>
              <span className="quantity-meta">
                {line.location ? (
                  <>
                    Raft <span className="mono">{line.location}</span> · De cules {quantityOf(line)}
                  </>
                ) : (
                  <span className="mono">{line.sku}</span>
                )}
              </span>
            </div>
            {line.location ? (
              <label className="quantity-field">
                <span>Cules</span>
                <Input
                  {...controlProps(`picked.${located.indexOf(line)}`, errors)}
                  type="number"
                  inputMode="decimal"
                  min={0}
                  max={line.quantity}
                  step="any"
                  aria-label={`Cules: ${line.name}, raft ${line.location}`}
                  {...form.register(`picked.${located.indexOf(line)}`, { setValueAs: amountOf })}
                />
                <FieldMessage path={`picked.${located.indexOf(line)}`} errors={errors} />
              </label>
            ) : (
              <span className="text-danger">Lipsă stoc · {quantityOf(line)}</span>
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
      <ul className="pick-lines">
        {pick.lines.map((line) => (
          <li key={line.index} className={line.location ? undefined : 'text-danger'}>
            <span className="mono pick-where">{line.location ?? 'lipsă stoc'}</span>
            <span>{line.name}</span>
            <span className="pick-qty">{quantityOf(line)}</span>
          </li>
        ))}
      </ul>
    </>
  )
}

function OpenActions({ pick, open }: { pick: OpenPickEntry; open: (pick: OpenPickEntry) => void }) {
  const refill = usePostApiPicksIdRefill()
  return (
    <div className="list-row-actions">
      {pick.refillable && (
        <StepButton
          variant="outline"
          size="sm"
          title="Marfa care lipsea a intrat între timp"
          onRun={async () => {
            const done = (await refill.mutateAsync({ id: pick.id })).pick
            return `${pick.order}: ${done.incomplete ? 'completată în parte, mai lipsesc produse.' : 'completată din stoc.'}`
          }}
        >
          Caută în stoc
        </StepButton>
      )}
      <Button asChild variant="outline" size="sm">
        <Link
          to="/warehouse/locations"
          search={{ view: '3d', pick: pick.id }}
          title="Pe unde merge stivuitorul: traseul simulat în 3D"
        >
          Traseu
        </Link>
      </Button>
      <Button type="button" size="sm" onClick={() => open(pick)}>
        <span className="d-none d-sm-inline">Culeasă</span>
        <span className="d-sm-none">Deschide lista</span>
      </Button>
    </div>
  )
}

const openColumn = createColumnHelper<ListFeatures, OpenPickEntry>()

/** Coloanele listelor de cules; pe ecran îngust, clientul, pozițiile, lipsurile și ora trec sub comandă. */
function openColumns(choose: (pick: OpenPickEntry) => void) {
  return openColumn.columns([
    openColumn.accessor('order', {
      header: 'Comanda',
      cell: ({ row: { original: pick } }) => (
        <>
          <span className="mono fw-medium">{pick.order}</span>
          <span className="d-sm-none">
            <span className="quantity-meta">{pick.client}</span>
            <span className="quantity-meta">{positionsOf(pick)}</span>
            {pick.missing > 0 && <StatusChip title={`${formatNumber(pick.missing)} fără stoc`} tone="danger" />}
            <span className="quantity-meta">Listă făcută {dayTimeOf(pick.createdAt)}</span>
          </span>
        </>
      ),
    }),
    openColumn.accessor('client', { header: 'Client', meta: { className: 'd-none d-sm-table-cell' } }),
    openColumn.accessor('lines', {
      header: 'De pe rafturi',
      meta: { className: 'd-none d-sm-table-cell' },
      cell: ({ row }) => <Route pick={row.original} />,
    }),
    openColumn.accessor('createdAt', {
      header: 'Făcută',
      meta: { className: 'd-none d-sm-table-cell' },
      cell: (info) => <span className="mono">{dayTimeOf(info.getValue())}</span>,
    }),
    openColumn.display({
      id: 'actions',
      header: () => <span className="visually-hidden">Acțiuni</span>,
      meta: { className: 'pick-actions' },
      cell: ({ row }) => <OpenActions pick={row.original} open={choose} />,
    }),
  ])
}

function LoadButton({ pick }: { pick: PickedEntry }) {
  const load = usePostApiPicksIdLoad()
  return (
    <StepButton
      variant="outline"
      size="sm"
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
    cell: ({ row: { original: pick } }) => (
      <>
        <span className="mono fw-medium">{pick.order}</span>
        <span className="d-sm-none">
          <span className="quantity-meta">{pick.client}</span>
          <span className="quantity-meta">{[pick.pickedAt ? dayTimeOf(pick.pickedAt) : '', pick.picker].filter(Boolean).join(' ')}</span>
          {pick.incomplete && <StatusChip title="Culeasă cu lipsuri" tone="danger" />}
        </span>
      </>
    ),
  }),
  pickedColumn.accessor('client', { header: 'Client', meta: { className: 'd-none d-sm-table-cell' } }),
  pickedColumn.accessor('pickedAt', {
    header: 'Culeasă',
    meta: { className: 'd-none d-sm-table-cell' },
    cell: (info) => <span className="mono">{info.getValue() ? dayTimeOf(info.getValue()!) : ''}</span>,
  }),
  pickedColumn.accessor('picker', { header: 'Cine', meta: { className: 'd-none d-sm-table-cell' } }),
  pickedColumn.accessor('incomplete', {
    header: 'Lipsuri',
    meta: { className: 'd-none d-sm-table-cell d-sm-none' },
    cell: (info) => (info.getValue() ? <StatusChip title="incompletă" tone="danger" /> : <span className="cell-muted">—</span>),
  }),
  pickedColumn.display({
    id: 'actions',
    header: () => <span className="visually-hidden">Acțiuni</span>,
    meta: { className: 'pick-actions' },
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
    <div className="picking-page">
      <title>Culegere · Logistics</title>
      <div className="page-toolbar">
        <span>{pending}</span>
        <span className="ms-auto d-flex flex-wrap gap-2">
          {picks.refill > 0 && (
            <StepButton
              variant="outline"
              size="sm"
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
              size="sm"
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

      <section className="app-card picking-section" aria-labelledby="picking-open">
        <header className="app-card-head">
          <h2 id="picking-open">De cules</h2>
          <span>{formatNumber(picks.open.length)}</span>
        </header>
        <DataTable
          tableClassName="table align-middle app-table picking-table"
          columns={columns}
          data={picks.open}
          rowId={idOf}
          label="Liste de cules"
          empty="Nicio listă de cules. Listele se fac din comenzile cu produse din depozit."
        />
      </section>

      <section className="app-card picking-section" aria-labelledby="picking-picked">
        <header className="app-card-head">
          <h2 id="picking-picked">La expediere</h2>
          <span>{formatNumber(picks.picked.length)}</span>
        </header>
        <DataTable
          tableClassName="table align-middle app-table picking-table"
          columns={pickedColumns}
          data={picks.picked}
          rowId={idOf}
          label="Liste la expediere"
          empty="Nimic în zona de expediere."
        />
      </section>

      {picking && <PickDialog pick={picking} onClose={() => setPicking(null)} />}
    </div>
  )
}
