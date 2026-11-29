import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import type { z } from 'zod'
import {
  useGetApiShipmentsIdEvents,
  usePostApiShipmentsIdResolve,
  usePostApiShipmentsIdStatus,
  usePutApiShipmentsIdAwb,
  type ShipmentEntry,
  type ShipmentStep,
} from '../api/generated.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { controlProps } from '../ui/form.ts'
import { dayTimeOf } from '../ui/format.ts'
import { toast } from '../ui/toast.ts'
import { awbSchema, shipmentResolveSchema, statusSchema } from './shipment-schemas.ts'
import { Input } from '../components/ui/input.tsx'

/** Fereastra deschisă dintr-un rând: AWB-ul, lămurirea unei cereri, o stare nouă sau pașii expedierii. */
export type Dialog =
  | { kind: 'awb'; shipment: ShipmentEntry }
  | { kind: 'resolve'; shipment: ShipmentEntry }
  | { kind: 'status'; shipment: ShipmentEntry; step: ShipmentStep }
  | { kind: 'events'; shipment: ShipmentEntry }

type Props<T extends Dialog['kind']> = { dialog: Extract<Dialog, { kind: T }>; onClose: () => void }

function AwbDialog({ dialog: { shipment }, onClose }: Props<'awb'>) {
  const save = usePutApiShipmentsIdAwb()
  const form = useForm<z.input<typeof awbSchema>, unknown, z.output<typeof awbSchema>>({ resolver: zodResolver(awbSchema), defaultValues: { awb: '' } })
  const { errors } = form.formState
  const order = shipment.orderNumber
  return (
    <ActionDialog
      title={`AWB pentru ${order}`}
      submit="Salvează"
      onClose={onClose}
      form={form}
      onSubmit={async ({ awb }) => {
        await save.mutateAsync({ id: shipment.id, data: { awb } })
        toast(`AWB salvat pentru ${order}.`)
      }}
    >
      <label htmlFor="f-awb">AWB-ul de la transportator</label>
      <Input
        className="mono"
        type="text"
        {...controlProps('awb', errors)}
        maxLength={40}
        autoComplete="off"
        required
        data-autofocus=""
        {...form.register('awb')}
      />
      <FieldMessage path="awb" errors={errors} />
      <p>Litere, cifre și liniuță. După AWB, expedierea trece în „AWB generat”.</p>
    </ActionDialog>
  )
}

function StatusDialog({ dialog: { shipment, step }, onClose }: Props<'status'>) {
  const status = usePostApiShipmentsIdStatus()
  const form = useForm<z.input<typeof statusSchema>, unknown, z.output<typeof statusSchema>>({ resolver: zodResolver(statusSchema), defaultValues: { note: '' } })
  const { errors } = form.formState
  const order = shipment.orderNumber
  return (
    <ActionDialog
      title={`${order} → ${step.title}`}
      submit="Salvează"
      onClose={onClose}
      form={form}
      onSubmit={async ({ note }) => {
        await status.mutateAsync({ id: shipment.id, data: { status: step.value, note } })
        toast(`${order}: ${step.title}.`)
      }}
    >
      <label htmlFor="f-note">Notă (opțional)</label>
      <Input
        type="text"
        {...controlProps('note', errors)}
        maxLength={200}
        placeholder="de exemplu: adresă greșită, sună înainte"
        data-autofocus=""
        {...form.register('note')}
      />
      <FieldMessage path="note" errors={errors} />
    </ActionDialog>
  )
}

/** Transportatorul n-a dat un răspuns clar: omul verifică la el ce s-a întâmplat, apoi spune aici. */
function ResolveDialog({ dialog: { shipment }, onClose }: Props<'resolve'>) {
  const resolve = usePostApiShipmentsIdResolve()
  const form = useForm<z.input<typeof shipmentResolveSchema>, unknown, z.output<typeof shipmentResolveSchema>>({
    resolver: zodResolver(shipmentResolveSchema),
    defaultValues: { done: null, awb: '' },
  })
  const { errors } = form.formState
  const order = shipment.orderNumber
  const book = shipment.pending?.kind === 'book'
  return (
    <ActionDialog
      title={`${book ? 'Generarea' : 'Anularea'} AWB-ului pentru ${order}`}
      submit="Salvează"
      onClose={onClose}
      form={form}
      onSubmit={async ({ done, awb }) => {
        await resolve.mutateAsync({ id: shipment.id, data: { done: done === 'yes', awb: awb || null } })
        toast(`${order}: lămurită.`)
      }}
    >
      <p>
        Transportatorul n-a dat un răspuns clar. Verifică în contul lui ce s-a întâmplat cu {book ? 'AWB-ul acestei comenzi' : 'AWB-ul acesta'}, apoi spune
        aici.
      </p>
      <label className="form-check">
        <input className="form-check-input" type="radio" value="yes" aria-describedby={errors.done ? 'err-done' : undefined} {...form.register('done')} />
        {book ? 'S-a generat, cu AWB-ul:' : 'S-a anulat'}
      </label>
      {book && (
        <Input className="mono" type="text" maxLength={40} autoComplete="off" aria-label="AWB-ul găsit la transportator" {...form.register('awb')} />
      )}
      <label className="form-check">
        <input className="form-check-input" type="radio" value="no" aria-describedby={errors.done ? 'err-done' : undefined} {...form.register('done')} />
        {book ? 'Nu s-a generat' : 'Nu s-a anulat'}
      </label>
      <FieldMessage path="done" errors={errors} />
    </ActionDialog>
  )
}

const sources: Record<string, string> = { manual: 'de mână', plan: 'din plan', carrier: 'de la transportator' }

function EventsDialog({ dialog: { shipment }, onClose }: Props<'events'>) {
  const events = useGetApiShipmentsIdEvents(shipment.id)
  return (
    <ActionDialog title={`Pașii expedierii ${shipment.orderNumber}`} onClose={onClose}>
      {events.isPending && <p>Se încarcă…</p>}
      {events.isError && <p role="alert">{events.error.message}</p>}
      {events.data && (
        <ol className="ship-events">
          {events.data.events.map((event, index) => (
            <li key={index}>
              <span className="mono">{dayTimeOf(event.at, true)}</span> <strong>{event.status}</strong>
              {event.note && ` · ${event.note}`} <span className="text-body-secondary">({sources[event.source] ?? event.source})</span>
            </li>
          ))}
        </ol>
      )}
    </ActionDialog>
  )
}

/** Fereastra cerută de un rând din Expedieri. */
export function ShipmentDialog({ dialog, onClose }: { dialog: Dialog; onClose: () => void }) {
  switch (dialog.kind) {
    case 'awb':
      return <AwbDialog dialog={dialog} onClose={onClose} />
    case 'status':
      return <StatusDialog dialog={dialog} onClose={onClose} />
    case 'resolve':
      return <ResolveDialog dialog={dialog} onClose={onClose} />
    case 'events':
      return <EventsDialog dialog={dialog} onClose={onClose} />
  }
}
