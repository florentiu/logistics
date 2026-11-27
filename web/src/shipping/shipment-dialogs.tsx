import {
  useGetApiShipmentsIdEvents,
  usePostApiShipmentsIdResolve,
  usePostApiShipmentsIdStatus,
  usePutApiShipmentsIdAwb,
  type ShipmentEntry,
  type ShipmentStep,
} from '../api/generated.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { dayTimeOf } from '../ui/format.ts'
import { toast } from '../ui/toast.ts'

/** Fereastra deschisă dintr-un rând: AWB-ul, lămurirea unei cereri, o stare nouă sau pașii expedierii. */
export type Dialog =
  | { kind: 'awb'; shipment: ShipmentEntry }
  | { kind: 'resolve'; shipment: ShipmentEntry }
  | { kind: 'status'; shipment: ShipmentEntry; step: ShipmentStep }
  | { kind: 'events'; shipment: ShipmentEntry }

type Props<T extends Dialog['kind']> = { dialog: Extract<Dialog, { kind: T }>; onClose: () => void }

const text = (form: FormData, name: string) => String(form.get(name) ?? '').trim()

function AwbDialog({ dialog: { shipment }, onClose }: Props<'awb'>) {
  const awb = usePutApiShipmentsIdAwb()
  const order = shipment.orderNumber
  return (
    <ActionDialog
      title={`AWB pentru ${order}`}
      submit="Salvează"
      onClose={onClose}
      onSubmit={async (form) => {
        await awb.mutateAsync({ id: shipment.id, data: { awb: text(form, 'awb') } })
        toast(`AWB salvat pentru ${order}.`)
      }}
    >
      <label htmlFor="shipment-awb">AWB-ul de la transportator</label>
      <input type="text" id="shipment-awb" name="awb" className="form-control mono" maxLength={40} autoComplete="off" required data-autofocus="" />
      <p>Litere, cifre și liniuță. După AWB, expedierea trece în „AWB generat”.</p>
    </ActionDialog>
  )
}

function StatusDialog({ dialog: { shipment, step }, onClose }: Props<'status'>) {
  const status = usePostApiShipmentsIdStatus()
  const order = shipment.orderNumber
  return (
    <ActionDialog
      title={`${order} → ${step.title}`}
      submit="Salvează"
      onClose={onClose}
      onSubmit={async (form) => {
        await status.mutateAsync({ id: shipment.id, data: { status: step.value, note: text(form, 'note') } })
        toast(`${order}: ${step.title}.`)
      }}
    >
      <label htmlFor="shipment-note">Notă (opțional)</label>
      <input
        className="form-control"
        type="text"
        id="shipment-note"
        name="note"
        maxLength={200}
        placeholder="de exemplu: adresă greșită, sună înainte"
        data-autofocus=""
      />
    </ActionDialog>
  )
}

/** Transportatorul n-a dat un răspuns clar: omul verifică la el ce s-a întâmplat, apoi spune aici. */
function ResolveDialog({ dialog: { shipment }, onClose }: Props<'resolve'>) {
  const resolve = usePostApiShipmentsIdResolve()
  const order = shipment.orderNumber
  const book = shipment.pending?.kind === 'book'
  return (
    <ActionDialog
      title={`${book ? 'Generarea' : 'Anularea'} AWB-ului pentru ${order}`}
      submit="Salvează"
      onClose={onClose}
      onSubmit={async (form) => {
        await resolve.mutateAsync({ id: shipment.id, data: { done: form.get('done') === 'yes', awb: text(form, 'awb') || null } })
        toast(`${order}: lămurită.`)
      }}
    >
      <p>
        Transportatorul n-a dat un răspuns clar. Verifică în contul lui ce s-a întâmplat cu {book ? 'AWB-ul acestei comenzi' : 'AWB-ul acesta'}, apoi spune
        aici.
      </p>
      <label className="form-check">
        <input className="form-check-input" type="radio" name="done" value="yes" required />
        {book ? 'S-a generat, cu AWB-ul:' : 'S-a anulat'}
      </label>
      {book && <input type="text" name="awb" className="form-control mono" maxLength={40} autoComplete="off" aria-label="AWB-ul găsit la transportator" />}
      <label className="form-check">
        <input className="form-check-input" type="radio" name="done" value="no" />
        {book ? 'Nu s-a generat' : 'Nu s-a anulat'}
      </label>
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
