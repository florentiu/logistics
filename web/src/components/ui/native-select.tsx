import { cn } from 'cn'
import type { ComponentProps } from 'react'
import { selectVariants, type InputVariants } from './input-variants.ts'

/** O listă de ales, cea a browserului (`<select>`), în tema aplicației; eroarea o arată `aria-invalid`. */
export function NativeSelect({ className, size = 'default', ...props }: Omit<ComponentProps<'select'>, 'size'> & InputVariants) {
  return <select data-slot="select" data-size={size} className={cn(selectVariants({ size }), className)} {...props} />
}
