import { useRouter } from '@tanstack/react-router'
import type { AnchorHTMLAttributes } from 'react'
import { openAddress } from './open.ts'

/**
 * Un link spre o adresă a aplicației venită de la server: o pagină React se deschide prin router,
 * celelalte le încarcă browserul. Cu Ctrl, Cmd, Shift sau rotița, ca orice link (alt tab, altă fereastră).
 */
export function AddressLink({ href, onClick, ...props }: AnchorHTMLAttributes<HTMLAnchorElement> & { href: string }) {
  const router = useRouter()
  return (
    <a
      href={href}
      {...props}
      onClick={(event) => {
        onClick?.(event)
        if (event.defaultPrevented || event.button !== 0 || event.metaKey || event.ctrlKey || event.shiftKey || event.altKey) return
        event.preventDefault()
        openAddress(router, href)
      }}
    />
  )
}
