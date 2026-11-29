import { cn } from 'cn'
import { Slot } from 'radix-ui'
import type { ComponentProps } from 'react'
import { buttonVariants, type ButtonVariants } from './button-variants.ts'

/**
 * Un buton al aplicației. `asChild` pune aspectul pe copilul lui, de pildă pe un `<Link>` care arată ca
 * un buton. `data-slot`, `data-variant` și `data-size` sunt pentru stilurile paginilor care îl așază.
 */
export function Button({ className, variant = 'default', size = 'default', asChild = false, ...props }: ComponentProps<'button'> & ButtonVariants & { asChild?: boolean }) {
  const Comp = asChild ? Slot.Root : 'button'
  return <Comp data-slot="button" data-variant={variant} data-size={size} className={cn(buttonVariants({ variant, size }), className)} {...props} />
}
