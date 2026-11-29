import { cn } from 'cn'
import type { ComponentProps } from 'react'
import { inputVariants, type InputVariants } from './input-variants.ts'

/** Un câmp de scris (text, număr, dată, fișier …), în tema aplicației; eroarea o arată `aria-invalid`. */
export function Input({ className, size = 'default', ...props }: Omit<ComponentProps<'input'>, 'size'> & InputVariants) {
  return <input data-slot="input" data-size={size} className={cn(inputVariants({ size }), className)} {...props} />
}
