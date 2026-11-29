import { zodResolver } from '@hookform/resolvers/zod'
import { keepPreviousData, useQuery, useQueryClient } from '@tanstack/react-query'
import { Link, useBlocker } from '@tanstack/react-router'
import { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { flushSync } from 'react-dom'
import { get, useForm, useWatch } from 'react-hook-form'
import {
  getGetApiParcelsOrderNQueryKey,
  getGetApiParcelsOrderNQueryOptions,
  postApiParcelsOrderNPreview,
  useDeleteApiParcelsOrderN,
  usePutApiParcelsOrderN,
  type LabelFields,
  type LabelFieldValue,
  type ParcelSheet,
} from '../api/generated.ts'
import { ButtonGroup } from '../components/ui/button-group.tsx'
import { Button } from '../components/ui/button.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { controlProps, fieldErrorsOf } from '../ui/form.ts'
import { count, formatNumber } from '../ui/format.ts'
import { Icon } from '../ui/icon.tsx'
import { toast } from '../ui/toast.ts'
import { correctionSchema, fieldGroups, requestOf, valuesOf, type CorrectionFields, type CorrectionValues, type FieldKey } from './correction-form.ts'
import { ParcelSheetView, PrintSheets } from './parcel-sheet.tsx'
import { codeOf, type ParcelEntry, type ParcelRef } from './parcel-list.ts'
import { Input } from '../components/ui/input.tsx'
import { Textarea } from '../components/ui/textarea.tsx'

/** Pauza în tastare după care previzualizarea se cere din nou. */
const PREVIEW_DELAY_MS = 220
/** Cât se mărește cel mult foaia în previzualizare. */
const MAX_ZOOM = 1.6
/** Un milimetru în pixeli CSS (96 pe inch, 25,4 mm pe inch). */
const mm = (millimeters: number) => (millimeters * 96) / 25.4
const A6 = { width: mm(105), height: mm(148) }

const message = (error: unknown) => (error instanceof Error ? error.message : String(error))
const scope = 'label-' // id-urile câmpurilor: f-label-recipient.name …

/** Ce știe capul despre formular: se salvează acum, are corecturi nesalvate. */
type EditorState = { pending: boolean; dirty: boolean }

type Props = {
  parcel: ParcelRef
  /** Ziua livrării din adresă; fără ea, mâine (pe server). */
  date: string | undefined
  /** Coletul în lista de azi; null: din afara ei (o adresă copiată). */
  entry: ParcelEntry | null
  /** Vecinii din listă (cu căutarea de acum). */
  previous: ParcelRef | null
  next: ParcelRef | null
  onStep: (parcel: ParcelRef) => void
  /** Săgețile duc la vecini (nu și cât pe ecran îngust se vede lista). */
  arrowKeys: boolean
}

/** Foaia A6, cât încape în loc (cel mult MAX_ZOOM), ca în tiplă. */
function FittedSheet({ sheet, busy }: { sheet: ParcelSheet; busy: boolean }) {
  const stage = useRef<HTMLDivElement>(null)
  const [scale, setScale] = useState(1)

  useLayoutEffect(() => {
    const observer = new ResizeObserver(([entry]) => {
      const { width, height } = entry!.contentRect
      if (width > 0 && height > 0) setScale(Math.min(width / A6.width, height / A6.height, MAX_ZOOM))
    })
    observer.observe(stage.current!)
    return () => observer.disconnect()
  }, [])

  return (
    <div className="labels-stage" ref={stage} aria-busy={busy}>
      <div className="labels-frame" style={{ width: A6.width * scale, height: A6.height * scale }}>
        <div style={{ transform: `scale(${scale})` }}>
          <ParcelSheetView sheet={sheet} />
        </div>
      </div>
    </div>
  )
}

/**
 * Corecturile foii unui colet și previzualizarea ei. Câmpurile destinatarului și ale transportului se aplică
 * întregii comenzi, conținutul și observațiile doar coletului; fiecare câmp schimbat față de datele automate e
 * marcat și se poate întoarce la ele. Previzualizarea arată ce s-ar tipări cu ce e scris acum, nesalvat; „Printează
 * A6” o tipărește pe ea, iar linkurile deschid foile salvate. Cu corecturi nesalvate, plecarea (și alt colet, altă
 * zi) cere confirmare.
 */
function Editor({ parcel, date, fields, onState }: { parcel: ParcelRef; date: string | undefined; fields: LabelFields; onState: (state: EditorState) => void }) {
  const client = useQueryClient()
  const { mutateAsync: put } = usePutApiParcelsOrderN()
  const { mutateAsync: remove } = useDeleteApiParcelsOrderN()
  const form = useForm<CorrectionFields, unknown, CorrectionValues>({ resolver: zodResolver(correctionSchema), defaultValues: valuesOf(fields.fields) })
  const { control, register, handleSubmit, reset, setValue, setError, setFocus, formState } = form
  const { errors, isDirty } = formState
  const values = useWatch({ control }) as CorrectionFields
  const [pending, setPending] = useState(false)
  const scroll = useRef<HTMLDivElement>(null)
  const byKey = new Map(fields.fields.map((field) => [field.key, field]))

  // ce e scris acum ajunge la previzualizare după o pauză în tastare
  const draft = JSON.stringify(requestOf(values))
  const [sent, setSent] = useState(draft)
  useEffect(() => {
    const timer = window.setTimeout(() => setSent(draft), PREVIEW_DELAY_MS)
    return () => window.clearTimeout(timer)
  }, [draft])

  const preview = useQuery({
    queryKey: [...getGetApiParcelsOrderNQueryKey(parcel.order, parcel.n, { date }), 'preview', sent],
    queryFn: ({ signal }) => postApiParcelsOrderNPreview(parcel.order, parcel.n, { fields: JSON.parse(sent) as Record<string, string> }, { date }, { signal }),
    placeholderData: keepPreviousData,
  })
  const current = preview.data !== undefined && !preview.isPlaceholderData && !preview.isFetching && sent === draft

  useBlocker({
    shouldBlockFn: () => !window.confirm('Foaia are corecturi nesalvate. Le pierzi?'),
    enableBeforeUnload: isDirty,
    disabled: !isDirty,
  })

  useEffect(() => onState({ pending, dirty: isDirty }), [pending, isDirty, onState])

  async function run(request: () => Promise<LabelFields>, done: string) {
    setPending(true)
    let saved: LabelFields
    try {
      saved = await request()
    } catch (error) {
      // câmpurile se deschid înainte ca focusul să caute primul câmp refuzat
      flushSync(() => setPending(false))
      const fieldErrors = fieldErrorsOf(error)
      for (const [key, text] of Object.entries(fieldErrors)) setError(key as FieldKey, { type: 'server', message: text })
      setError('root.server', { type: 'server', message: message(error) })
      const first = fieldGroups.flatMap((group) => group.keys).find((key) => key in fieldErrors)
      if (first) setFocus(first)
      return
    }
    setPending(false)
    client.setQueryData(getGetApiParcelsOrderNQueryKey(parcel.order, parcel.n, { date }), saved)
    reset(valuesOf(saved.fields))
    toast(done)
  }

  function backToAuto(field: LabelFieldValue) {
    setValue(field.key as FieldKey, field.auto, { shouldDirty: true, shouldValidate: true })
    setFocus(field.key as FieldKey)
  }

  function cancel() {
    reset()
    if (scroll.current) scroll.current.scrollTop = 0
  }

  function restoreAuto() {
    if (window.confirm('Ștergi corecturile acestui colet și pe cele ale comenzii (destinatar, transport)?')) {
      void run(() => remove({ order: parcel.order, n: parcel.n, params: { date } }), 'Foaia a revenit la datele automate.')
    }
  }

  /** Câmpul diferă de valoarea automată (corectat, salvat sau nu). */
  const edited = (field: LabelFieldValue) => get(values, field.key) !== field.auto

  const input = (field: LabelFieldValue) => {
    const key = field.key as FieldKey
    const props = { ...controlProps(key, errors, scope), size: 'sm' as const, className: edited(field) ? 'is-edited' : undefined, disabled: pending, ...register(key) }
    if (key === 'notes') return <Textarea {...props} rows={2} placeholder="ex. Fragil" />
    if (key === 'date') return <Input {...props} type="date" />
    return <Input {...props} type="text" />
  }

  return (
    <>
      <form
        className="labels-form"
        id="labels-editor"
        aria-label="Editează foaia coletului"
        noValidate
        onSubmit={(event) => void handleSubmit((valid) => run(() => put({ order: parcel.order, n: parcel.n, data: { fields: requestOf(valid) }, params: { date } }), 'Foaia a fost salvată.'))(event)}
      >
        <div className="labels-form-scroll" ref={scroll}>
          {errors.root?.server && (
            <p className="alert alert-danger small mb-2" role="alert">
              {errors.root.server.message}
            </p>
          )}
          {fieldGroups.map((group) => {
            const shown = group.keys.flatMap((key) => byKey.get(key) ?? [])
            return (
              <fieldset key={group.title} className="labels-fieldset">
                <legend>
                  {group.title} <span>{shown[0]?.level === 'comanda' ? `toată comanda (${count(fields.total, 'colet', 'colete')})` : 'doar acest colet'}</span>
                </legend>
                {shown.map((field) => (
                  <div key={field.key} className="lf">
                    <label htmlFor={`f-${scope}${field.key}`}>{field.label}</label>
                    <div className="lf-row">
                      {input(field)}
                      {edited(field) && (
                        <button
                          type="button"
                          className="lf-reset"
                          aria-label={`Revino la valoarea automată pentru ${field.label}`}
                          title={`Revino la: ${field.auto || 'gol'}`}
                          disabled={pending}
                          onClick={() => backToAuto(field)}
                        >
                          ↺
                        </button>
                      )}
                    </div>
                    <FieldMessage path={field.key} errors={errors} scope={scope} />
                  </div>
                ))}
              </fieldset>
            )
          })}
        </div>
        <div className="labels-form-actions">
          <Button type="submit" size="sm" disabled={pending}>
            Salvează
          </Button>
          <Button type="button" variant="outline" size="sm" disabled={pending} onClick={cancel}>
            Renunță
          </Button>
          <Button type="button" variant="link" size="sm" className="text-danger ms-auto" disabled={pending} onClick={restoreAuto}>
            Revino la datele automate
          </Button>
        </div>
      </form>

      <div className="labels-sheet" id="labels-sheet">
        {preview.data ? (
          <FittedSheet sheet={preview.data} busy={!current} />
        ) : (
          <div className="labels-stage">
            <p className="labels-empty" role={preview.isError ? 'alert' : 'status'}>
              {preview.isError ? 'Previzualizarea nu s-a încărcat. Poți deschide foaia salvată.' : 'Se încarcă previzualizarea…'}
            </p>
          </div>
        )}
        <footer className="labels-actions">
          <Button asChild variant="outline" size="sm">
            <Link to="/labels/order/$order" params={{ order: parcel.order }} search={{ date }} target="_blank" rel="noopener">
              Toate foile comenzii
            </Link>
          </Button>
          <Button asChild variant="outline" size="sm">
            <Link to="/labels/parcel/$order/$n" params={parcel} search={{ date }} target="_blank" rel="noopener">
              Deschide foaia
            </Link>
          </Button>
          <Button type="button" size="sm" className="labels-print" disabled={pending || !current} onClick={() => window.print()}>
            Printează A6
          </Button>
          {isDirty && <small className="labels-print-note">„Printează A6” folosește previzualizarea. Linkurile deschid foile salvate.</small>}
        </footer>
      </div>
      {preview.data && <PrintSheets sheets={[preview.data]} format="a6" />}
    </>
  )
}

/**
 * Coletul ales: sus, codul, al câtelea e, clientul și transportul, cu drum spre coletul vecin din listă; dedesubt,
 * corecturile și previzualizarea (Editor), după ce vin câmpurile foii.
 */
export function ParcelEditor({ parcel, date, entry, previous, next, onStep, arrowKeys }: Props) {
  const fields = useQuery(getGetApiParcelsOrderNQueryOptions(parcel.order, parcel.n, { date }))
  const [{ pending, dirty }, setState] = useState<EditorState>({ pending: false, dirty: false })
  const code = codeOf(parcel)

  // săgețile duc la coletul vecin, cât focusul nu e într-un câmp, un buton, un link sau în listă
  useEffect(() => {
    if (!arrowKeys || pending) return
    function onKeyDown(event: KeyboardEvent) {
      if (event.defaultPrevented || event.altKey || event.ctrlKey || event.metaKey) return
      if (event.target instanceof Element && event.target.closest('input, textarea, select, button, a, .labels-list')) return
      const delta = { ArrowRight: 1, ArrowDown: 1, ArrowLeft: -1, ArrowUp: -1 }[event.key]
      if (!delta) return
      event.preventDefault()
      const neighbour = delta > 0 ? next : previous
      if (neighbour) onStep(neighbour)
    }
    document.addEventListener('keydown', onKeyDown)
    return () => document.removeEventListener('keydown', onKeyDown)
  }, [arrowKeys, pending, previous, next, onStep])

  return (
    <>
      <header className="labels-preview-head">
        <div>
          <h2 className="labels-code" id="labels-code" tabIndex={-1}>
            Colet {code}
            {entry && (
              <span>
                {' '}
                · {entry.parcel.n} din {entry.order.parcels.length}
              </span>
            )}
          </h2>
          <div className="labels-meta">{entry ? `${entry.order.client} · ${entry.order.city} · ${entry.group.title}` : 'Colet din afara listei de azi.'}</div>
          {entry && (
            <div className="labels-meta">
              {entry.parcel.dims} · {formatNumber(entry.parcel.kg)} kg
            </div>
          )}
          <div className="labels-dirty" role="status">
            {dirty ? 'Corecturi nesalvate' : ''}
          </div>
        </div>
        <ButtonGroup className="labels-neighbors" aria-label="Navigare între colete">
          <Button type="button" variant="outline" size="sm" className="is-previous" aria-label="Coletul anterior" disabled={pending || !previous} onClick={() => previous && onStep(previous)}>
            <Icon name="chevron-right" />
          </Button>
          <Button type="button" variant="outline" size="sm" aria-label="Coletul următor" disabled={pending || !next} onClick={() => next && onStep(next)}>
            <Icon name="chevron-right" />
          </Button>
        </ButtonGroup>
      </header>
      <div className="labels-body">
        {fields.data ? (
          <Editor parcel={parcel} date={date} fields={fields.data} onState={setState} />
        ) : (
          <div className="labels-form">
            {fields.isError ? (
              <p className="alert alert-danger m-3" role="alert">
                {message(fields.error)}
              </p>
            ) : (
              <p className="labels-empty" role="status">
                Se încarcă datele coletului…
              </p>
            )}
          </div>
        )}
      </div>
    </>
  )
}
