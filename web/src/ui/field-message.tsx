import type { FieldErrors, FieldValues } from 'react-hook-form'
import { errorAt } from './form.ts'

/** Mesajul erorii câmpului de la `path`, sub el; id-ul îl leagă de câmp (controlProps, cu același `scope`). */
export function FieldMessage<T extends FieldValues>({ path, errors, scope = '' }: { path: string; errors: FieldErrors<T>; scope?: string }) {
  const message = errorAt(errors, path)
  return message ? (
    <small className="invalid-feedback" id={`err-${scope}${path}`}>
      {message}
    </small>
  ) : null
}
