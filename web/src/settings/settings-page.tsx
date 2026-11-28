import { zodResolver } from '@hookform/resolvers/zod'
import { useQueryClient } from '@tanstack/react-query'
import { useBlocker } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useRef, useState } from 'react'
import { flushSync } from 'react-dom'
import { Controller, FormProvider, useForm, useWatch, type FieldPath } from 'react-hook-form'
import {
  getGetApiSettingsQueryKey,
  useDeleteApiSettings,
  useGetApiSettingsSuspense,
  usePutApiSettings,
  type SettingsResponse,
  type VehicleResponse,
} from '../api/generated.ts'
import { ApiError } from '../api/http.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { amountOf, controlProps, errorAt } from '../ui/form.ts'
import { count, formatDecimal } from '../ui/format.ts'
import { TimeField } from '../ui/time-field.tsx'
import { Field, Section } from './field.tsx'
import { Carriers } from './settings-carriers.tsx'
import { draftOf, errorPaths, formPath, settingsSchema, type SettingsForm, type SettingsValues } from './settings-form.ts'

const sections = [
  { id: 'program', title: 'Program și depozit' },
  { id: 'firma', title: 'Firmă' },
  { id: 'reguli', title: 'Reguli de planificare' },
  { id: 'transportatori', title: 'Transportatori' },
  { id: 'zone', title: 'Transport pe zone' },
  { id: 'flota', title: 'Vehiculele flotei' },
] as const

type SectionId = (typeof sections)[number]['id']

type RuleField = 'bigParcels' | 'bigM3' | 'maxRouteKm' | 'maxDetourKm' | 'maxDetourBigKm' | 'costPerKm'

const programFields: string[] = ['cutoff', 'planningEnd', 'depot', 'rotation']
const ruleFields: string[] = ['bigParcels', 'bigM3', 'maxRouteKm', 'maxDetourKm', 'maxDetourBigKm', 'costPerKm'] satisfies RuleField[]

/** Secțiunea în care stă câmpul de la o cale din formular (una necunoscută nu are). */
function sectionOf(path: string): SectionId | undefined {
  const [head] = path.split('.')
  if (programFields.includes(head!)) return 'program'
  if (head === 'company') return 'firma'
  if (ruleFields.includes(head!)) return 'reguli'
  if (head === 'carriers') return 'transportatori'
  if (head === 'smallByZone') return 'zone'
  return undefined
}

/** Erorile pe câmpuri ale unui răspuns 422 (`errors` din ProblemDetails: cheie → mesaje): calea din formular → primul mesaj. */
function serverErrors(error: unknown): Record<string, string> {
  const problem = error instanceof ApiError ? error.problem : undefined
  const errors = typeof problem === 'object' && problem !== null && 'errors' in problem ? problem.errors : undefined
  if (typeof errors !== 'object' || errors === null) return {}
  return Object.fromEntries(Object.entries(errors).map(([key, messages]) => [formPath(key), String(Array.isArray(messages) ? messages[0] : messages)]))
}

const vehicle = createColumnHelper<ListFeatures, VehicleResponse>()
const meters = (centimeters: number) => formatDecimal(centimeters / 100, 2)
const fleetColumns = vehicle.columns([
  vehicle.accessor('plate', {
    header: 'Mașină',
    cell: ({ row: { original } }) => (
      <>
        <strong className="mono">{original.plate}</strong>
        <span className="d-block small text-body-secondary">{original.type}</span>
      </>
    ),
  }),
  vehicle.accessor(({ cargo }) => (cargo.l * cargo.w * cargo.h) / 1e6, {
    id: 'volume',
    header: 'Volum',
    meta: { className: 'num' },
    cell: (info) => `${formatDecimal(info.getValue(), 1)} m³`,
  }),
  vehicle.display({
    id: 'space',
    header: 'Spațiu (L × l × h)',
    meta: { className: 'num' },
    cell: ({ row: { original } }) => `${meters(original.cargo.l)} × ${meters(original.cargo.w)} × ${meters(original.cargo.h)} m`,
  }),
])

/**
 * Setări: programul și depozitul, firma (expeditorul de pe foi), regulile planificării, transportatorii, cine duce
 * comenzile mici din fiecare zonă și vehiculele flotei, pe secțiuni. Le vede oricine e în cont; le schimbă doar
 * administratorul. Erorile apar pe câmpuri (ale formularului pe loc, ale serverului la salvare), cu câte are
 * fiecare secțiune.
 */
export function SettingsPage() {
  const { data } = useGetApiSettingsSuspense()
  const client = useQueryClient()
  // prin mutații: la 401 duc la login, iar după ele datele aplicației se citesc din nou (main.tsx)
  const { mutateAsync: put } = usePutApiSettings()
  const { mutateAsync: remove } = useDeleteApiSettings()
  const form = useForm<SettingsForm, unknown, SettingsValues>({
    resolver: zodResolver(settingsSchema),
    defaultValues: draftOf(data.settings),
    shouldFocusError: false, // focusul îl pune showFirstError, după ce arată secțiunea erorii
  })
  const { control, register, handleSubmit, reset, setError, formState } = form
  const { errors, isDirty } = formState
  const [depot, rotationKey, carriers] = useWatch({ control, name: ['depot', 'rotation', 'carriers'] })
  const [shown, setShown] = useState<SectionId>('program')
  // salvarea în curs e a paginii: câmpurile se deschid înainte ca focusul să caute prima eroare a serverului
  const [pending, setPending] = useState(false)
  const [notice, setNotice] = useState('')
  const editor = useRef<HTMLDivElement>(null)
  const { canEdit } = data
  const paths = errorPaths(errors)
  const errorsIn = new Map<SectionId, number>()
  for (const path of paths) {
    const section = sectionOf(path)
    if (section) errorsIn.set(section, (errorsIn.get(section) ?? 0) + 1)
  }
  const problem = errors.root?.server?.message ?? (paths.length > 0 ? 'Verifică valorile marcate.' : undefined)

  useBlocker({
    shouldBlockFn: () => !window.confirm('Ai modificări nesalvate la setări. Pleci fără să le salvezi?'),
    enableBeforeUnload: isDirty,
    disabled: !isDirty,
  })

  function show(section: SectionId) {
    setShown(section)
    if (editor.current) editor.current.scrollTop = 0
  }

  /** Arată secțiunea primei erori și pune focusul pe câmpul ei (sau pe titlul secțiunii). */
  function showFirstError(paths: string[]) {
    const path = paths.find((name) => sectionOf(name))
    if (!path) return
    const section = sectionOf(path)!
    flushSync(() => show(section))
    ;(document.getElementById(`f-${path}`) ?? document.getElementById(`heading-${section}`))?.focus()
  }

  async function run(request: () => Promise<SettingsResponse>, done: string) {
    setPending(true)
    let result: SettingsResponse
    try {
      result = await request()
    } catch (error) {
      flushSync(() => setPending(false))
      const fields = serverErrors(error)
      for (const [path, message] of Object.entries(fields)) setError(path as FieldPath<SettingsForm>, { type: 'server', message })
      setError('root.server', { type: 'server', message: error instanceof Error ? error.message : String(error) })
      showFirstError(Object.keys(fields))
      return
    }
    setPending(false)
    reset(draftOf(result.settings))
    setNotice(done)
    client.setQueryData(getGetApiSettingsQueryKey(), result)
  }

  async function save(values: SettingsValues) {
    if (canEdit && !pending && isDirty) await run(() => put({ data: values }), 'Setările au fost salvate.')
  }

  function restoreDefaults() {
    if (canEdit && !pending && window.confirm('Revii la valorile implicite pentru setările firmei?')) {
      void run(() => remove(), 'Valorile implicite au fost restaurate.')
    }
  }

  const field = (name: string) => ({ name, error: errorAt(errors, name) })
  const number = (key: RuleField, step = '1') => (
    <input type="number" {...controlProps(key, errors)} min="0" step={step} required {...register(key, { setValueAs: amountOf })} />
  )
  const company = (key: keyof SettingsForm['company'], extra: { required?: boolean; inputMode?: 'numeric' } = {}) => (
    <input type="text" {...controlProps(`company.${key}`, errors)} {...extra} {...register(`company.${key}`)} />
  )
  const time = (key: 'cutoff' | 'planningEnd', label: string) => (
    <Controller
      control={control}
      name={key}
      render={({ field: { value, onChange }, fieldState: { error } }) => (
        <TimeField id={`f-${key}`} label={label} value={value} invalid={Boolean(error)} describedBy={error ? `err-${key}` : undefined} onChange={onChange} />
      )}
    />
  )
  const rotation = data.rotations.find((rule) => rule.key === rotationKey)

  return (
    <FormProvider {...form}>
      <title>Setări · Logistics</title>
      {!canEdit && <div className="alert alert-info small">Setările le poate schimba doar un administrator.</div>}
      <form className="settings-page" data-can-edit={canEdit ? 'true' : 'false'} noValidate onSubmit={(event) => void handleSubmit(save, (invalid) => showFirstError(errorPaths(invalid)))(event)}>
        <div className="settings-errors alert alert-danger" hidden={!problem}>
          <span role="alert">{problem && `${problem}${paths.length > 1 ? ` ${count(paths.length, 'eroare', 'erori')}.` : ''}`}</span>
          {errorsIn.size > 0 && (
            <button type="button" className="btn btn-sm btn-outline-danger" onClick={() => showFirstError(paths)}>
              Vezi prima eroare
            </button>
          )}
        </div>
        <div className="settings-layout">
          <nav className="settings-nav app-card" aria-label="Secțiuni setări">
            {sections.map(({ id, title }) => (
              <button key={id} type="button" aria-controls={`settings-${id}`} aria-current={id === shown ? 'true' : undefined} onClick={() => show(id)}>
                <span>{title}</span>
                {errorsIn.has(id) && <span className="settings-nav-count mono">{count(errorsIn.get(id)!, 'eroare', 'erori')}</span>}
              </button>
            ))}
          </nav>
          <div className="settings-picker list-filter">
            <label htmlFor="settings-section">Secțiune</label>
            <select className="form-select form-select-sm" id="settings-section" value={shown} onChange={(event) => show(event.target.value as SectionId)}>
              {sections.map(({ id, title }) => (
                <option key={id} value={id}>
                  {errorsIn.has(id) ? `${title} · ${count(errorsIn.get(id)!, 'eroare', 'erori')}` : title}
                </option>
              ))}
            </select>
          </div>
          <div className="settings-editor" ref={editor}>
            <fieldset disabled={!canEdit || pending}>
              <div className="settings-grid">
                <Section id="program" title="Program și depozit" shown={shown === 'program'}>
                  <div className="app-card-body settings-fields">
                    <Field {...field('cutoff')} label="Ora limită pentru comenzi" help="Comenzile primite după această oră intră în planul de mâine.">
                      {time('cutoff', 'Ora limită pentru comenzi')}
                    </Field>
                    <Field {...field('planningEnd')} label="Planul se confirmă până la">
                      {time('planningEnd', 'Planul se confirmă până la')}
                    </Field>
                    <Field {...field('depot')} label="Depozit (de unde pleacă mașinile)">
                      <select {...controlProps('depot', errors, 'form-select')} {...register('depot')}>
                        {data.cities.map((city) => (
                          <option key={city}>{city}</option>
                        ))}
                      </select>
                    </Field>
                    <Field
                      {...field('rotation')}
                      label="Rotația stocului"
                      help={`Din ce lot și de pe ce raft se culege întâi, pentru produsele fără o regulă pe fișă (Depozit → Produse). ${rotation?.description ?? ''}`}
                    >
                      <select {...controlProps('rotation', errors, 'form-select')} {...register('rotation')}>
                        {data.rotations.map((rule) => (
                          <option key={rule.key} value={rule.key}>
                            {rule.title}
                          </option>
                        ))}
                      </select>
                    </Field>
                  </div>
                </Section>
                <Section id="firma" title="Firmă" shown={shown === 'firma'}>
                  <div className="app-card-body settings-fields">
                    <Field {...field('company.name')} label="Denumirea firmei">
                      {company('name', { required: true })}
                    </Field>
                    <Field {...field('company.cui')} label="CUI (fără RO)" help="Apare la expeditor, pe foile coletelor.">
                      {company('cui', { inputMode: 'numeric' })}
                    </Field>
                    <Field {...field('company.street')} label="Strada depozitului" help={`Locul de plecare este ${depot}.`}>
                      {company('street')}
                    </Field>
                    <Field {...field('company.number')} label="Număr">
                      {company('number')}
                    </Field>
                    <Field {...field('company.postalCode')} label="Cod poștal">
                      {company('postalCode', { inputMode: 'numeric' })}
                    </Field>
                  </div>
                </Section>
                <Section id="reguli" title="Reguli de planificare" shown={shown === 'reguli'}>
                  <div className="app-card-body settings-fields">
                    <Field {...field('bigParcels')} label="Comandă mare de la (cutii)" help="Comenzile cu palet sunt mereu mari.">
                      {number('bigParcels')}
                    </Field>
                    <Field {...field('bigM3')} label="Comandă mare de la (m³)">
                      {number('bigM3', '0.1')}
                    </Field>
                    <Field {...field('maxRouteKm')} label="Cursă maximă pe zi, dus-întors (km)" help="Mutările manuale pot depăși limita, cu avertisment.">
                      {number('maxRouteKm')}
                    </Field>
                    <Field {...field('maxDetourBigKm')} label="Ocol maxim pentru o comandă mare (km)">
                      {number('maxDetourBigKm')}
                    </Field>
                    <Field {...field('maxDetourKm')} label="Ocol maxim pentru colete mici (km)" help="Coletele mici aflate pe traseu pot pleca cu flota proprie.">
                      {number('maxDetourKm')}
                    </Field>
                    <Field {...field('costPerKm')} label="Cost pe km (lei)">
                      {number('costPerKm', '0.1')}
                    </Field>
                  </div>
                </Section>
                <Carriers shown={shown === 'transportatori'} choices={data.carrier} canEdit={canEdit} />
                <Section id="zone" title="Transport pe zone" shown={shown === 'zone'}>
                  <div className="app-card-body settings-fields">
                    {Object.entries(data.zones).map(([zone, name]) => (
                      <Field key={zone} {...field(`smallByZone.${zone}`)} label={name}>
                        <select {...controlProps(`smallByZone.${zone}`, errors, 'form-select')} {...register(`smallByZone.${zone}`)}>
                          {carriers.map((carrier) => (
                            <option key={carrier.id} value={carrier.id}>
                              {carrier.name || 'Transportator fără nume'}
                            </option>
                          ))}
                        </select>
                      </Field>
                    ))}
                  </div>
                </Section>
                <Section id="flota" title="Vehiculele flotei" shown={shown === 'flota'}>
                  <DataTable
                    regionClassName="table-scroll"
                    tableClassName="table app-table settings-fleet align-middle"
                    columns={fleetColumns}
                    data={data.fleet}
                    rowId={(row) => row.id}
                    label="Vehiculele flotei"
                    empty="Nu sunt vehicule în flotă."
                  />
                </Section>
              </div>
            </fieldset>
          </div>
        </div>
        {canEdit && (
          <footer className="settings-actions app-card">
            <span role="status">{pending ? 'Se salvează…' : isDirty ? 'Modificări nesalvate' : notice}</span>
            <button type="button" className="btn btn-sm btn-outline-secondary" disabled={pending} onClick={restoreDefaults}>
              Valori implicite
            </button>
            <button type="submit" className="btn btn-sm btn-primary" disabled={pending || !isDirty}>
              Salvează
            </button>
          </footer>
        )}
      </form>
    </FormProvider>
  )
}
