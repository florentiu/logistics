import { cn } from 'cn'
import type { ComponentProps } from 'react'
import { inputVariants, type InputVariants } from './input-variants.ts'

/** Un câmp de text pe mai multe rânduri: ca `Input`, cel puțin un rând înalt; semnul de eroare stă sus, în dreapta. */
export function Textarea({ className, size = 'default', ...props }: ComponentProps<'textarea'> & InputVariants) {
  return (
    <textarea
      data-slot="textarea"
      data-size={size}
      className={cn(
        inputVariants({ size }),
        size === 'default' && 'tw:min-h-[calc(1.45em+0.625rem+2px)]',
        'tw:aria-invalid:bg-position-[top_calc(0.3625em+0.15625rem)_right_calc(0.3625em+0.15625rem)]',
        className,
      )}
      {...props}
    />
  )
}
