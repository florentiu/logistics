import { useState } from 'react'
import { usePostApiProductsImport, usePutApiProductsCode, type ProductRequest, type ProductSheetResponse, type RotationOption } from '../api/generated.ts'
import { ApiError } from '../api/http.ts'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { toast } from '../ui/toast.ts'

/** Un număr din fereastră: gol înseamnă „nu se știe” (null); virgula zecimală e ca punctul. */
function numberOf(form: FormData, name: string): number | null {
  const text = String(form.get(name) ?? '')
    .trim()
    .replace(',', '.')
  return text === '' ? null : Number(text)
}

/** Un câmp cu număr, cu unitatea lângă el și, dacă e cazul, un rând de lămurire. */
function NumberField({
  label,
  name,
  value,
  unit,
  decimals = false,
  hint,
}: {
  label: string
  name: string
  value: number | null
  unit?: string
  decimals?: boolean
  hint?: string
}) {
  return (
    <label className="quantity-field products-field">
      <span>{label}</span>
      <span className="layout-input">
        <input
          className="form-control"
          type="number"
          name={name}
          defaultValue={value ?? ''}
          min={0}
          step={decimals ? 'any' : 1}
          inputMode={decimals ? 'decimal' : 'numeric'}
        />
        {unit && <span className="layout-unit">{unit}</span>}
      </span>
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
  const [rotation, setRotation] = useState(sheet.rotation ?? '')
  const rule = rotations.find((each) => each.key === rotation) ?? standard

  async function submit(form: FormData) {
    const stackable = String(form.get('stackable') ?? '')
    const data: ProductRequest = {
      name: String(form.get('name') ?? '').trim(),
      unit: String(form.get('unit') ?? '').trim(),
      palletLength: numberOf(form, 'palletLength'),
      palletWidth: numberOf(form, 'palletWidth'),
      palletHeight: numberOf(form, 'palletHeight'),
      palletWeight: numberOf(form, 'palletWeight'),
      perPallet: numberOf(form, 'perPallet'),
      stackable: stackable === '' ? null : stackable === 'true',
      rotation: rotation || null,
    }
    await save.mutateAsync({ code: sheet.code, data })
    toast(`Fișa produsului ${sheet.code} e salvată.`)
  }

  return (
    <ActionDialog title={`Fișa produsului ${sheet.code}`} submit="Salvează fișa" onClose={onClose} onSubmit={submit}>
      <div className="products-form">
        <label className="quantity-field products-name">
          <span>Denumirea</span>
          <input className="form-control" type="text" name="name" defaultValue={sheet.name} maxLength={120} required data-autofocus="" />
        </label>
        <label className="quantity-field">
          <span>Unitatea</span>
          <input type="text" name="unit" className="form-control mono" defaultValue={sheet.unit} maxLength={10} autoCapitalize="characters" required />
        </label>
        <fieldset className="products-size">
          <legend>Paletul plin, cu paletul</legend>
          <div className="products-size-fields">
            <NumberField label="Lungimea" name="palletLength" value={sheet.palletLength} unit="mm" />
            <NumberField label="Lățimea" name="palletWidth" value={sheet.palletWidth} unit="mm" />
            <NumberField label="Înălțimea" name="palletHeight" value={sheet.palletHeight} unit="mm" />
            <NumberField label="Greutatea" name="palletWeight" value={sheet.palletWeight} unit="kg" decimals />
          </div>
        </fieldset>
        <div>
          <NumberField
            label={`Bucăți (${sheet.unit}) pe un palet`}
            name="perPallet"
            value={sheet.perPallet}
            hint="Paleții de pe o locație: un palet început e un palet."
          />
        </div>
        <label className="quantity-field">
          <span>Un palet peste altul</span>
          <select className="form-select" name="stackable" defaultValue={sheet.stackable === null ? '' : String(sheet.stackable)}>
            <option value="">Nu se știe</option>
            <option value="true">Se stivuiește</option>
            <option value="false">Nu se stivuiește</option>
          </select>
        </label>
        <label className="quantity-field products-rotation">
          <span>Rotația stocului</span>
          <select className="form-select" name="rotation" value={rotation} onChange={(event) => setRotation(event.target.value)}>
            <option value="">Implicită, din Setări ({standard.title})</option>
            {rotations.map((each) => (
              <option key={each.key} value={each.key}>
                {each.title}
              </option>
            ))}
          </select>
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

  async function submit(form: FormData) {
    const file = form.get('file')
    const csv = file instanceof File && file.size > 0 ? await file.text() : String(form.get('text') ?? '')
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
      <input className="form-control" type="file" name="file" accept=".csv,.txt,text/csv" aria-label="Fișierul CSV" data-autofocus="" />
      <label className="quantity-field products-paste">
        <span>Sau lipește rândurile</span>
        <textarea name="text" className="form-control mono" rows={6} spellCheck={false} />
      </label>
    </ActionDialog>
  )
}
