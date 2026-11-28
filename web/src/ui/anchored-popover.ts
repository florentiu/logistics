import { useLayoutEffect, type RefObject } from 'react'

// Fereastra unui câmp (calendarul de la DateField, lista orelor de la TimeField) stă lângă câmp: sub el, sau
// deasupra dacă acolo e mai mult loc, în porțiunea vizibilă a ecranului (visualViewport: și cu tastatura
// telefonului deschisă), și îl urmează la derulare și când își schimbă mărimea. Se vede abia după ce e așezată
// (data-positioned, din CSS) și primește --picker-viewport-width și --picker-viewport-height (cât loc are).

function place(panel: HTMLElement, anchor: HTMLElement, matchWidth: boolean) {
  const viewport = window.visualViewport
  const width = viewport?.width ?? document.documentElement.clientWidth
  const height = viewport?.height ?? window.innerHeight
  const x = viewport?.offsetLeft ?? 0
  const y = viewport?.offsetTop ?? 0
  const box = anchor.getBoundingClientRect()
  const gap = 6
  const margin = 8
  panel.style.setProperty('--picker-viewport-width', `${Math.max(0, width - 2 * margin)}px`)
  panel.style.setProperty('--picker-viewport-height', `${Math.max(0, height - 2 * margin)}px`)
  if (matchWidth) panel.style.minInlineSize = `${Math.round(box.width)}px`
  const { offsetWidth: panelWidth, offsetHeight: panelHeight } = panel
  const above = box.top - y - margin - gap
  const below = y + height - margin - box.bottom - gap
  const top = panelHeight <= below || below >= above ? box.bottom + gap : box.top - gap - panelHeight
  panel.style.top = `${Math.max(y + margin, Math.min(top, y + height - panelHeight - margin))}px`
  panel.style.left = `${Math.max(x + margin, Math.min(box.left, x + width - panelWidth - margin))}px`
  panel.dataset.positioned = ''
}

type Options = {
  /** Fereastra e cel puțin cât câmpul. */
  matchWidth?: boolean
  /** Ce primește focusul, în cadrul următor deschiderii. */
  focus?: RefObject<HTMLElement | null>
}

/** Cât e deschisă (`open`), fereastra `panel` stă lângă `anchor`. */
export function useAnchoredPopover(open: boolean, panel: RefObject<HTMLElement | null>, anchor: RefObject<HTMLElement | null>, { matchWidth = false, focus }: Options = {}) {
  useLayoutEffect(() => {
    if (!open) return
    const popover = panel.current!
    const box = anchor.current!
    const viewport = window.visualViewport
    const reposition = () => {
      if (popover.matches(':popover-open')) place(popover, box, matchWidth)
    }
    const resize = new ResizeObserver(reposition)
    reposition()
    resize.observe(popover)
    window.addEventListener('resize', reposition)
    window.addEventListener('scroll', reposition, { capture: true, passive: true })
    viewport?.addEventListener('resize', reposition)
    viewport?.addEventListener('scroll', reposition)
    const frame = requestAnimationFrame(() => {
      if (!popover.matches(':popover-open')) return
      reposition()
      focus?.current?.focus({ preventScroll: true })
    })
    return () => {
      cancelAnimationFrame(frame)
      resize.disconnect()
      window.removeEventListener('resize', reposition)
      window.removeEventListener('scroll', reposition, true)
      viewport?.removeEventListener('resize', reposition)
      viewport?.removeEventListener('scroll', reposition)
      delete popover.dataset.positioned
    }
  }, [open, panel, anchor, matchWidth, focus])
}

/** Browserul are popover? Fără el, câmpurile rămân cele native. */
export const popoverSupported = () => typeof HTMLElement !== 'undefined' && typeof HTMLElement.prototype.showPopover === 'function'
