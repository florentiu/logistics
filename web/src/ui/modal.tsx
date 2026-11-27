import { Modal } from 'bootstrap'
import { useEffect, useEffectEvent, type ReactNode, type RefObject } from 'react'

export function ModalFrame({
  element,
  onClose,
  label,
  labelledBy,
  dialogClassName = 'modal-dialog',
  children,
}: {
  element: RefObject<HTMLDivElement | null>
  onClose: () => void
  label?: string
  labelledBy?: string
  dialogClassName?: string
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

  return (
    <div ref={element} className="modal" tabIndex={-1} aria-label={label} aria-labelledby={labelledBy}>
      <div className={dialogClassName}>{children}</div>
    </div>
  )
}
