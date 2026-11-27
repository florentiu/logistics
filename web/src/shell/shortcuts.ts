import { useRouter } from '@tanstack/react-router'
import { useEffect } from 'react'
import { allPages, type Page } from './menu.ts'

const SEQUENCE_MS = 1200 // cât așteptăm litera de după G

// în câmpurile în care se scrie, literele sunt text, nu scurtături
const typing = (target: EventTarget | null) =>
  target instanceof Element && target.closest('input, textarea, select, [contenteditable]:not([contenteditable="false"])') !== null

/** Scurtăturile: G apoi litera unei pagini (Page.key) o deschide, prin router sau ca pagină Razor. */
export function useShortcuts() {
  const router = useRouter()

  useEffect(() => {
    let waiting: number | undefined

    function open(page: Page) {
      if ('to' in page) void router.navigate({ to: page.to })
      else window.location.assign(page.href)
    }

    function onKeyDown(event: KeyboardEvent) {
      if (event.defaultPrevented || event.isComposing || event.ctrlKey || event.metaKey || event.altKey || typing(event.target)) return
      if (waiting !== undefined) {
        window.clearTimeout(waiting)
        waiting = undefined
        const page = allPages.find((candidate) => candidate.key === event.key.toLowerCase())
        if (page) {
          event.preventDefault()
          open(page)
        }
        return
      }
      if (event.key.toLowerCase() === 'g' && !event.shiftKey) waiting = window.setTimeout(() => (waiting = undefined), SEQUENCE_MS)
    }

    document.addEventListener('keydown', onKeyDown)
    return () => {
      document.removeEventListener('keydown', onKeyDown)
      window.clearTimeout(waiting)
    }
  }, [router])
}
