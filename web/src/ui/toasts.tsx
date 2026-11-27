import { useEffect } from 'react'
import { createPortal } from 'react-dom'
import { dismiss, useToasts, type Toast } from './toast.ts'
import { Icon } from './icon.tsx'

const SHOWN_MS = 3_500 // cât stă un mesaj pe ecran

function Message({ toast }: { toast: Toast }) {
  // pleacă singur; cronometrul e al mesajului și se oprește odată cu el
  useEffect(() => {
    const timer = window.setTimeout(() => dismiss(toast.id), SHOWN_MS)
    return () => window.clearTimeout(timer)
  }, [toast.id])

  return (
    <div className={`toast show align-items-center text-bg-${toast.tone} border-0`} role="status">
      <div className="d-flex">
        <div className="toast-body">{toast.text}</div>
        <button type="button" className="btn-close me-2 m-auto" onClick={() => dismiss(toast.id)} aria-label="Închide">
          <Icon name="x" />
        </button>
      </div>
    </div>
  )
}

/** Mesajele scurte despre rezultatul unui pas (ui/toast.ts), jos, deasupra barei de status. */
export function Toasts() {
  const toasts = useToasts()
  return createPortal(
    <div className="toast-container position-fixed bottom-0 end-0 p-3" aria-live="polite">
      {toasts.map((toast) => (
        <Message key={toast.id} toast={toast} />
      ))}
    </div>,
    document.body,
  )
}
