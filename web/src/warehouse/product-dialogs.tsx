import { zodResolver } from '@hookform/resolvers/zod'
import { useState } from 'react'
import { useForm, useWatch, type UseFormReturn } from 'react-hook-form'
import type { z } from 'zod'
import { usePostApiProductsImport, usePutApiProductsCode, type ProductSheetResponse, type RotationOption } from '../api/generated.ts'
import { ApiError } from '../api/http.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { amountOf, controlProps } from '../ui/form.ts'
import { toast } from '../ui/toast.ts'
import { productSchema } from './step-schemas.ts'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'
import { Textarea } from '../components/ui/textarea.tsx'

type ProductFields = z.input<typeof productSchema>
type NumberKey = 'palletLength' | 'palletWidth' | 'palletHeight' | 'palletWeight' | 'perPallet'

/** Un câmp cu număr (gol: nu se știe), cu unitatea lângă el și, dacă e cazul, un rând de lămurire. */
function NumberField({
  form,
  label,
  name,
  unit,
  decimals = false,
  hint,
}: {
  form: UseFormReturn<ProductFields, unknown, z.output<typeof productSchema>>
  label: string
  name: NumberKey
  unit?: string
  decimals?: boolean
  hint?: string
}) {
  const { errors } = form.formState
  return (
    <label className="quantity-field products-field">
      <span>{label}</span>
      <span className="layout-input">
        <Input
          {...controlProps(name, errors)}
          type="number"
          min={0}
          step={decimals ? 'any' : 1}
          inputMode={decimals ? 'decimal' : 'numeric'}
          {...form.register(name, { setValueAs: amountOf })}
        />
        {unit && <span className="layout-unit">{unit}</span>}
      </span>
      <FieldMessage path={name} errors={errors} />
      {hint && <small className="text-body-secondary">{hint}</small>}
    </label>
  )
}

/**
 * Fișa unui produs: denumirea, unitatea, paletul plin (laturile și greutatea), bucățile pe palet, dacă se
 * stivuiește și regula de rotație (fără ea, cea din Setări). Ce rămâne gol nu se socotește.
 */
export function SheetDialog({
  sheet,
  rotations,
  standard,
  onClose,
}: {
  sheet: ProductSheetResponse
  rotations: RotationOption[]
  standard: RotationOption
  onClose: () => void
}) {
  const save = usePutApiProductsCode()
  const form = useForm<ProductFields, unknown, z.output<typeof productSchema>>({
    resolver: zodResolver(productSchema),
    defaultValues: {
      name: sheet.name,
      unit: sheet.unit,
      palletLength: sheet.palletLength,
      palletWidth: sheet.palletWidth,
      palletHeight: sheet.palletHeight,
      palletWeight: sheet.palletWeight,
      perPallet: sheet.perPallet,
      stackable: sheet.stackable === null ? '' : sheet.stackable ? 'true' : 'false',
      rotation: sheet.rotation ?? '',
    },
  })
  const { errors } = form.formState
  const rotation = useWatch({ control: form.control, name: 'rotation' })
  const rule = rotations.find((each) => each.key === rotation) ?? standard

  async function submit(data: z.output<typeof productSchema>) {
    await save.mutateAsync({ code: sheet.code, data })
    toast(`Fișa produsului ${sheet.code} e salvată.`)
  }

  return (
    <ActionDialog title={`Fișa produsului ${sheet.code}`} submit="Salvează fișa" onClose={onClose} form={form} onSubmit={submit}>
      <div className="products-form">
        <label className="quantity-field products-name">
          <span>Denumirea</span>
          <Input {...controlProps('name', errors)} type="text" maxLength={120} required data-autofocus="" {...form.register('name')} />
          <FieldMessage path="name" errors={errors} />
        </label>
        <label className="quantity-field">
          <span>Unitatea</span>
          <Input className="mono" type="text" {...controlProps('unit', errors)} maxLength={10} autoCapitalize="characters" required {...form.register('unit')} />
          <FieldMessage path="unit" errors={errors} />
        </label>
        <fieldset className="products-size">
          <legend>Paletul plin, cu paletul</legend>
          <div className="products-size-fields">
            <NumberField form={form} label="Lungimea" name="palletLength" unit="mm" />
            <NumberField form={form} label="Lățimea" name="palletWidth" unit="mm" />
            <NumberField form={form} label="Înălțimea" name="palletHeight" unit="mm" />
            <NumberField form={form} label="Greutatea" name="palletWeight" unit="kg" decimals />
          </div>
        </fieldset>
        <div>
          <NumberField form={form} label={`Bucăți (${sheet.unit}) pe un palet`} name="perPallet" hint="Paleții de pe o locație: un palet început e un palet." />
        </div>
        <label className="quantity-field">
          <span>Un palet peste altul</span>
          <NativeSelect {...form.register('stackable')}>
            <option value="">Nu se știe</option>
            <option value="true">Se stivuiește</option>
            <option value="false">Nu se stivuiește</option>
          </NativeSelect>
        </label>
        <label className="quantity-field products-rotation">
          <span>Rotația stocului</span>
          <NativeSelect {...form.register('rotation')}>
            <option value="">Implicită, din Setări ({standard.title})</option>
            {rotations.map((each) => (
              <option key={each.key} value={each.key}>
                {each.title}
              </option>
            ))}
          </NativeSelect>
          <small>{rule.description}</small>
        </label>
      </div>
      <p className="layout-note mt-3 mb-0">
        Ce lași gol nu se socotește. Cu bucățile pe palet se vede câți paleți ocupă marfa pe o locație; cu laturile și greutatea paletului, volumul și dacă ține
        raftul (unde are sarcina dată în Configurație), iar produsul se poate pune într-o simulare de încărcare.
      </p>
    </ActionDialog>
  )
}

/** Mesajul unui import refuzat: primul rând greșit, apoi încă cel mult cinci (`problems` din ProblemDetails). */
function refusal(error: unknown): Error {
  if (!(error instanceof ApiError)) return error instanceof Error ? error : new Error(String(error))
  const problems =
    typeof error.problem === 'object' && error.problem !== null && 'problems' in error.problem && Array.isArray(error.problem.problems)
      ? error.problem.problems.map(String)
      : []
  return problems.length > 1 ? new Error(`${error.message} ${problems.slice(1, 6).join(' ')}${problems.length > 6 ? ' …' : ''}`) : error
}

/** Importul fișelor din CSV (un fișier sau rândurile lipite): toate sau niciuna. */
export function ImportDialog({ rotations, onClose }: { rotations: RotationOption[]; onClose: () => void }) {
  const imported = usePostApiProductsImport()
  const [file, setFile] = useState<File | null>(null)
  const [text, setText] = useState('')

  async function submit() {
    const csv = file && file.size > 0 ? await file.text() : text
    try {
      await imported.mutateAsync({ data: { csv } })
    } catch (error) {
      throw refusal(error)
    }
    toast('Fișele sunt importate.')
  }

  return (
    <ActionDialog title="Importă fișe din CSV" submit="Importă" onClose={onClose} onSubmit={submit}>
      <p>
        Antetul:{' '}
        <span className="mono products-header">
          cod;denumire;um;lungime_palet_mm;latime_palet_mm;inaltime_palet_mm;greutate_palet_kg;buc_pe_palet;stivuibil;rotatie
        </span>{' '}
        (coloanele, în orice ordine; trebuie doar „cod”). Măsurile și greutatea sunt ale paletului plin; la „stivuibil”: <span className="mono">da</span> sau{' '}
        <span className="mono">nu</span>. Cu „;” și virgula zecimală, cum salvează Excel. O celulă goală lasă ce era în fișă. La „rotatie”:{' '}
        <span className="mono">{rotations.map((rule) => rule.key).join(', ')}</span> sau <span className="mono">implicit</span> (regula din Setări). „Exportă
        CSV” dă toate produsele, de completat.
      </p>
      <Input
        type="file"
        accept=".csv,.txt,text/csv"
        aria-label="Fișierul CSV"
        data-autofocus=""
        onChange={(event) => setFile(event.target.files?.[0] ?? null)}
      />
      <label className="quantity-field products-paste">
        <span>Sau lipește rândurile</span>
        <Textarea className="mono" rows={6} spellCheck={false} value={text} onChange={(event) => setText(event.target.value)} />
      </label>
    </ActionDialog>
  )
}
