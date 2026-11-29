import { useRef } from 'react'
import { useFieldArray, useFormContext, useFormState, useWatch } from 'react-hook-form'
import { useGetApiShipmentsWebhooks, type CarrierChoices } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { Field, Section } from './field.tsx'
import { amountOf, controlProps, errorAt } from '../ui/form.ts'
import { blankOptions, type SettingsForm } from './settings-form.ts'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'

const innoship = 'innoship'

/**
 * Transportatorii: numele, prețul pe colet, integrarea și culoarea fiecăruia; la Innoship, cheia API (doar
 * administratorul o scrie; cea salvată nu se mai arată), locația, curierul și serviciul, plus adresa webhook-ului
 * prin care Innoship anunță stările. Un transportator nou are o cheie de pagină („nou:1”) până la salvare.
 */
export function Carriers({ shown, choices, canEdit }: { shown: boolean; choices: CarrierChoices; canEdit: boolean }) {
  const { control, register, getValues, setValue } = useFormContext<SettingsForm>()
  const { errors } = useFormState({ control })
  // keyName: cheia rândului e a formularului; `id` rămâne cheia transportatorului
  const { fields, append, remove } = useFieldArray({ control, name: 'carriers', keyName: 'key' })
  const carriers = useWatch({ control, name: 'carriers' })
  const added = useRef(0)
  const addButton = useRef<HTMLButtonElement>(null)
  const webhook = canEdit && carriers.some((carrier) => carrier.integration === innoship)
  const webhooks = useGetApiShipmentsWebhooks({ query: { enabled: webhook } })
  const colors = Array.from({ length: choices.colors }, (_, n) => n + 1)

  function add() {
    const used = new Set(getValues('carriers').map((carrier) => carrier.color))
    const color = colors.find((n) => !used.has(n)) ?? 1
    append(
      { id: `nou:${++added.current}`, name: '', perParcel: 0, integration: 'manual', color, options: blankOptions, apiKey: '' },
      { focusName: `carriers.${fields.length}.name` },
    )
  }

  function removeAt(index: number) {
    const all = getValues('carriers')
    if (all.length <= 1) return
    // zonele lui trec la primul transportator rămas
    const removed = all[index]!.id
    const first = all.find((_, i) => i !== index)!.id
    for (const [zone, id] of Object.entries(getValues('smallByZone'))) {
      if (id === removed) setValue(`smallByZone.${zone}`, first, { shouldDirty: true })
    }
    remove(index)
    addButton.current?.focus()
  }

  return (
    <Section
      id="transportatori"
      title="Transportatori"
      shown={shown}
      action={
        canEdit && (
          <Button type="button" variant="outline" size="sm" className="ms-auto" ref={addButton} onClick={add}>
            Adaugă transportator
          </Button>
        )
      }
    >
      <div className="app-card-body settings-carriers">
        <div className={errorAt(errors, 'carriers.root') ? 'invalid-feedback d-block' : 'invalid-feedback'} id="err-carriers" data-error="carriers">
          {errorAt(errors, 'carriers.root')}
        </div>
        {fields.map((row, index) => {
          const carrier = carriers[index] ?? row
          const path = (key: string) => `carriers.${index}.${key}` as const
          const field = (key: string) => ({ name: path(key), error: errorAt(errors, path(key)) })
          return (
            <div className="settings-carrier" key={row.key}>
              <div className="settings-carrier-fields settings-fields">
                <Field {...field('name')} label="Transportator">
                  <Input type="text" {...controlProps(path('name'), errors)} maxLength={60} required {...register(`carriers.${index}.name`)} />
                </Field>
                <Field {...field('perParcel')} label="Lei / colet">
                  <Input
                    type="number"
                    {...controlProps(path('perParcel'), errors)}
                    min="0"
                    step="0.1"
                    required
                    {...register(`carriers.${index}.perParcel`, { setValueAs: amountOf })}
                  />
                </Field>
                <div className="settings-carrier-integration">
                  <Field {...field('integration')} label="Integrare">
                    <NativeSelect {...controlProps(path('integration'), errors)} {...register(`carriers.${index}.integration`)}>
                      {Object.entries(choices.integrations).map(([id, label]) => (
                        <option key={id} value={id}>
                          {label}
                        </option>
                      ))}
                    </NativeSelect>
                  </Field>
                </div>
                <Field {...field('color')} label="Culoare">
                  <div className="settings-color">
                    <span className={`method-dot lane-carrier-${carrier.color}`} />
                    <NativeSelect {...controlProps(path('color'), errors)} {...register(`carriers.${index}.color`, { valueAsNumber: true })}>
                      {colors.map((color) => (
                        <option key={color} value={color}>
                          Culoarea {color}
                        </option>
                      ))}
                    </NativeSelect>
                  </div>
                </Field>
              </div>
              {carrier.integration === innoship && (
                <div className="settings-integration">
                  <h3>Conectare Innoship</h3>
                  <div className="settings-fields">
                    {canEdit && (
                      <Field {...field('apiKey')} label="Cheia API Innoship">
                        <Input
                          type="password"
                          {...controlProps(path('apiKey'), errors)}
                          autoComplete="new-password"
                          placeholder={choices.apiKeys[carrier.id] ? 'Salvată' : 'Din contul Innoship'}
                          {...register(`carriers.${index}.apiKey`)}
                        />
                      </Field>
                    )}
                    <Field {...field('options.location')} label="Locația (depozitul din Innoship)">
                      <Input type="text" {...controlProps(path('options.location'), errors)} {...register(`carriers.${index}.options.location`)} />
                    </Field>
                    <Field {...field('options.courierId')} label="Curier (opțional, id Innoship)">
                      <Input
                        type="number"
                        {...controlProps(path('options.courierId'), errors)}
                        min="1"
                        step="1"
                        placeholder="Innoship alege"
                        {...register(`carriers.${index}.options.courierId`, { setValueAs: amountOf })}
                      />
                    </Field>
                    <Field {...field('options.serviceId')} label="Serviciu">
                      <Input
                        type="number"
                        {...controlProps(path('options.serviceId'), errors)}
                        min="1"
                        step="1"
                        {...register(`carriers.${index}.options.serviceId`, { setValueAs: amountOf })}
                      />
                    </Field>
                  </div>
                </div>
              )}
              {canEdit && (
                <div className="settings-carrier-actions">
                  <Button
                    type="button"
                    variant="destructive"
                    size="sm"
                    aria-label={`Șterge transportatorul ${carrier.name || index + 1}`}
                    disabled={fields.length === 1}
                    onClick={() => removeAt(index)}
                  >
                    Șterge
                  </Button>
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
    </Section>
  )
}
