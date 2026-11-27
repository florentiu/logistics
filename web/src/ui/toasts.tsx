import { useEffect } from 'react'
import { dismiss, useToasts, type Toast } from './toast.ts'
import styles from './toasts.module.css'

const SHOWN_MS = 5_000 // cât stă un mesaj pe ecran

function Message({ toast }: { toast: Toast }) {
  // pleacă singur; cronometrul e al mesajului și se oprește odată cu el
  useEffect(() => {
    const timer = window.setTimeout(() => dismiss(toast.id), SHOWN_MS)
    return () => window.clearTimeout(timer)
  }, [toast.id])

  return (
    <button type="button" className={`${styles.toast} ${styles[toast.tone]}`} onClick={() => dismiss(toast.id)} title="Închide">
      {toast.text}
    </button>
  )
}

/** Mesajele scurte despre rezultatul unui pas (ui/toast.ts), jos, deasupra barei de status. */
export function Toasts() {
  const toasts = useToasts()
  return (
    <div className={styles.toasts} role="status" aria-live="polite">
      {toasts.map((toast) => (
        <Message key={toast.id} toast={toast} />
      ))}
    </div>
  )
}
