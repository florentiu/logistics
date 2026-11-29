import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm } from 'react-hook-form'
import type { z } from 'zod'
import { usePostApiArrivalsIdCancel, usePostApiArrivalsIdCheckIn, usePostApiArrivalsIdDock, type ArrivalEntry } from '../api/generated.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { controlProps } from '../ui/form.ts'
import { toast } from '../ui/toast.ts'
import { checkInSchema } from './arrival-schemas.ts'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'

/** Fereastra deschisă dintr-un rând: camionul a sosit, trage la rampă, sau avizul se anulează. */
export type Dialog = { kind: 'checkIn' | 'dock' | 'cancel'; arrival: ArrivalEntry }

type Props = { arrival: ArrivalEntry; onClose: () => void }

function CheckInDialog({ arrival, onClose }: Props) {
  const checkIn = usePostApiArrivalsIdCheckIn()
  const form = useForm<z.input<typeof checkInSchema>, unknown, z.output<typeof checkInSchema>>({
    resolver: zodResolver(checkInSchema),
    defaultValues: { plate: arrival.plate ?? '' },
  })
  const { errors } = form.formState
  return (
    <ActionDialog
      title={`${arrival.number} a sosit la poartă`}
      submit="A sosit"
      onClose={onClose}
      form={form}
      onSubmit={async ({ plate }) => {
        await checkIn.mutateAsync({ id: arrival.id, data: { plate } })
        toast(`${arrival.number}: camionul e la poartă.`)
      }}
    >
      <label htmlFor="f-plate">Numărul de înmatriculare</label>
      <Input
        className="mono"
        type="text"
        {...controlProps('plate', errors)}
        maxLength={20}
        autoComplete="off"
        required
        data-autofocus=""
        {...form.register('plate')}
      />
      <FieldMessage path="plate" errors={errors} />
    </ActionDialog>
  )
}

function DockDialog({ arrival, docks, onClose }: Props & { docks: number[] }) {
  const dock = usePostApiArrivalsIdDock()
  const [chosen, setChosen] = useState(arrival.dock ?? docks[0])
  return (
    <ActionDialog
      title={`${arrival.number} trage la rampă`}
      submit="La rampă"
      onClose={onClose}
      onSubmit={async () => {
        await dock.mutateAsync({ id: arrival.id, data: { dock: chosen } })
        toast(`${arrival.number}: la rampa ${chosen}.`)
      }}
    >
      <label htmlFor="arrival-dock">Rampa</label>
      <NativeSelect
        size="sm"
        id="arrival-dock"
        value={chosen}
        onChange={(event) => setChosen(Number(event.target.value))}
        data-autofocus=""
      >
        {docks.map((number) => (
          <option key={number} value={number}>
            Rampa {number}
            {number === arrival.dock ? ' (programată)' : ''}
          </option>
        ))}
      </NativeSelect>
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
