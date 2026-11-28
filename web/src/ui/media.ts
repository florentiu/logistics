import { useCallback, useSyncExternalStore } from 'react'

/** Se potrivește ecranul cu `query` (de pildă „(max-width: 991.98px)”)? Se schimbă odată cu ecranul. */
export function useMediaQuery(query: string) {
  const subscribe = useCallback(
    (changed: () => void) => {
      const list = window.matchMedia(query)
      list.addEventListener('change', changed)
      return () => list.removeEventListener('change', changed)
    },
    [query],
  )
  return useSyncExternalStore(subscribe, () => window.matchMedia(query).matches)
}
