import { get, type FieldError, type FieldErrors, type FieldValues } from 'react-hook-form'
import { ApiError } from '../api/http.ts'

// Ce au în comun formularele (React Hook Form, cu schemă zod).

/** Erorile pe câmpuri ale unui refuz al serverului (422, `errors` din ProblemDetails: cheie → mesaje): cheia → primul mesaj. */
export function fieldErrorsOf(error: unknown): Record<string, string> {
  const problem = error instanceof ApiError ? error.problem : undefined
  const errors = typeof problem === 'object' && problem !== null && 'errors' in problem ? problem.errors : undefined
  if (typeof errors !== 'object' || errors === null) return {}
  return Object.fromEntries(Object.entries(errors).map(([key, messages]) => [key, String(Array.isArray(messages) ? messages[0] : messages)]))
}

/** Valoarea unui câmp numeric: unul gol e null, nu 0. */
export const amountOf = (value: unknown) => (value === '' || value === null ? null : Number(value))

/** Mesajul erorii câmpului de la `path`. */
export const errorAt = <T extends FieldValues>(errors: FieldErrors<T>, path: string) => (get(errors, path) as FieldError | undefined)?.message

/** Are cel mult 3 zecimale (cât păstrează serverul la cantități, Quantities.Decimals). */
export const exactQuantity = (value: number) => Math.abs(Math.round(value * 1000) - value * 1000) < 1e-6

/**
 * Atributele controlului câmpului de la `path`: id-ul (f-…) și, cu eroare, marcajul ei și legătura cu mesajul
 * (err-…). Cu mai multe formulare pe pagină, `scope` le ține id-urile deosebite.
 */
export function controlProps<T extends FieldValues>(path: string, errors: FieldErrors<T>, className = 'form-control', scope = '') {
  const error = errorAt(errors, path)
  return {
    id: `f-${scope}${path}`,
    className: error ? `${className} is-invalid` : className,
    'aria-invalid': error ? true : undefined,
    'aria-describedby': error ? `err-${scope}${path}` : undefined,
  }
}
