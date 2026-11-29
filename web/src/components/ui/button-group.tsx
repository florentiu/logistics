import { cn } from 'cn'
import type { ComponentProps } from 'react'

/**
 * Butoane lipite într-un șir (un comutator: Coloane / Hartă, unghiul camerei …): marginile dintre ele
 * se suprapun, iar colțurile dinăuntru sunt drepte. Butonul sub mouse, cu focus sau ales trece deasupra,
 * ca marginea lui să se vadă întreagă.
 */
export function ButtonGroup({ className, ...props }: ComponentProps<'div'>) {
  return (
    <div
      role="group"
      data-slot="button-group"
      className={cn(
        'tw:relative tw:inline-flex tw:rounded-md tw:align-middle tw:*:relative tw:*:flex-auto tw:*:not-first:-ml-px tw:*:not-first:rounded-l-none tw:*:not-last:rounded-r-none tw:*:hover:z-1 tw:*:focus:z-1 tw:*:active:z-1 tw:*:pressed:z-1',
        className,
      )}
      {...props}
    />
  )
}
