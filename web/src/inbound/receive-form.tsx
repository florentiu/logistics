import { zodResolver } from '@hookform/resolvers/zod'
import { useBlocker, useNavigate } from '@tanstack/react-router'
import { useRef } from 'react'
import { FormProvider, useFieldArray, useForm, useFormContext, useFormState, useWatch, type FieldErrors } from 'react-hook-form'
import { usePostApiArrivalsIdReceive, type ArrivalLineEntry, type ArrivalResponse } from '../api/generated.ts'
import { amountOf, controlProps, errorAt } from '../ui/form.ts'
import { count, formatNumber } from '../ui/format.ts'
import { toast } from '../ui/toast.ts'
import { batchesOf, blankLot, receiveSchema, type ReceiveFields, type ReceiveValues } from './receive-schema.ts'

type LineFields = ReceiveFields['lines'][number]

/** Diferența unui produs, ca pe server (ArrivalLine.Issue): „lipsă 4 BUC, deteriorat 1 BUC”; goală: niciuna. */
function differenceOf(line: ArrivalLineEntry, { received, damaged }: LineFields): string[] {
  const got = received ?? 0
  const quantity = (value: number) => `${formatNumber(value)} ${line.unit}`
  return [
    ...(got < line.expected ? [`lipsă ${quantity(line.expected - got)}`] : []),
    ...(got > line.expected ? [`în plus ${quantity(got - line.expected)}`] : []),
    ...((damaged ?? 0) > 0 ? [`deteriorat ${quantity(damaged!)}`] : []),
  ]
}

/** Mesajul erorii unui câmp, sub el (id-ul îl leagă de câmp: controlProps). */
function Message({ path, errors }: { path: string; errors: FieldErrors<ReceiveFields> }) {
  const message = errorAt(errors, path)
  return message ? (
    <small className="invalid-feedback" id={`err-${path}`}>
      {message}
    </small>
  ) : null
}

/** Un produs: cât a venit, cât e deteriorat, diferența și loturile marfii bune. */
function ReceiveLine({ line, index, difference, rowRef }: { line: ArrivalLineEntry; index: number; difference: string[]; rowRef: (element: HTMLLIElement | null) => void }) {
  const { control, register } = useFormContext<ReceiveFields>()
  const { errors } = useFormState({ control, name: `lines.${index}` })
  const { fields, append, remove } = useFieldArray({ control, name: `lines.${index}.lots` })
  const path = (key: string) => `lines.${index}.${key}`

  return (
    <li ref={rowRef} tabIndex={-1} className="quantity-line receive-line">
      <div className="quantity-product">
        <strong>{line.name}</strong>
        <span className="quantity-meta">
          <span className="mono">{line.code}</span> · Anunțat {formatNumber(line.expected)} {line.unit}
        </span>
      </div>
      <div className="quantity-fields">
        <label className="quantity-field">
          <span>Primit</span>
          <input
            {...controlProps(path('received'), errors)}
            type="number"
            inputMode="decimal"
            min={0}
            step="any"
            aria-label={`Primit: ${line.name}`}
            required
            {...register(`lines.${index}.received`, { setValueAs: amountOf })}
          />
          <Message path={path('received')} errors={errors} />
        </label>
        <label className="quantity-field">
          <span>Deteriorat</span>
          <input
            {...controlProps(path('damaged'), errors)}
            type="number"
            inputMode="decimal"
            min={0}
            step="any"
            aria-label={`Deteriorat: ${line.name}`}
            {...register(`lines.${index}.damaged`, { setValueAs: amountOf })}
          />
          <Message path={path('damaged')} errors={errors} />
        </label>
      </div>
      <span className={difference.length ? 'receive-difference text-danger' : 'receive-difference cell-muted'}>
        {difference.length ? difference.join(', ') : '—'}
      </span>
      {/* lotul și data expirării, dacă marfa le are; „+ Alt lot” împarte marfa bună pe loturi */}
      <div className="receive-lots">
        {fields.map((lot, lotIndex) => {
          const lotPath = (key: string) => path(`lots.${lotIndex}.${key}`)
          return (
            <div key={lot.id} className="receive-lot">
              <label className="quantity-field receive-lot-number">
                <span>Lot</span>
                <input
                  type="text"
                  {...controlProps(lotPath('batch'), errors, 'form-control mono')}
                  maxLength={40}
                  autoCapitalize="characters"
                  spellCheck={false}
                  aria-label={`Lotul: ${line.name}`}
                  {...register(`lines.${index}.lots.${lotIndex}.batch`)}
                />
                <Message path={lotPath('batch')} errors={errors} />
              </label>
              <label className="quantity-field">
                <span>Expiră</span>
                <input
                  {...controlProps(lotPath('expires'), errors)}
                  type="date"
                  aria-label={`Data expirării: ${line.name}`}
                  {...register(`lines.${index}.lots.${lotIndex}.expires`)}
                />
                <Message path={lotPath('expires')} errors={errors} />
              </label>
              {fields.length > 1 && (
                <label className="quantity-field">
                  <span>Cantitate</span>
                  <input
                    {...controlProps(lotPath('quantity'), errors)}
                    type="number"
                    inputMode="decimal"
                    min={0}
                    step="any"
                    aria-label={`Cantitatea lotului: ${line.name}`}
                    {...register(`lines.${index}.lots.${lotIndex}.quantity`, { setValueAs: amountOf })}
                  />
                  <Message path={lotPath('quantity')} errors={errors} />
                </label>
              )}
              {lotIndex > 0 && (
                <button type="button" className="btn btn-sm btn-outline-secondary icon-btn" onClick={() => remove(lotIndex)} aria-label="Scoate lotul">
                  ×
                </button>
              )}
            </div>
          )
        })}
        <button
          type="button"
          className="btn btn-sm btn-link receive-add-lot"
          onClick={() => append(blankLot, { focusName: `lines.${index}.lots.${fields.length}.batch` })}
        >
          + Alt lot
        </button>
      </div>
    </li>
  )
}

/**
 * Recepția, cât se descarcă: pentru fiecare produs cât a venit și cât e deteriorat (implicit, cât s-a
 * anunțat), cu diferența pe loc, și loturile marfii bune. Greșelile unui câmp apar sub el; ce leagă câmpurile
 * între ele refuză serverul, la confirmare. Cât sunt diferențe neconfirmate, plecarea de pe pagină întreabă întâi.
 */
export function ReceiveForm({ arrival }: { arrival: ArrivalResponse }) {
  const navigate = useNavigate()
  const { mutateAsync: receive } = usePostApiArrivalsIdReceive()
  const form = useForm<ReceiveFields, unknown, ReceiveValues>({
    resolver: zodResolver(receiveSchema),
    defaultValues: { lines: arrival.lines.map((line) => ({ received: line.expected, damaged: 0, lots: [blankLot] })) },
  })
  const { control, handleSubmit, formState } = form
  const lines = useWatch({ control, name: 'lines' })
  const saved = useRef(false)
  const rows = useRef(new Map<string, HTMLLIElement>())
  const shown = useRef(-1) // diferența arătată ultima dată de „Vezi diferențele”
  const differences = arrival.lines.map((line, index) => differenceOf(line, lines[index]!))
  const issues = arrival.lines.filter((_, index) => differences[index]!.length > 0)

  useBlocker({
    shouldBlockFn: () => !saved.current && !window.confirm('Recepția nu e confirmată. Pleci fără să o confirmi?'),
    enableBeforeUnload: issues.length > 0,
    disabled: issues.length === 0,
  })

  function showNextIssue() {
    if (issues.length === 0) return
    shown.current = (shown.current + 1) % issues.length
    const row = rows.current.get(issues[shown.current]!.code)
    row?.focus({ preventScroll: true })
    row?.scrollIntoView({ block: 'nearest' })
  }

  async function submit(values: ReceiveValues) {
    const counts = Object.fromEntries(
      arrival.lines.map((line, index) => {
        const { received, damaged, lots } = values.lines[index]!
        return [line.code, { received, damaged: damaged ?? 0, batches: batchesOf(lots) }]
      }),
    )
    try {
      const done = (await receive({ id: arrival.id, data: { lines: counts } })).arrival
      saved.current = true
      toast(done.issues ? `${done.number} recepționată, cu ${done.issues} ${done.issues === 1 ? 'diferență' : 'diferențe'}.` : `${done.number} recepționată.`)
      void navigate({ to: '/inbound', search: { date: arrival.date } })
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    }
  }

  return (
    <FormProvider {...form}>
      <form className="app-card receive-entry" onSubmit={(event) => void handleSubmit(submit)(event)} noValidate>
        <ul className="quantity-lines" aria-label="Produse de recepționat">
          {arrival.lines.map((line, index) => (
            <ReceiveLine
              key={line.code}
              line={line}
              index={index}
              difference={differences[index]!}
              rowRef={(element) => {
                if (element) rows.current.set(line.code, element)
                else rows.current.delete(line.code)
              }}
            />
          ))}
        </ul>
        <div className="receive-actions quantity-actions">
          <div className="receive-action-summary">
            <span role="status">{issues.length ? count(issues.length, 'produs cu diferențe', 'produse cu diferențe') : 'Totul a venit cum s-a anunțat.'}</span>
            {issues.length > 0 && (
              <button type="button" className="btn btn-sm btn-outline-secondary" onClick={showNextIssue}>
                Vezi diferențele
              </button>
            )}
          </div>
          <button type="submit" className="btn btn-sm btn-primary" disabled={formState.isSubmitting}>
            {formState.isSubmitting ? 'Se trimite…' : 'Confirmă recepția'}
          </button>
        </div>
      </form>
    </FormProvider>
  )
}
