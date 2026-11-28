import { useEffect, useEffectEvent, useRef, useState } from 'react'
import { createWarehouseView, type Hit, type WarehouseView } from '../three/warehouse/view.ts'
import type { Layout } from './layout.ts'

// Configurația în 3D (three/warehouse/view.ts), în editor: componenta deține vederea (o face la apariție, o eliberează
// la plecare), cu caroiajul pe teren (aici se așază lucrurile). Documentul se desenează din nou după o pauză în
// schimbări (scena se face din nou întreagă); un clic pe un raft (o locație sau plăcuța lui) îl alege. Cât nu se
// vede (planul e în față), nu desenează.

/** Pauza după ultima schimbare, până la desenul nou (ms). */
const REDRAW_AFTER_MS = 250

type Props = {
  layout: Layout
  /** Rândul ales (id-ul raftului), adus în față; null: niciunul. */
  rack: string | null
  active: boolean
  onPickRack: (id: string | null) => void
}

function openView(container: HTMLElement, onSelect: (hit: Hit | null) => void): WarehouseView | 'unavailable' {
  try {
    return createWarehouseView(container, { grid: true, onSelect })
  } catch {
    return 'unavailable'
  }
}

export default function LayoutScene({ layout, rack, active, onPickRack }: Props) {
  const container = useRef<HTMLDivElement>(null)
  const [opened, setOpened] = useState<WarehouseView | 'unavailable' | null>(null)
  const view = opened === 'unavailable' ? null : opened
  // aici se editează raftul: un clic oriunde pe el (o locație sau plăcuța lui) îl alege
  const pick = useEffectEvent((hit: Hit | null) => onPickRack(hit?.type === 'rack' ? hit.id : hit?.type === 'location' ? hit.slot.rack : null))

  useEffect(() => {
    const created = openView(container.current!, (hit) => pick(hit))
    setOpened(created)
    return () => {
      if (created !== 'unavailable') created.dispose()
    }
  }, [])

  // prima dată pe loc, apoi după o pauză în schimbări
  const drawn = useRef<WarehouseView | null>(null)
  useEffect(() => {
    if (!view) return
    if (drawn.current !== view) {
      drawn.current = view
      view.setLayout(layout)
      return
    }
    const timer = window.setTimeout(() => view.setLayout(layout), REDRAW_AFTER_MS)
    return () => window.clearTimeout(timer)
  }, [view, layout])
  // rândul ales rămâne în față și după un desen nou (setLayout îl păstrează)
  useEffect(() => {
    view?.select(null)
    view?.selectRack(rack)
  }, [view, rack])
  useEffect(() => {
    view?.setRendering(active)
  }, [view, active])

  return (
    <div className="viewport layout-scene" ref={container} hidden={!active}>
      {!view && (
        <p className="locations-3d-message" role="status">
          {opened === 'unavailable' ? 'Vederea 3D nu s-a putut deschide.' : 'Se pregătește vederea 3D…'}
        </p>
      )}
    </div>
  )
}
