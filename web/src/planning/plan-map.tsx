import { useEffect, useRef, useState } from 'react'
import type { PlanResponse } from '../api/generated.ts'
import { createRoutesMap, type MoveTo, type RoutesMap } from './routes-map.ts'

type Props = {
  plan: PlanResponse
  /** Mașina a cărei cursă se vede; celelalte se estompează (null: toate). */
  highlight?: string | null
  /** Fără ea, ferestrele comenzilor doar arată (planul altei zile). */
  onMove?: MoveTo
  className: string
}

/**
 * Harta curselor unui plan: se face când apare elementul ei, se desenează din nou cu planul (și cu mașina aleasă,
 * pe a cărei cursă se încadrează) și se închide când pleacă.
 */
export function PlanMap({ plan, highlight = null, onMove, className }: Props) {
  const host = useRef<HTMLDivElement>(null)
  const move = useRef(onMove)
  const [map, setMap] = useState<RoutesMap | null>(null)
  const editable = Boolean(onMove)

  useEffect(() => {
    move.current = onMove
  })

  useEffect(() => {
    const created = createRoutesMap(host.current!, editable ? (order, target) => move.current?.(order, target) : undefined)
    setMap(created)
    return () => created.destroy()
  }, [editable])

  useEffect(() => map?.update(plan, highlight), [map, plan, highlight])
  useEffect(() => map?.focus(highlight), [map, highlight])

  return <div className={className} ref={host} />
}
