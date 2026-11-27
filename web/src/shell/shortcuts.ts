import { useRouter } from '@tanstack/react-router'
import { useEffect } from 'react'
import { allPages } from './menu.ts'
import { openAddress } from './open.ts'

const SEQUENCE_MS = 1200 // cât așteptăm litera de după G

// în câmpurile în care se scrie, literele sunt text, nu scurtături
const typing = (target: EventTarget | null) =>
  target instanceof Element && target.closest('input, textarea, select, [contenteditable]:not([contenteditable="false"])') !== null

/**
 * Scurtăturile: G apoi litera unei pagini (Page.key) o deschide;
 * Ctrl K / ⌘ K (și din câmpuri) sau / deschid căutarea.
 */
export function useShortcuts(onSearch: () => void, onNavigate: () => void) {
  const router = useRouter()

  useEffect(() => {
    let waiting: number | undefined

    function onKeyDown(event: KeyboardEvent) {
      if (event.defaultPrevented || event.isComposing) return
      if ((event.ctrlKey || event.metaKey) && !event.altKey && !event.shiftKey && event.key.toLowerCase() === 'k') {
        event.preventDefault()
        onSearch()
        return
      }
      if (event.ctrlKey || event.metaKey || event.altKey || typing(event.target) || document.querySelector('.modal.show')) return
      if (waiting !== undefined) {
        window.clearTimeout(waiting)
        waiting = undefined
        const page = allPages.find((candidate) => candidate.key === event.key.toLowerCase())
        if (page) {
          event.preventDefault()
          onNavigate()
          openAddress(router, page.href)
        }
        return
      }
      if (event.key === '/') {
        event.preventDefault()
        onSearch()
      } else if (event.key.toLowerCase() === 'g' && !event.shiftKey) {
        waiting = window.setTimeout(() => (waiting = undefined), SEQUENCE_MS)
      }
    }

    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      window.clearTimeout(waiting)
    }
  }, [router, onSearch, onNavigate])
}
