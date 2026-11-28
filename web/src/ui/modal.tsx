import { Modal } from 'bootstrap'
import { useEffect, useEffectEvent, type ReactNode, type RefObject } from 'react'
import { createPortal } from 'react-dom'

/**
 * O fereastră modală, deschisă cât e pe ecran. Stă direct în body, lângă fundalul ei, oriunde ar fi
 * deschisă: într-un părinte cu z-index (bara de sus), fundalul ar acoperi-o. Stilurile ei proprii se
 * leagă de `className`, nu de pagina care o deschide.
 */
export function ModalFrame({
  element,
  onClose,
  label,
  labelledBy,
  className,
  children,
}: {
  element: RefObject<HTMLDivElement | null>
  onClose: () => void
  label?: string
  labelledBy?: string
  className?: string
  children: ReactNode
}) {
  const closed = useEffectEvent(onClose)

  useEffect(() => {
    const node = element.current!
    const modal = new Modal(node)
    const hidden = () => closed()
    node.addEventListener('hidden.bs.modal', hidden)
    modal.show()
    node.querySelector<HTMLElement>('[data-autofocus]')?.focus()
    return () => {
      node.removeEventListener('hidden.bs.modal', hidden)
      modal.hide()
      modal.dispose()
    }
  }, [element])

  return createPortal(
    <div ref={element} className="modal" tabIndex={-1} aria-label={label} aria-labelledby={labelledBy}>
      <div className={className ? `modal-dialog ${className}` : 'modal-dialog'}>{children}</div>
    </div>,
    document.body,
  )
}
