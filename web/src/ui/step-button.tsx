import { useState, type ReactNode } from 'react'
import type { ButtonVariants } from '../components/ui/button-variants.ts'
import { Button } from '../components/ui/button.tsx'
import { toast } from './toast.ts'

type Props = ButtonVariants & {
  /** Pasul; dă mesajul pentru om, arătat când reușește. Un refuz îi arată mesajul, ca eroare. */
  onRun: () => Promise<string>
  /** Ce scrie pe buton cât lucrează (implicit, ce scrie de obicei). */
  busy?: ReactNode
  /** Pasul nu se poate face încă (de pildă, o încărcătură încă nu e culeasă). */
  disabled?: boolean
  className?: string
  title?: string
  'aria-label'?: string
  children: ReactNode
}

/** Un pas făcut direct, fără fereastră („A plecat”, „Generează AWB” …): butonul stă cât pleacă pasul. */
export function StepButton({ onRun, busy, disabled = false, variant, size, className, title, children, ...props }: Props) {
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
    <Button
      type="button"
      variant={variant}
      size={size}
      className={className}
      disabled={running || disabled}
      onClick={run}
      title={title}
      aria-label={props['aria-label']}
    >
      {running && busy ? busy : children}
    </Button>
  )
}
