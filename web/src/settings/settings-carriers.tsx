import { useGetApiShipmentsWebhooks, type CarrierChoices, type CarrierOptionsDocument } from '../api/generated.ts'
import { Field } from './field.tsx'
import { amount, control, type DraftCarrier, type FieldErrors } from './settings-draft.ts'

const innoship = 'innoship'

type Props = {
  carriers: DraftCarrier[]
  choices: CarrierChoices
  canEdit: boolean
  errors: FieldErrors
  /** Schimbarea unui transportator; `field` e câmpul schimbat („name”, „options.location”). */
  onChange: (index: number, patch: Partial<DraftCarrier>, field: string) => void
  onRemove: (index: number) => void
}

/**
 * Transportatorii: numele, prețul pe colet, integrarea și culoarea fiecăruia; la Innoship, cheia API (doar
 * administratorul o scrie; cea salvată nu se mai arată), locația, curierul și serviciul, plus adresa webhook-ului
 * prin care Innoship anunță stările.
 */
export function Carriers({ carriers, choices, canEdit, errors, onChange, onRemove }: Props) {
  const webhook = canEdit && carriers.some((carrier) => carrier.integration === innoship)
  const webhooks = useGetApiShipmentsWebhooks({ query: { enabled: webhook } })
  const colors = Array.from({ length: choices.colors }, (_, n) => n + 1)

  return (
    <div className="app-card-body settings-carriers">
      <div className="invalid-feedback" id="err-carriers" data-error="carriers">
        {errors.carriers}
      </div>
      {carriers.map((carrier, index) => {
        const prefix = `carriers[${index}]`
        const field = (key: string) => `${prefix}.${key}`
        const change = (key: string, patch: Partial<DraftCarrier>) => onChange(index, patch, key)
        const changeOptions = (key: keyof CarrierOptionsDocument, value: CarrierOptionsDocument[typeof key]) =>
          change(`options.${key}`, { options: { ...carrier.options, [key]: value } })
        return (
          <div className="settings-carrier" key={carrier.id}>
            <div className="settings-carrier-fields settings-fields">
              <Field name={field('name')} label="Transportator" error={errors[field('name')]}>
                <input
                  type="text"
                  {...control(field('name'), errors)}
                  maxLength={60}
                  required
                  value={carrier.name}
                  onChange={(event) => change('name', { name: event.target.value })}
                />
              </Field>
              <Field name={field('perParcel')} label="Lei / colet" error={errors[field('perParcel')]}>
                <input
                  type="number"
                  {...control(field('perParcel'), errors)}
                  min="0"
                  step="0.1"
                  required
                  value={carrier.perParcel ?? ''}
                  onChange={(event) => change('perParcel', { perParcel: amount(event.target.value) })}
                />
              </Field>
              <div className="settings-carrier-integration">
                <Field name={field('integration')} label="Integrare" error={errors[field('integration')]}>
                  <select
                    {...control(field('integration'), errors, 'form-select')}
                    value={carrier.integration}
                    onChange={(event) => change('integration', { integration: event.target.value })}
                  >
                    {Object.entries(choices.integrations).map(([id, label]) => (
                      <option key={id} value={id}>
                        {label}
                      </option>
                    ))}
                  </select>
                </Field>
              </div>
              <Field name={field('color')} label="Culoare" error={errors[field('color')]}>
                <div className="settings-color">
                  <span className={`method-dot lane-carrier-${carrier.color}`} />
                  <select
                    {...control(field('color'), errors, 'form-select')}
                    value={carrier.color}
                    onChange={(event) => change('color', { color: Number(event.target.value) })}
                  >
                    {colors.map((color) => (
                      <option key={color} value={color}>
                        Culoarea {color}
                      </option>
                    ))}
                  </select>
                </div>
              </Field>
            </div>
            {carrier.integration === innoship && (
              <div className="settings-integration">
                <h3>Conectare Innoship</h3>
                <div className="settings-fields">
                  {canEdit && (
                    <Field name={field('apiKey')} label="Cheia API Innoship" error={errors[field('apiKey')]}>
                      <input
                        type="password"
                        {...control(field('apiKey'), errors)}
                        autoComplete="new-password"
                        placeholder={choices.apiKeys[carrier.id] ? 'Salvată' : 'Din contul Innoship'}
                        value={carrier.apiKey ?? ''}
                        onChange={(event) => change('apiKey', { apiKey: event.target.value })}
                      />
                    </Field>
                  )}
                  <Field name={field('options.location')} label="Locația (depozitul din Innoship)" error={errors[field('options.location')]}>
                    <input
                      type="text"
                      {...control(field('options.location'), errors)}
                      value={carrier.options.location}
                      onChange={(event) => changeOptions('location', event.target.value)}
                    />
                  </Field>
                  <Field name={field('options.courierId')} label="Curier (opțional, id Innoship)" error={errors[field('options.courierId')]}>
                    <input
                      type="number"
                      {...control(field('options.courierId'), errors)}
                      min="1"
                      step="1"
                      placeholder="Innoship alege"
                      value={carrier.options.courierId ?? ''}
                      onChange={(event) => changeOptions('courierId', amount(event.target.value))}
                    />
                  </Field>
                  <Field name={field('options.serviceId')} label="Serviciu" error={errors[field('options.serviceId')]}>
                    <input
                      type="number"
                      {...control(field('options.serviceId'), errors)}
                      min="1"
                      step="1"
                      value={carrier.options.serviceId ?? ''}
                      onChange={(event) => changeOptions('serviceId', amount(event.target.value))}
                    />
                  </Field>
                </div>
              </div>
            )}
            {canEdit && (
              <div className="settings-carrier-actions">
                <button
                  type="button"
                  className="btn btn-sm btn-outline-danger"
                  aria-label={`Șterge transportatorul ${carrier.name || index + 1}`}
                  disabled={carriers.length === 1}
                  onClick={() => onRemove(index)}
                >
                  Șterge
                </button>
              </div>
            )}
          </div>
        )
      })}
      {webhook && webhooks.data && (
        <div className="form-text">
          Adresă webhook pentru actualizarea stărilor în Innoship <code className="user-select-all">{webhooks.data.innoship}</code>
        </div>
      )}
    </div>
  )
}
