import { Modal } from 'bootstrap'
import { useId, useRef, useState, type FormEvent, type ReactNode } from 'react'
import { Icon } from './icon.tsx'
import { ModalFrame } from './modal.tsx'

type Props = {
  title: string
  /** Butonul care face pasul; fără el, fereastra doar arată ceva (și are doar „Închide”). */
  submit?: string
  /** Pasul, cu ce s-a completat; o eroare rămâne în fereastră, cu mesajul ei. */
  onSubmit?: (form: FormData) => Promise<unknown>
  /** Pasul se poate face acum (implicit da): de pildă, abia după ce s-a ales ceva. */
  ready?: boolean
  /** Fereastra s-a închis (Esc, „Renunță”, clic alături sau pasul reușit): cine a deschis-o o scoate. */
  onClose: () => void
  children: ReactNode
}

/**
 * Fereastra unui pas (un AWB, o stare nouă …) sau a unor detalii: formularul, butonul care lucrează cât
 * pleacă pasul și eroarea serverului, dacă pasul e refuzat. Deschisă cât e pe ecran.
 */
export function ActionDialog({ title, submit, onSubmit, ready = true, onClose, children }: Props) {
  const dialog = useRef<HTMLDivElement>(null)
  const titleId = useId()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  async function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!onSubmit || busy || !ready) return
    setBusy(true)
    setError('')
    try {
      await onSubmit(new FormData(event.currentTarget))
      if (dialog.current) Modal.getInstance(dialog.current)?.hide()
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure))
      setBusy(false)
    }
  }

  return (
    <ModalFrame element={dialog} onClose={onClose} labelledBy={titleId}>
      <form onSubmit={send} className="modal-content">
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
          <button type="button" className="btn btn-sm btn-outline-secondary" data-bs-dismiss="modal">
            {submit ? 'Renunță' : 'Închide'}
          </button>
          {submit && (
            <button type="submit" className="btn btn-sm btn-primary" disabled={busy || !ready}>
              {busy ? 'Se trimite…' : submit}
            </button>
          )}
        </div>
      </form>
    </ModalFrame>
  )
}
