import type { FieldErrors, FieldValues } from 'react-hook-form'
import { errorAt } from './form.ts'

/**
 * Mesajul erorii câmpului de la `path`, sub el; id-ul îl leagă de câmp (controlProps, cu același `scope`). Apare
 * doar cu o eroare, deci se vede oricare ar fi câmpul (și sub un grup de opțiuni).
 */
export function FieldMessage<T extends FieldValues>({ path, errors, scope = '' }: { path: string; errors: FieldErrors<T>; scope?: string }) {
  const message = errorAt(errors, path)
  return message ? (
    <small className="invalid-feedback d-block" id={`err-${scope}${path}`}>
      {message}
    </small>
  ) : null
}
