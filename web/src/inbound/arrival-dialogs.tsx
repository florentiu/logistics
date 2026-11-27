import { usePostApiArrivalsIdCancel, usePostApiArrivalsIdCheckIn, usePostApiArrivalsIdDock, type ArrivalEntry } from '../api/generated.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { toast } from '../ui/toast.ts'

/** Fereastra deschisă dintr-un rând: camionul a sosit, trage la rampă, sau avizul se anulează. */
export type Dialog = { kind: 'checkIn' | 'dock' | 'cancel'; arrival: ArrivalEntry }

type Props = { arrival: ArrivalEntry; onClose: () => void }

function CheckInDialog({ arrival, onClose }: Props) {
  const checkIn = usePostApiArrivalsIdCheckIn()
  return (
    <ActionDialog
      title={`${arrival.number} a sosit la poartă`}
      submit="A sosit"
      onClose={onClose}
      onSubmit={async (form) => {
        await checkIn.mutateAsync({ id: arrival.id, data: { plate: String(form.get('plate') ?? '') } })
        toast(`${arrival.number}: camionul e la poartă.`)
      }}
    >
      <label htmlFor="arrival-plate">Numărul de înmatriculare</label>
      <input
        type="text"
        id="arrival-plate"
        name="plate"
        className="form-control mono"
        maxLength={20}
        defaultValue={arrival.plate ?? ''}
        autoComplete="off"
        required
        data-autofocus=""
      />
    </ActionDialog>
  )
}

function DockDialog({ arrival, docks, onClose }: Props & { docks: number[] }) {
  const dock = usePostApiArrivalsIdDock()
  return (
    <ActionDialog
      title={`${arrival.number} trage la rampă`}
      submit="La rampă"
      onClose={onClose}
      onSubmit={async (form) => {
        const chosen = Number(form.get('dock'))
        await dock.mutateAsync({ id: arrival.id, data: { dock: chosen } })
        toast(`${arrival.number}: la rampa ${chosen}.`)
      }}
    >
      <label htmlFor="arrival-dock">Rampa</label>
      <select className="form-select form-select-sm" id="arrival-dock" name="dock" defaultValue={arrival.dock ?? undefined} data-autofocus="">
        {docks.map((number) => (
          <option key={number} value={number}>
            Rampa {number}
            {number === arrival.dock ? ' (programată)' : ''}
          </option>
        ))}
      </select>
      <p>Descărcarea începe acum; recepția se face din pagina sosirii.</p>
    </ActionDialog>
  )
}

function CancelDialog({ arrival, onClose }: Props) {
  const cancel = usePostApiArrivalsIdCancel()
  return (
    <ActionDialog
      title={`Anulezi avizul ${arrival.number}?`}
      submit="Anulează avizul"
      onClose={onClose}
      onSubmit={async () => {
        await cancel.mutateAsync({ id: arrival.id })
        toast(`${arrival.number}: aviz anulat.`)
      }}
    >
      <p>Camionul nu mai vine. Avizul rămâne în listă, anulat.</p>
    </ActionDialog>
  )
}

/** Fereastra cerută de un rând din Sosiri; „La rampă” alege dintre rampele depozitului. */
export function ArrivalDialog({ dialog, docks, onClose }: { dialog: Dialog; docks: number[]; onClose: () => void }) {
  switch (dialog.kind) {
    case 'checkIn':
      return <CheckInDialog arrival={dialog.arrival} onClose={onClose} />
    case 'dock':
      return <DockDialog arrival={dialog.arrival} docks={docks} onClose={onClose} />
    case 'cancel':
      return <CancelDialog arrival={dialog.arrival} onClose={onClose} />
  }
}
