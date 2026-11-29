import { Modal } from 'bootstrap'
import { useId, useRef, useState, type FormEvent, type ReactNode } from 'react'
import type { FieldValues, UseFormReturn } from 'react-hook-form'
import { Button } from '../components/ui/button.tsx'
import { Icon } from './icon.tsx'
import { ModalFrame } from './modal.tsx'

type Common = {
  title: string
  /** Butonul care face pasul; fără el, fereastra doar arată ceva (și are doar „Închide”). */
  submit?: string
  /** Pasul se poate face acum (implicit da): de pildă, abia după ce s-a ales ceva. */
  ready?: boolean
  /** Fereastra s-a închis (Esc, „Renunță”, clic alături sau pasul reușit): cine a deschis-o o scoate. */
  onClose: () => void
  /** Clasa ferestrei, pentru stilurile ei (lățimea, câmpurile). */
  className?: string
  children: ReactNode
}

/**
 * Fără câmpuri de verificat, pasul pornește direct; cu ele, `form` (React Hook Form, cu schema ferestrei) le
 * verifică întâi, iar pasul primește valorile verificate. O eroare a pasului rămâne în fereastră, cu mesajul ei.
 */
type Props<T extends FieldValues, V> = Common &
  ({ form?: undefined; onSubmit?: () => Promise<unknown> } | { form: UseFormReturn<T, unknown, V>; onSubmit: (values: V) => Promise<unknown> })

/**
 * Fereastra unui pas (un AWB, o stare nouă …) sau a unor detalii: formularul, butonul care lucrează cât
 * pleacă pasul și eroarea serverului, dacă pasul e refuzat. Deschisă cât e pe ecran.
 */
export function ActionDialog<T extends FieldValues, V>(props: Props<T, V>) {
  const { title, submit, ready = true, onClose, className, children } = props
  const dialog = useRef<HTMLDivElement>(null)
  const titleId = useId()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function attempt(step: () => Promise<unknown>) {
    setBusy(true)
    try {
      await step()
      if (dialog.current) Modal.getInstance(dialog.current)?.hide()
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure))
      setBusy(false)
    }
  }

  function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!props.onSubmit || busy || !ready) return
    setError('')
    if (props.form) {
      const { form, onSubmit } = props
      void form.handleSubmit((values) => attempt(() => onSubmit(values)))(event)
    } else {
      void attempt(props.onSubmit)
    }
  }

  return (
    <ModalFrame element={dialog} onClose={onClose} labelledBy={titleId} className={className}>
      <form onSubmit={send} className="modal-content" noValidate>
        <div className="modal-header">
          <h2 id={titleId} className="modal-title fs-6">
            {title}
          </h2>
          <button type="button" className="btn-close" data-bs-dismiss="modal" aria-label="Închide">
            <Icon name="x" />
          </button>
        </div>
        <div className="modal-body">
          <div>{children}</div>
          {error && (
            <p className="alert alert-danger modal-error mt-3 mb-0" role="alert">
              {error}
            </p>
          )}
        </div>
        <div className="modal-footer">
          <Button type="button" variant="outline" size="sm" data-bs-dismiss="modal">
            {submit ? 'Renunță' : 'Închide'}
          </Button>
          {submit && (
            <Button type="submit" size="sm" disabled={busy || !ready}>
              {busy ? 'Se trimite…' : submit}
            </Button>
          )}
        </div>
      </form>
    </ModalFrame>
  )
}
