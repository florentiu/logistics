import type { ReactNode } from 'react'

/** Un câmp din Setări: eticheta, controlul, mesajul erorii (doar cu o eroare) și explicația (id-urile: settings-form.ts). */
export function Field({ name, label, help, error, children }: { name: string; label: string; help?: ReactNode; error?: string; children: ReactNode }) {
  return (
    <div>
      <label className="form-label" htmlFor={`f-${name}`} id={`f-${name}-label`}>
        {label}
      </label>
      {children}
      <div className={error ? 'invalid-feedback d-block' : 'invalid-feedback'} id={`err-${name}`} data-error={name}>
        {error}
      </div>
      {help && <div className="form-text">{help}</div>}
    </div>
  )
}

/** O secțiune din Setări; se vede doar cea aleasă. */
export function Section({ id, title, shown, action, children }: { id: string; title: string; shown: boolean; action?: ReactNode; children: ReactNode }) {
  return (
    <section className="app-card" id={`settings-${id}`} aria-labelledby={`heading-${id}`} hidden={!shown}>
      <header className="app-card-head">
        <h2 id={`heading-${id}`} tabIndex={-1}>
          {title}
        </h2>
        {action}
      </header>
      {children}
    </section>
  )
}
