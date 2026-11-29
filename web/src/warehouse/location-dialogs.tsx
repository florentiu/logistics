import { zodResolver } from '@hookform/resolvers/zod'
import { useEffect, useMemo } from 'react'
import { useForm } from 'react-hook-form'
import type { z } from 'zod'
import {
  useGetApiStockSuggest,
  usePostApiLocationsCodeBlock,
  usePostApiLocationsCodeUnblock,
  usePostApiStockRelocate,
  type LocationCell,
  type LocationLot,
  type LocationProduct,
} from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { amountOf, controlProps } from '../ui/form.ts'
import { formatNumber } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { toast } from '../ui/toast.ts'
import { blockSchema, relocateSchema } from './step-schemas.ts'
import { Input } from '../components/ui/input.tsx'

// Ferestrele unei locații (din harta din Locații): ce e în ea, blocarea sau deblocarea și mutarea unui produs pe alt
// raft. Ce e în ea (RackDetails) se arată la fel și lângă desenul 3D.

const quantityOf = (product: Pick<LocationProduct, 'quantity' | 'unit'>, value = product.quantity) => `${formatNumber(value)} ${product.unit}`

/** Expirat în roșu, care expiră curând în galben. */
const lotClass = (lot: LocationLot) => (lot.state === 'expired' ? 'text-danger' : lot.state === 'soon' ? 'text-warning' : undefined)

/** Ce e într-o locație: starea (cu motivul blocării), ocuparea și produsele, fiecare cu loturile lui și „Mută”. */
export function RackDetails({ cell, onRelocate }: { cell: LocationCell; onRelocate: (product: LocationProduct) => void }) {
  return (
    <>
      <p className="rack-status">
        <strong>
          <StatusChip title={cell.state} tone={cell.tone} />
        </strong>
        {cell.blocked && <span>{cell.blocked}</span>}
      </p>
      {cell.fill?.text && <p className="rack-fill-text">{cell.fill.text}</p>}
      {cell.products.length === 0 ? (
        <p className="text-body-secondary">Niciun produs în raft.</p>
      ) : (
        <ul className="quantity-lines rack-stock-list" role="list" aria-label="Produse în raft">
          {cell.products.map((product) => (
            <li key={product.code} className="quantity-line">
              <div className="quantity-product">
                <strong>{product.name}</strong>
                <span className="quantity-meta mono">{product.code}</span>
                {product.lots.length > 0 && (
                  <span className="quantity-meta rack-lots">
                    {product.lots.map((lot, index) => (
                      <span key={`${lot.title} ${index}`} className={lotClass(lot)}>
                        {lot.title} · {formatNumber(lot.quantity)}
                        {lot.state === 'expired' ? ' · expirat' : ''}
                      </span>
                    ))}
                  </span>
                )}
              </div>
              <span className="stock-quantity">{quantityOf(product)}</span>
              <Button
                type="button"
                variant="outline"
                size="sm"
                aria-haspopup="dialog"
                aria-label={`Mută ${product.name} de pe ${cell.code}`}
                onClick={() => onRelocate(product)}
              >
                Mută
              </Button>
            </li>
          ))}
        </ul>
      )}
    </>
  )
}

type LocationProps = { cell: LocationCell; onRelocate: (product: LocationProduct) => void; onClose: () => void }

/** O locație: ce e în ea și, dedesubt, blocarea (cu motivul) sau deblocarea. Întâi se citește ce e în raft. */
export function LocationDialog({ cell, onRelocate, onClose }: LocationProps) {
  const block = usePostApiLocationsCodeBlock()
  const unblock = usePostApiLocationsCodeUnblock()
  const form = useForm<z.input<typeof blockSchema>, unknown, z.output<typeof blockSchema>>({ resolver: zodResolver(blockSchema), defaultValues: { reason: '' } })
  const { errors } = form.formState
  const title = `Raftul ${cell.code}`
  const reason = controlProps('reason', errors)

  async function release() {
    await unblock.mutateAsync({ code: cell.code })
    toast(`${cell.code} deblocată.`)
  }

  async function hold({ reason }: z.output<typeof blockSchema>) {
    await block.mutateAsync({ code: cell.code, data: { reason } })
    toast(`${cell.code} blocată.`)
  }

  if (cell.blocked !== null) {
    return (
      <ActionDialog title={title} submit="Deblochează raftul" className="location-dialog" onClose={onClose} onSubmit={release}>
        <RackDetails cell={cell} onRelocate={onRelocate} />
      </ActionDialog>
    )
  }
  return (
    <ActionDialog title={title} submit="Blochează raftul" className="location-dialog" onClose={onClose} form={form} onSubmit={hold}>
      <RackDetails cell={cell} onRelocate={onRelocate} />
      <div className="mt-3">
        <label className="form-label" htmlFor={reason.id}>
          Motivul blocării
        </label>
        <Input
          type="text"
          {...reason}
          aria-describedby={[reason['aria-describedby'], 'rack-reason-help'].filter(Boolean).join(' ')}
          maxLength={120}
          required
          {...form.register('reason')}
        />
        <FieldMessage path="reason" errors={errors} />
        <p className="form-text mb-0" id="rack-reason-help">
          Blocarea împiedică depozitarea și culegerea de pe acest raft.
        </p>
      </div>
    </ActionDialog>
  )
}

type RelocateProps = { from: string; product: LocationProduct; onClose: () => void }

/**
 * Mutarea unui produs pe alt raft: raftul (cel sugerat după aceleași reguli ca la depozitare, fără cel de plecare)
 * și cât, cel mult cât e pe raft. Marfa își păstrează ora recepției.
 */
export function RelocateDialog({ from, product, onClose }: RelocateProps) {
  const relocate = usePostApiStockRelocate()
  const schema = useMemo(() => relocateSchema(product, from), [product, from])
  const form = useForm<z.input<typeof schema>, unknown, z.output<typeof schema>>({
    resolver: zodResolver(schema),
    defaultValues: { to: '', quantity: product.quantity },
  })
  const { errors } = form.formState
  const suggestion = useGetApiStockSuggest({ product: product.code, except: from, quantity: product.quantity })
  const suggested = suggestion.data?.location ?? null
  const room = suggestion.data?.room ?? null

  // raftul sugerat, dacă omul n-a scris încă altul
  useEffect(() => {
    if (suggested && !form.getValues('to')) form.setValue('to', suggested)
  }, [suggested, form])

  const kept = 'Marfa își păstrează ora recepției.'
  const hint = suggestion.isPending
    ? 'Se caută raftul potrivit…'
    : suggestion.isError
      ? `Scrie raftul pe care muți. ${kept}`
      : suggested
        ? `Raft sugerat: ${suggested} (după clasa de marfă, loc și distanța de la recepție).${room !== null && room < product.quantity ? ` Acolo încap ${quantityOf(product, room)}.` : ''} ${kept}`
        : `Niciun raft liber potrivit: scrie raftul. ${kept}`

  async function submit({ to, quantity }: z.output<typeof schema>) {
    await relocate.mutateAsync({ data: { product: product.code, quantity, from, to } })
    toast(`${product.name}: ${quantityOf(product, quantity)} de pe ${from} pe ${to}.`)
  }

  return (
    <ActionDialog title={`Muți ${product.name}`} submit="Mută" className="location-dialog" onClose={onClose} form={form} onSubmit={submit}>
      <p className="putaway-available">
        <span className="mono">{product.code}</span>
        <span>
          De pe <strong className="mono">{from}</strong>: <strong>{quantityOf(product)}</strong>
        </span>
      </p>
      <div className="putaway-fields">
        <label>
          Pe raftul
          <Input
            className="mono"
            type="text"
            {...controlProps('to', errors)}
            autoComplete="off"
            autoCapitalize="characters"
            spellCheck={false}
            required
            data-autofocus=""
            {...form.register('to')}
          />
          <FieldMessage path="to" errors={errors} />
        </label>
        <label>
          Cantitatea ({product.unit})
          <Input
            {...controlProps('quantity', errors)}
            type="number"
            inputMode="decimal"
            min={0}
            max={product.quantity}
            step="any"
            required
            {...form.register('quantity', { setValueAs: amountOf })}
          />
          <FieldMessage path="quantity" errors={errors} />
        </label>
      </div>
      <p className="form-text mb-0" role="status">
        {hint}
      </p>
    </ActionDialog>
  )
}
