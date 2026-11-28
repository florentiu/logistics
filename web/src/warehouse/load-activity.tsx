import type { ReactNode } from 'react'
import { usePostApiLoadsLoad, type LoadEntry } from '../api/generated.ts'
import { count, dayTimeOf } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { StepButton } from '../ui/step-button.tsx'

/** Starea unei încărcături: cât mai e de cules sau că e gata, lipsurile și, după încărcare, cine și când. */
function LoadState({ load }: { load: LoadEntry }) {
  return (
    <div className="load-state">
      <StatusChip title={load.statusTitle} tone={load.tone} />
      {load.incompleteOrders > 0 && (
        <span className="small text-danger">
          {load.incompleteOrders === 1 ? 'O comandă cu lipsuri' : `${count(load.incompleteOrders, 'comandă', 'comenzi')} cu lipsuri`}
        </span>
      )}
      {load.loaded && (
        <span className="cell-muted">
          la {dayTimeOf(load.loaded.at)}, {load.loaded.by}
        </span>
      )}
    </div>
  )
}

/**
 * Starea unei încărcături și „Confirmă încărcarea” (doar când e gata), în lista Încărcare și în încărcarea 3D a unei
 * mașini; `children` stau înaintea lor (în listă, „Încărcare 3D”).
 */
export function LoadActivity({ load, date, children }: { load: LoadEntry; date: string; children?: ReactNode }) {
  const confirm = usePostApiLoadsLoad()

  async function run() {
    const done = (await confirm.mutateAsync({ data: { date, load: load.key } })).load
    return `${load.title}: încărcată, ${done.orders === 1 ? 'o comandă a ieșit' : `${count(done.orders, 'comandă', 'comenzi')} au ieșit`} din depozit.`
  }

  return (
    <div className="load-activity">
      {children}
      <LoadState load={load} />
      {!load.loaded && (
        <StepButton
          className={load.status === 'ready' ? 'btn btn-sm btn-primary' : 'btn btn-sm btn-outline-secondary'}
          disabled={load.status !== 'ready'}
          onRun={run}
          aria-label={`Confirmă încărcarea pentru ${load.title}`}
        >
          Confirmă încărcarea
        </StepButton>
      )}
    </div>
  )
}
