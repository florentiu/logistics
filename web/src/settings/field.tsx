import type { ReactNode } from 'react'

/** Un câmp din Setări: eticheta, controlul, mesajul erorii și explicația (id-urile: settings-draft.ts). */
export function Field({ name, label, help, error, children }: { name: string; label: string; help?: ReactNode; error?: string; children: ReactNode }) {
  return (
    <div>
      <label className="form-label" htmlFor={`f-${name}`} id={`f-${name}-label`}>
        {label}
      </label>
      {children}
      <div className="invalid-feedback" id={`err-${name}`} data-error={name}>
        {error}
      </div>
      {help && <div className="form-text">{help}</div>}
    </div>
  )
}
