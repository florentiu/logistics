import { useEffect, useId, useRef, useState, type FormEvent, type MouseEvent, type ReactNode } from 'react'
import list from './list.module.css'
import styles from './action-dialog.module.css'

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
  const dialog = useRef<HTMLDialogElement>(null)
  const titleId = useId()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')

  useEffect(() => {
    if (dialog.current && !dialog.current.open) dialog.current.showModal()
  }, [])

  async function send(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    if (!onSubmit || busy || !ready) return
    setBusy(true)
    setError('')
    try {
      await onSubmit(new FormData(event.currentTarget))
      dialog.current?.close()
    } catch (failure) {
      setError(failure instanceof Error ? failure.message : String(failure))
      setBusy(false)
    }
  }

  // un clic pe fundalul din jurul ferestrei o închide
  function onDialogClick(event: MouseEvent<HTMLDialogElement>) {
    if (event.target === event.currentTarget) event.currentTarget.close()
  }

  return (
    <dialog ref={dialog} className={styles.dialog} aria-labelledby={titleId} onClose={onClose} onClick={onDialogClick}>
      <form onSubmit={send}>
        <h2 id={titleId} className={styles.title}>
          {title}
        </h2>
        <div className={styles.body}>{children}</div>
        {error && (
          <p className={styles.error} role="alert">
            {error}
          </p>
        )}
        <div className={styles.actions}>
          <button type="button" className={list.secondary} onClick={() => dialog.current?.close()}>
            {submit ? 'Renunță' : 'Închide'}
          </button>
          {submit && (
            <button type="submit" className={list.primary} disabled={busy || !ready}>
              {busy ? 'Se trimite…' : submit}
            </button>
          )}
        </div>
      </form>
    </dialog>
  )
}
