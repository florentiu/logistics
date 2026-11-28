import { useQueryClient } from '@tanstack/react-query'
import { useBlocker } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useRef, useState, type FormEvent, type ReactNode } from 'react'
import { flushSync } from 'react-dom'
import {
  deleteApiSettings,
  getGetApiSettingsQueryKey,
  putApiSettings,
  useGetApiSettingsSuspense,
  type SettingsResponse,
  type VehicleResponse,
} from '../api/generated.ts'
import { ApiError } from '../api/http.ts'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { count, formatDecimal } from '../ui/format.ts'
import { TimeField } from '../ui/time-field.tsx'
import { Field } from './field.tsx'
import { Carriers } from './settings-carriers.tsx'
import { amount, blankOptions, control, draftOf, type Draft, type DraftCarrier, type FieldErrors } from './settings-draft.ts'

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

/** Secțiunea în care stă câmpul unei erori (unul necunoscut nu are). */
function sectionOf(field: string): SectionId | undefined {
  if (programFields.includes(field)) return 'program'
  if (field.startsWith('company.')) return 'firma'
  if (ruleFields.includes(field)) return 'reguli'
  if (field === 'carriers' || field.startsWith('carriers[')) return 'transportatori'
  if (field.startsWith('smallByZone[')) return 'zone'
  return undefined
}

const carrierFields = (field: string) => field === 'carriers' || field.startsWith('carriers[') || field.startsWith('smallByZone[')

/** Erorile pe câmpuri ale unui răspuns 422 (`errors` din ProblemDetails: câmp → mesaje), câte un mesaj pe câmp. */
function fieldErrors(error: unknown): FieldErrors {
  const problem = error instanceof ApiError ? error.problem : undefined
  const errors = typeof problem === 'object' && problem !== null && 'errors' in problem ? problem.errors : undefined
  if (typeof errors !== 'object' || errors === null) return {}
  return Object.fromEntries(Object.entries(errors).map(([field, messages]) => [field, String(Array.isArray(messages) ? messages[0] : messages)]))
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

function Section({ id, title, shown, action, children }: { id: SectionId; title: string; shown: boolean; action?: ReactNode; children: ReactNode }) {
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

/**
 * Setări: programul și depozitul, firma (expeditorul de pe foi), regulile planificării, transportatorii, cine duce
 * comenzile mici din fiecare zonă și vehiculele flotei, pe secțiuni. Le vede oricine e în cont; le schimbă doar
 * administratorul. Erorile de la salvare apar pe câmpuri, cu câte are fiecare secțiune.
 */
export function SettingsPage() {
  const { data } = useGetApiSettingsSuspense()
  const client = useQueryClient()
  // documentul salvat, cel din formular și salvarea în curs: răspunsul le schimbă odată, ca focusul să găsească
  // prima eroare cu câmpurile deja deschise, iar după salvare formularul să nu pară nici o clipă nesalvat
  const [saved, setSaved] = useState(() => draftOf(data.settings))
  const [draft, setDraft] = useState(saved)
  const [pending, setPending] = useState(false)
  const [shown, setShown] = useState<SectionId>('program')
  const [failure, setFailure] = useState<{ message: string; fields: FieldErrors } | null>(null)
  const [notice, setNotice] = useState('')
  const added = useRef(0) // cheile de pagină ale transportatorilor noi („nou:1”), până la salvare
  const editor = useRef<HTMLDivElement>(null)
  const { canEdit } = data
  const dirty = JSON.stringify(draft) !== JSON.stringify(saved)
  const errors = failure?.fields ?? {}
  const errorFields = Object.keys(errors)
  const errorsIn = new Map<SectionId, number>()
  for (const field of errorFields) {
    const section = sectionOf(field)
    if (section) errorsIn.set(section, (errorsIn.get(section) ?? 0) + 1)
  }

  useBlocker({
    shouldBlockFn: () => !window.confirm('Ai modificări nesalvate la setări. Pleci fără să le salvezi?'),
    enableBeforeUnload: dirty,
    disabled: !dirty,
  })

  function show(section: SectionId) {
    setShown(section)
    if (editor.current) editor.current.scrollTop = 0
  }

  /** Arată secțiunea primei erori și pune focusul pe câmpul ei (sau pe titlul secțiunii). */
  function showFirstError(fields: FieldErrors) {
    const field = Object.keys(fields).find((name) => sectionOf(name))
    if (!field) return
    const section = sectionOf(field)!
    flushSync(() => show(section))
    ;(document.getElementById(`f-${field}`) ?? document.getElementById(`heading-${section}`))?.focus()
  }

  /** O schimbare din formular; erorile câmpurilor atinse (`touched`) dispar. */
  function edit(next: Draft, touched: (field: string) => boolean) {
    setDraft(next)
    setNotice('')
    if (!failure || !errorFields.some(touched)) return
    const fields = Object.fromEntries(Object.entries(errors).filter(([field]) => !touched(field)))
    setFailure(Object.keys(fields).length > 0 ? { ...failure, fields } : null)
  }

  const only = (name: string) => (field: string) => field === name
  const set = <K extends keyof Draft>(key: K, value: Draft[K]) => edit({ ...draft, [key]: value }, only(key))
  const setCompany = (key: keyof Draft['company'], value: string) => edit({ ...draft, company: { ...draft.company, [key]: value } }, only(`company.${key}`))
  const setZone = (zone: string, carrier: string) => edit({ ...draft, smallByZone: { ...draft.smallByZone, [zone]: carrier } }, only(`smallByZone[${zone}]`))
  const setCarrier = (index: number, patch: Partial<DraftCarrier>, field: string) =>
    edit({ ...draft, carriers: draft.carriers.map((carrier, i) => (i === index ? { ...carrier, ...patch } : carrier)) }, only(`carriers[${index}].${field}`))

  // un transportator adăugat sau șters mută rândurile celorlalți: erorile lor și ale zonelor nu mai sunt la locul lor
  function addCarrier() {
    const used = new Set(draft.carriers.map((carrier) => carrier.color))
    const color = Array.from({ length: data.carrier.colors }, (_, n) => n + 1).find((n) => !used.has(n)) ?? 1
    const carrier: DraftCarrier = { id: `nou:${++added.current}`, name: '', perParcel: 0, integration: 'manual', color, options: blankOptions, apiKey: '' }
    flushSync(() => edit({ ...draft, carriers: [...draft.carriers, carrier] }, carrierFields))
    document.getElementById(`f-carriers[${draft.carriers.length}].name`)?.focus()
  }

  function removeCarrier(index: number) {
    if (draft.carriers.length <= 1) return
    const removed = draft.carriers[index]!.id
    const carriers = draft.carriers.filter((_, i) => i !== index)
    // zonele lui trec la primul transportator rămas
    const smallByZone = Object.fromEntries(Object.entries(draft.smallByZone).map(([zone, id]) => [zone, id === removed ? carriers[0]!.id : id]))
    flushSync(() => edit({ ...draft, carriers, smallByZone }, carrierFields))
    document.getElementById('settings-carrier-add')?.focus()
  }

  async function run(request: () => Promise<SettingsResponse>, done: string) {
    setPending(true)
    let result: SettingsResponse
    try {
      result = await request()
    } catch (error) {
      const fields = fieldErrors(error)
      setPending(false)
      setFailure({ message: error instanceof Error ? error.message : String(error), fields })
      showFirstError(fields)
      return
    }
    const next = draftOf(result.settings)
    setPending(false)
    setSaved(next)
    setDraft(next)
    setFailure(null)
    setNotice(done)
    client.setQueryData(getGetApiSettingsQueryKey(), result)
    // setările schimbă planul (nu mai e confirmat), transportatorii și firma din bara de stare
    void client.invalidateQueries({ predicate: (query) => query.queryKey[0] !== getGetApiSettingsQueryKey()[0] })
  }

  function submit(event: FormEvent) {
    event.preventDefault()
    if (canEdit && !pending && dirty) void run(() => putApiSettings(draft), 'Setările au fost salvate.')
  }

  function restoreDefaults() {
    if (canEdit && !pending && window.confirm('Revii la valorile implicite pentru setările firmei?')) {
      void run(() => deleteApiSettings(), 'Valorile implicite au fost restaurate.')
    }
  }

  const number = (key: RuleField, step = '1') => (
    <input
      type="number"
      {...control(key, errors)}
      min="0"
      step={step}
      required
      value={draft[key] ?? ''}
      onChange={(event) => set(key, amount(event.target.value))}
    />
  )
  const company = (key: keyof Draft['company'], extra: { required?: boolean; inputMode?: 'numeric' } = {}) => (
    <input type="text" {...control(`company.${key}`, errors)} {...extra} value={draft.company[key]} onChange={(event) => setCompany(key, event.target.value)} />
  )
  const time = (key: 'cutoff' | 'planningEnd', label: string) => (
    <TimeField
      id={`f-${key}`}
      label={label}
      value={draft[key]}
      invalid={Boolean(errors[key])}
      describedBy={errors[key] ? `err-${key}` : undefined}
      onChange={(value) => set(key, value)}
    />
  )
  const rotation = data.rotations.find((rule) => rule.key === draft.rotation)

  return (
    <>
      <title>Setări · Logistics</title>
      {!canEdit && <div className="alert alert-info small">Setările le poate schimba doar un administrator.</div>}
      <form className="settings-page" data-can-edit={canEdit ? 'true' : 'false'} noValidate onSubmit={submit}>
        <div className="settings-errors alert alert-danger" hidden={!failure}>
          <span role="alert">
            {failure && `${failure.message}${errorFields.length > 1 ? ` ${count(errorFields.length, 'eroare', 'erori')}.` : ''}`}
          </span>
          {errorsIn.size > 0 && (
            <button type="button" className="btn btn-sm btn-outline-danger" onClick={() => showFirstError(errors)}>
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
                    <Field
                      name="cutoff"
                      label="Ora limită pentru comenzi"
                      error={errors.cutoff}
                      help="Comenzile primite după această oră intră în planul de mâine."
                    >
                      {time('cutoff', 'Ora limită pentru comenzi')}
                    </Field>
                    <Field name="planningEnd" label="Planul se confirmă până la" error={errors.planningEnd}>
                      {time('planningEnd', 'Planul se confirmă până la')}
                    </Field>
                    <Field name="depot" label="Depozit (de unde pleacă mașinile)" error={errors.depot}>
                      <select {...control('depot', errors, 'form-select')} value={draft.depot} onChange={(event) => set('depot', event.target.value)}>
                        {data.cities.map((city) => (
                          <option key={city}>{city}</option>
                        ))}
                      </select>
                    </Field>
                    <Field
                      name="rotation"
                      label="Rotația stocului"
                      error={errors.rotation}
                      help={`Din ce lot și de pe ce raft se culege întâi, pentru produsele fără o regulă pe fișă (Depozit → Produse). ${rotation?.description ?? ''}`}
                    >
                      <select {...control('rotation', errors, 'form-select')} value={draft.rotation} onChange={(event) => set('rotation', event.target.value)}>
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
                    <Field name="company.name" label="Denumirea firmei" error={errors['company.name']}>
                      {company('name', { required: true })}
                    </Field>
                    <Field name="company.cui" label="CUI (fără RO)" error={errors['company.cui']} help="Apare la expeditor, pe foile coletelor.">
                      {company('cui', { inputMode: 'numeric' })}
                    </Field>
                    <Field name="company.street" label="Strada depozitului" error={errors['company.street']} help={`Locul de plecare este ${draft.depot}.`}>
                      {company('street')}
                    </Field>
                    <Field name="company.number" label="Număr" error={errors['company.number']}>
                      {company('number')}
                    </Field>
                    <Field name="company.postalCode" label="Cod poștal" error={errors['company.postalCode']}>
                      {company('postalCode', { inputMode: 'numeric' })}
                    </Field>
                  </div>
                </Section>
                <Section id="reguli" title="Reguli de planificare" shown={shown === 'reguli'}>
                  <div className="app-card-body settings-fields">
                    <Field name="bigParcels" label="Comandă mare de la (cutii)" error={errors.bigParcels} help="Comenzile cu palet sunt mereu mari.">
                      {number('bigParcels')}
                    </Field>
                    <Field name="bigM3" label="Comandă mare de la (m³)" error={errors.bigM3}>
                      {number('bigM3', '0.1')}
                    </Field>
                    <Field
                      name="maxRouteKm"
                      label="Cursă maximă pe zi, dus-întors (km)"
                      error={errors.maxRouteKm}
                      help="Mutările manuale pot depăși limita, cu avertisment."
                    >
                      {number('maxRouteKm')}
                    </Field>
                    <Field name="maxDetourBigKm" label="Ocol maxim pentru o comandă mare (km)" error={errors.maxDetourBigKm}>
                      {number('maxDetourBigKm')}
                    </Field>
                    <Field
                      name="maxDetourKm"
                      label="Ocol maxim pentru colete mici (km)"
                      error={errors.maxDetourKm}
                      help="Coletele mici aflate pe traseu pot pleca cu flota proprie."
                    >
                      {number('maxDetourKm')}
                    </Field>
                    <Field name="costPerKm" label="Cost pe km (lei)" error={errors.costPerKm}>
                      {number('costPerKm', '0.1')}
                    </Field>
                  </div>
                </Section>
                <Section
                  id="transportatori"
                  title="Transportatori"
                  shown={shown === 'transportatori'}
                  action={
                    canEdit && (
                      <button type="button" className="btn btn-sm btn-outline-secondary ms-auto" id="settings-carrier-add" onClick={addCarrier}>
                        Adaugă transportator
                      </button>
                    )
                  }
                >
                  <Carriers carriers={draft.carriers} choices={data.carrier} canEdit={canEdit} errors={errors} onChange={setCarrier} onRemove={removeCarrier} />
                </Section>
                <Section id="zone" title="Transport pe zone" shown={shown === 'zone'}>
                  <div className="app-card-body settings-fields">
                    {Object.entries(data.zones).map(([zone, name]) => (
                      <Field key={zone} name={`smallByZone[${zone}]`} label={name} error={errors[`smallByZone[${zone}]`]}>
                        <select
                          {...control(`smallByZone[${zone}]`, errors, 'form-select')}
                          value={draft.smallByZone[zone]}
                          onChange={(event) => setZone(zone, event.target.value)}
                        >
                          {draft.carriers.map((carrier) => (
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
            <span role="status">{pending ? 'Se salvează…' : dirty ? 'Modificări nesalvate' : notice}</span>
            <button type="button" className="btn btn-sm btn-outline-secondary" disabled={pending} onClick={restoreDefaults}>
              Valori implicite
            </button>
            <button type="submit" className="btn btn-sm btn-primary" disabled={pending || !dirty}>
              Salvează
            </button>
          </footer>
        )}
      </form>
    </>
  )
}
