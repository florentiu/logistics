import { useState, type ReactNode } from 'react'
import { toast } from './toast.ts'

type Props = {
  /** Pasul; dă mesajul pentru om, arătat când reușește. Un refuz îi arată mesajul, ca eroare. */
  onRun: () => Promise<string>
  /** Ce scrie pe buton cât lucrează (implicit, ce scrie de obicei). */
  busy?: ReactNode
  className: string
  title?: string
  'aria-label'?: string
  children: ReactNode
}

/** Un pas făcut direct, fără fereastră („A plecat”, „Generează AWB” …): butonul stă cât pleacă pasul. */
export function StepButton({ onRun, busy, className, title, children, ...props }: Props) {
  const [running, setRunning] = useState(false)

  async function run() {
    setRunning(true)
    try {
      toast(await onRun())
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    } finally {
      setRunning(false)
    }
  }

  return (
    <button type="button" className={className} disabled={running} onClick={run} title={title} aria-label={props['aria-label']}>
      {running && busy ? busy : children}
    </button>
  )
}
