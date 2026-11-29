import { cva, type VariantProps } from 'class-variance-authority'

/**
 * Clasele unui buton, în tema aplicației. Le pune `Button` și, pentru butoanele făcute direct în DOM
 * (popup-urile hărții), oricine are nevoie de ele.
 *
 * Stările: trecerea cu mouse-ul și focusul din tastatură arată la fel; apăsat (`:active`) sau ales
 * (`pressed:` din tailwind.css: comutator apăsat, meniu deschis, linkul paginii de acum) au culoarea
 * de accent; dezactivat e estompat. Culoarea textului e dată în fiecare stare, ca pe un link să nu fie a linkurilor.
 */
export const buttonVariants = cva(
  'tw:inline-block tw:cursor-pointer tw:rounded-md tw:border tw:text-center tw:align-middle tw:font-medium tw:select-none tw:transition-[color,background-color,border-color,box-shadow] tw:duration-150 tw:ease-[ease-in-out] tw:hover:no-underline tw:focus-visible:[outline:0] tw:disabled:pointer-events-none tw:disabled:opacity-65 tw:motion-reduce:transition-none',
  {
    variants: {
      variant: {
        default:
          'tw:border-primary tw:bg-primary tw:text-primary-foreground tw:hover:border-[color-mix(in_srgb,var(--primary)_86%,black)] tw:hover:bg-[color-mix(in_srgb,var(--primary)_86%,black)] tw:hover:text-primary-foreground tw:focus-visible:border-[color-mix(in_srgb,var(--primary)_86%,black)] tw:focus-visible:bg-[color-mix(in_srgb,var(--primary)_86%,black)] tw:focus-visible:text-primary-foreground tw:active:border-[color-mix(in_srgb,var(--primary)_76%,black)] tw:active:bg-[color-mix(in_srgb,var(--primary)_76%,black)] tw:active:text-primary-foreground tw:pressed:border-[color-mix(in_srgb,var(--primary)_76%,black)] tw:pressed:bg-[color-mix(in_srgb,var(--primary)_76%,black)] tw:disabled:border-primary tw:disabled:bg-primary',
        outline:
          'tw:border-input tw:bg-background tw:text-foreground tw:hover:border-muted-foreground tw:hover:bg-secondary tw:hover:text-foreground tw:focus-visible:border-muted-foreground tw:focus-visible:bg-secondary tw:focus-visible:text-foreground tw:active:border-primary tw:active:bg-primary tw:active:text-primary-foreground tw:pressed:border-primary tw:pressed:bg-primary tw:pressed:text-primary-foreground tw:disabled:border-border tw:disabled:bg-background tw:disabled:text-muted-foreground',
        destructive:
          'tw:border-[color-mix(in_srgb,var(--destructive)_45%,var(--background))] tw:bg-background tw:text-destructive tw:hover:border-destructive tw:hover:bg-destructive tw:hover:text-white tw:focus-visible:border-destructive tw:focus-visible:bg-destructive tw:focus-visible:text-white tw:active:border-destructive tw:active:bg-destructive tw:active:text-white tw:pressed:border-destructive tw:pressed:bg-destructive tw:pressed:text-white tw:disabled:border-[color-mix(in_srgb,var(--destructive)_45%,var(--background))] tw:disabled:bg-background tw:disabled:text-destructive',
        success:
          'tw:border-success tw:bg-success tw:text-white tw:hover:border-[color-mix(in_srgb,var(--success)_85%,black)] tw:hover:bg-[color-mix(in_srgb,var(--success)_85%,black)] tw:hover:text-white tw:focus-visible:border-[color-mix(in_srgb,var(--success)_85%,black)] tw:focus-visible:bg-[color-mix(in_srgb,var(--success)_85%,black)] tw:focus-visible:text-white tw:active:border-[color-mix(in_srgb,var(--success)_75%,black)] tw:active:bg-[color-mix(in_srgb,var(--success)_75%,black)] tw:active:text-white tw:pressed:border-[color-mix(in_srgb,var(--success)_75%,black)] tw:pressed:bg-[color-mix(in_srgb,var(--success)_75%,black)] tw:disabled:border-success tw:disabled:bg-success',
        secondary:
          'tw:border-secondary tw:bg-secondary tw:text-secondary-foreground tw:hover:border-[color-mix(in_srgb,var(--secondary)_85%,black)] tw:hover:bg-[color-mix(in_srgb,var(--secondary)_85%,black)] tw:hover:text-secondary-foreground tw:focus-visible:border-[color-mix(in_srgb,var(--secondary)_85%,black)] tw:focus-visible:bg-[color-mix(in_srgb,var(--secondary)_85%,black)] tw:focus-visible:text-secondary-foreground tw:active:border-[color-mix(in_srgb,var(--secondary)_80%,black)] tw:active:bg-[color-mix(in_srgb,var(--secondary)_80%,black)] tw:active:text-secondary-foreground',
        ghost: 'tw:border-transparent tw:bg-transparent tw:text-foreground',
        link: 'tw:border-transparent tw:bg-transparent tw:text-foreground tw:underline tw:decoration-1 tw:underline-offset-2 tw:hover:text-foreground tw:hover:underline tw:hover:decoration-auto tw:focus-visible:text-foreground tw:focus-visible:decoration-auto tw:active:text-foreground tw:disabled:text-muted-foreground',
      },
      size: {
        default: 'tw:px-2.5 tw:py-1.25 tw:text-[0.8125rem]/[1.45]',
        sm: 'tw:px-2 tw:py-0.75 tw:text-[0.75rem]/[1.45]',
      },
    },
    defaultVariants: { variant: 'default', size: 'default' },
  },
)

export type ButtonVariants = VariantProps<typeof buttonVariants>
