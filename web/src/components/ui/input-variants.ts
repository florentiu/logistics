import { cva, type VariantProps } from 'class-variance-authority'

/**
 * Clasele unui câmp, în tema aplicației: `Input`, `Textarea` și butoanele care arată ca un câmp (câmpurile de
 * dată și de oră).
 *
 * Stările: trecerea cu mouse-ul închide marginea; cu focus, marginea e închisă, cu contur; dezactivat are
 * fundalul gri; cu eroare (`aria-invalid`), marginea e roșie și semnul de eroare stă în dreapta.
 * Câmpurile de dată și de fișier au aici și potrivirile părților lor din browser.
 */
export const inputVariants = cva(
  'tw:block tw:w-full tw:appearance-none tw:rounded-md tw:border tw:border-input tw:bg-background tw:bg-clip-padding tw:font-normal tw:text-foreground tw:transition-[border-color,box-shadow] tw:duration-150 tw:ease-[ease-in-out] tw:motion-reduce:transition-none tw:placeholder:text-muted-foreground tw:placeholder:opacity-100 tw:hover:border-muted-foreground tw:focus:border-foreground tw:focus:bg-background tw:focus:text-foreground tw:focus:shadow-none tw:focus:outline-2 tw:focus:outline-offset-0 tw:focus:outline-ring tw:disabled:bg-secondary tw:disabled:text-(--app-ink-2) tw:disabled:opacity-100 tw:aria-invalid:border-destructive tw:aria-invalid:bg-(image:--field-invalid) tw:aria-invalid:bg-size-[calc(0.725em+0.3125rem)_calc(0.725em+0.3125rem)] tw:aria-invalid:bg-position-[right_calc(0.3625em+0.15625rem)_center] tw:aria-invalid:bg-no-repeat tw:aria-invalid:pr-[calc(1.45em+0.625rem)] tw:aria-invalid:focus:border-destructive tw:aria-invalid:focus:shadow-[0_0_0_0.25rem_color-mix(in_srgb,var(--destructive)_25%,transparent)] tw:[&::-webkit-date-and-time-value]:m-0 tw:[&::-webkit-date-and-time-value]:h-[1.45em] tw:[&::-webkit-date-and-time-value]:min-w-[85px] tw:[&::-webkit-datetime-edit]:block tw:[&::-webkit-datetime-edit]:p-0 tw:[&[type=file]]:overflow-hidden tw:[&[type=file]:not(:disabled):not([readonly])]:cursor-pointer tw:file:pointer-events-none tw:file:rounded-none tw:file:border-0 tw:file:border-e tw:file:border-solid tw:file:border-[inherit] tw:file:bg-secondary tw:file:text-foreground tw:file:transition-[color,background-color,border-color,box-shadow] tw:file:duration-150 tw:file:ease-[ease-in-out] tw:motion-reduce:file:transition-none',
  {
    variants: {
      size: {
        default:
          'tw:px-2.5 tw:py-1.25 tw:text-[0.8125rem]/[1.45] tw:file:-mx-2.5 tw:file:-my-1.25 tw:file:me-2.5 tw:file:px-2.5 tw:file:py-1.25',
        sm: 'tw:min-h-[calc(1.45em+0.375rem+2px)] tw:px-2 tw:py-0.75 tw:text-[0.75rem]/[1.45] tw:file:-mx-2 tw:file:-my-0.75 tw:file:me-2 tw:file:px-2 tw:file:py-0.75',
      },
    },
    defaultVariants: { size: 'default' },
  },
)

/** Clasele unei liste (`NativeSelect`): ca un câmp, cu săgeata în dreapta; cu eroare, semnul stă lângă săgeată. */
export const selectVariants = cva(
  'tw:block tw:w-full tw:appearance-none tw:rounded-md tw:border tw:border-input tw:bg-background tw:bg-(image:--field-chevron) tw:bg-size-[16px_12px] tw:bg-position-[right_0.625rem_center] tw:bg-no-repeat tw:font-normal tw:text-foreground tw:transition-[border-color,box-shadow] tw:duration-150 tw:ease-[ease-in-out] tw:motion-reduce:transition-none tw:hover:border-muted-foreground tw:focus:border-foreground tw:focus:bg-background tw:focus:text-foreground tw:focus:shadow-none tw:focus:outline-2 tw:focus:outline-offset-0 tw:focus:outline-ring tw:disabled:bg-secondary tw:disabled:text-(--app-ink-2) tw:aria-invalid:border-destructive tw:aria-invalid:bg-[image:var(--field-chevron),var(--field-invalid)] tw:aria-invalid:bg-size-[16px_12px,calc(0.725em+0.3125rem)_calc(0.725em+0.3125rem)] tw:aria-invalid:bg-position-[right_0.625rem_center,center_right_1.875rem] tw:aria-invalid:pr-13.75 tw:[&:-moz-focusring]:text-transparent tw:[&:-moz-focusring]:[text-shadow:0_0_0_var(--foreground)] tw:aria-invalid:focus:border-destructive tw:aria-invalid:focus:shadow-[0_0_0_0.25rem_color-mix(in_srgb,var(--destructive)_25%,transparent)]',
  {
    variants: {
      size: {
        default: 'tw:py-1.25 tw:pr-7.5 tw:pl-2.5 tw:text-[0.8125rem]/[1.45]',
        sm: 'tw:py-0.75 tw:pr-7.5 tw:pl-2 tw:text-[0.75rem]/[1.45]',
      },
    },
    defaultVariants: { size: 'default' },
  },
)

export type InputVariants = VariantProps<typeof inputVariants>
