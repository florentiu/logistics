import { Link, getRouteApi, useBlocker } from '@tanstack/react-router'
import { useRef, useState, type FormEvent } from 'react'
import { flushSync } from 'react-dom'
import {
  useGetApiCountsIdDifferences,
  useGetApiCountsIdSuspense,
  usePostApiCountsIdCancel,
  usePostApiCountsIdClose,
  usePostApiCountsIdLocationsCode,
  type CountedRequest,
  type CountLocationEntry,
  type CountSheetResponse,
} from '../api/generated.ts'
import { TitleActions } from '../shell/title-actions.tsx'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { count, dayTimeOf, formatNumber } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { toast } from '../ui/toast.ts'

const route = getRouteApi('/_app/warehouse/locations/counts/$id')

const cardId = (code: string) => `count-${code}`
const signed = (difference: number) => `${difference > 0 ? '+' : '−'}${formatNumber(Math.abs(difference))}`

/**
 * Ce s-a găsit pe un raft: câte un câmp pe produs, „+ Alt produs” pentru ce nu era acolo, „Gol” și
 * „Salvează”. Pornește din nou după fiecare numărare salvată (cheia lui e ora numărării), așa că un raft
 * salvat arată ce s-a salvat, iar ce e scris și nesalvat pe alte rafturi rămâne.
 */
function CountForm({ sheet, location, onSaved }: { sheet: CountSheetResponse; location: CountLocationEntry; onSaved: (code: string) => void }) {
  const save = usePostApiCountsIdLocationsCode()
  const [extras, setExtras] = useState<number[]>([])
  const lastExtra = useRef(0)
  const counted = location.countedAt !== null

  async function send(form: HTMLFormElement, empty: boolean) {
    const data = new FormData(form)
    const products: CountedRequest[] = []
    for (const [index, line] of location.lines.entries()) {
      const value = empty ? '0' : String(data.get(`found-${index}`) ?? '')
      if (value === '') {
        form.querySelector<HTMLInputElement>(`[name="found-${index}"]`)?.focus()
        toast(`${location.code}: scrie cât ai găsit din fiecare produs (0 dacă nu e).`, 'warning')
        return
      }
      products.push({ product: line.product, quantity: Number(value), name: null, unit: null })
    }
    for (const key of empty ? [] : extras) {
      const product = String(data.get(`extra-product-${key}`) ?? '').trim()
      const quantity = String(data.get(`extra-quantity-${key}`) ?? '')
      if (!product && !quantity) continue
      products.push({
        product,
        quantity: quantity === '' ? null : Number(quantity),
        name: String(data.get(`extra-name-${key}`) ?? '').trim() || null,
        unit: String(data.get(`extra-unit-${key}`) ?? '').trim() || null,
      })
    }
    try {
      const answer = await save.mutateAsync({ id: sheet.id, code: location.code, data: { products } })
      toast(`${location.code}: numărat (${answer.counted} din ${answer.total}).`)
      onSaved(location.code)
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    }
  }

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    void send(event.currentTarget, false)
  }

  return (
    <form className="count-form" onSubmit={submit} noValidate>
      {location.lines.length > 0 ? (
        <ul className="quantity-lines">
          {location.lines.map((line, index) => (
            <li key={line.product} className="quantity-line">
              <div className="quantity-product">
                <strong>{line.name}</strong>
                <span className="quantity-meta">
                  <span className="mono">{line.product}</span>
                  {line.expected !== null && ` · era ${formatNumber(line.expected)} ${line.unit}`}
                </span>
              </div>
              <label className="quantity-field">
                <span>Găsit ({line.unit})</span>
                <input
                  className="form-control"
                  type="number"
                  name={`found-${index}`}
                  inputMode="decimal"
                  defaultValue={line.counted ?? ''}
                  min={0}
                  step="any"
                  aria-label={`Găsit: ${line.name} pe ${location.code}`}
                />
              </label>
              <Difference expected={line.expected} counted={line.counted} />
            </li>
          ))}
        </ul>
      ) : (
        <p className="count-empty">Gol la pornirea inventarului. Dacă găsești ceva, adaugă cu „+ Alt produs”.</p>
      )}
      {extras.length > 0 && (
        <div className="count-extras">
          {extras.map((key, index) => (
            <div key={key} className="count-extra">
              <label className="quantity-field">
                <span>Cod produs</span>
                <input
                  type="text"
                  name={`extra-product-${key}`}
                  className="form-control mono"
                  autoCapitalize="characters"
                  spellCheck={false}
                  autoFocus={index === extras.length - 1}
                />
              </label>
              <label className="quantity-field">
                <span>Nume (dacă nu e știut)</span>
                <input className="form-control" type="text" name={`extra-name-${key}`} maxLength={120} />
              </label>
              <label className="quantity-field">
                <span>Unitate</span>
                <input className="form-control" type="text" name={`extra-unit-${key}`} maxLength={10} placeholder="BUC" />
              </label>
              <label className="quantity-field">
                <span>Găsit</span>
                <input className="form-control" type="number" name={`extra-quantity-${key}`} inputMode="decimal" min={0} step="any" />
              </label>
            </div>
          ))}
        </div>
      )}
      <div className="count-buttons">
        <button type="button" className="btn btn-sm btn-outline-secondary" onClick={() => setExtras((previous) => [...previous, ++lastExtra.current])}>
          + Alt produs
        </button>
        <button
          type="button"
          className="btn btn-sm btn-outline-secondary"
          disabled={save.isPending}
          onClick={(event) => void send(event.currentTarget.form!, true)}
        >
          Gol
        </button>
        <button type="submit" className="btn btn-sm btn-primary" disabled={save.isPending}>
          {counted ? 'Salvează din nou' : 'Salvează'}
        </button>
      </div>
    </form>
  )
}

/** Cât s-a găsit în plus (verde) sau în minus (roșu) față de cât era; nimic, dacă nu se știe sau e la fel. */
function Difference({ expected, counted }: { expected: number | null; counted: number | null }) {
  const difference = expected !== null && counted !== null ? counted - expected : 0
  return difference ? <span className={difference > 0 ? 'count-plus' : 'count-minus'}>{signed(difference)}</span> : null
}

/** Fișa unui raft: codul, dacă și când s-a numărat și, cât inventarul e deschis, formularul numărării. */
function LocationCard({
  sheet,
  location,
  hidden,
  onSaved,
}: {
  sheet: CountSheetResponse
  location: CountLocationEntry
  hidden: boolean
  onSaved: (code: string) => void
}) {
  const counted = location.countedAt !== null
  const open = sheet.status === 'open'
  return (
    <section
      id={cardId(location.code)}
      className={`app-card count-location ${counted ? 'is-counted' : ''}`}
      aria-labelledby={`${cardId(location.code)}-title`}
      hidden={hidden}
    >
      <header className="app-card-head">
        <h2 id={`${cardId(location.code)}-title`} className="mono">
          {location.code}
        </h2>
        <StatusChip title={counted ? `Numărat · ${location.countedBy}, ${dayTimeOf(location.countedAt!)}` : 'De numărat'} tone={counted ? 'success' : ''} />
      </header>
      {open ? (
        <CountForm key={location.countedAt ?? 'nenumărat'} sheet={sheet} location={location} onSaved={onSaved} />
      ) : location.lines.length > 0 ? (
        <ul className="quantity-lines">
          {location.lines.map((line) => (
            <li key={line.product} className="quantity-line">
              <div className="quantity-product">
                <strong>{line.name}</strong>
                <span className="quantity-meta">
                  <span className="mono">{line.product}</span>
                  {line.expected !== null && ` · era ${formatNumber(line.expected)} ${line.unit}`}
                </span>
              </div>
              <span className="mono">{line.counted !== null ? `${formatNumber(line.counted)} ${line.unit}` : 'nenumărat'}</span>
              <Difference expected={line.expected} counted={line.counted} />
            </li>
          ))}
        </ul>
      ) : (
        <p className="count-empty">Gol.</p>
      )}
    </section>
  )
}

/** Închiderea: întâi diferențele (și ce mai e de numărat: atunci nu se poate închide), apoi stocul se schimbă. */
function CloseDialog({ sheet, onClose }: { sheet: CountSheetResponse; onClose: () => void }) {
  const differences = useGetApiCountsIdDifferences(sheet.id)
  const close = usePostApiCountsIdClose()
  const uncounted = differences.data?.uncounted ?? []

  return (
    <ActionDialog
      title={`Închizi inventarul ${sheet.number}`}
      submit="Închide inventarul"
      ready={differences.isSuccess && uncounted.length === 0}
      onClose={onClose}
      onSubmit={async () => {
        await close.mutateAsync({ id: sheet.id })
        toast(`Inventarul ${sheet.number} e închis: ${count(differences.data?.differences.length ?? 0, 'diferență', 'diferențe')} în stoc.`)
      }}
    >
      {differences.isPending && <p>Se încarcă diferențele…</p>}
      {differences.isError && <p role="alert">{differences.error.message}</p>}
      {uncounted.length > 0 && (
        <p className="alert alert-warning">
          Mai {uncounted.length === 1 ? 'e de numărat raftul' : `sunt de numărat ${uncounted.length} rafturi:`}{' '}
          <span className="mono">
            {uncounted.slice(0, 12).join(', ')}
            {uncounted.length > 12 ? ' …' : ''}
          </span>
          .
        </p>
      )}
      {differences.data &&
        (differences.data.differences.length > 0 ? (
          <>
            <p>Diferențele intră în stoc (ajustări, cu numărul inventarului), apoi rafturile se deblochează.</p>
            <ul className="quantity-lines">
              {differences.data.differences.map((difference) => (
                <li key={`${difference.location}-${difference.product}`}>
                  <div>
                    <strong>{difference.name}</strong>
                    <span className="quantity-meta">
                      <span className="mono">
                        {difference.location} · {difference.product}
                      </span>{' '}
                      · era {formatNumber(difference.expected)}, găsit {formatNumber(difference.counted)} {difference.unit}
                    </span>
                  </div>
                  <span className={difference.difference > 0 ? 'count-plus' : 'count-minus'}>
                    {signed(difference.difference)} {difference.unit}
                  </span>
                </li>
              ))}
            </ul>
          </>
        ) : (
          <p>Nicio diferență: stocul rămâne cum e, rafturile se deblochează.</p>
        ))}
    </ActionDialog>
  )
}

function CancelDialog({ sheet, onClose }: { sheet: CountSheetResponse; onClose: () => void }) {
  const cancel = usePostApiCountsIdCancel()
  return (
    <ActionDialog
      title={`Anulezi inventarul ${sheet.number}`}
      submit="Anulează inventarul"
      onClose={onClose}
      onSubmit={async () => {
        await cancel.mutateAsync({ id: sheet.id })
        toast(`Inventarul ${sheet.number} e anulat.`)
      }}
    >
      <p>Ce s-a numărat se pierde, stocul rămâne cum e, iar rafturile se deblochează (cele blocate dinainte rămân blocate).</p>
    </ActionDialog>
  )
}

/**
 * Foaia unui inventar: rafturile, în ordinea drumului, fiecare cu produsele lui și cât s-a găsit, trimise raft
 * cu raft; câmpul de sus duce la raftul scanat, „Doar ce e de numărat” ascunde rafturile gata, iar după o
 * numărare pagina trece la următorul raft. Cât sunt cantități scrise și nesalvate, plecarea întreabă întâi.
 */
export function CountSheetPage() {
  const { id } = route.useParams()
  const { data: sheet } = useGetApiCountsIdSuspense(id) // încărcată deja de rută
  const [onlyLeft, setOnlyLeft] = useState(false)
  const [dialog, setDialog] = useState<'close' | 'cancel' | null>(null)
  const cards = useRef<HTMLDivElement>(null)
  const open = sheet.status === 'open'
  const counted = sheet.locations.filter((location) => location.countedAt !== null).length

  // o cantitate scrisă și nesalvată: un câmp altfel decât a venit de pe server
  const dirty = () => [...(cards.current?.querySelectorAll('input') ?? [])].some((input) => input.value !== input.defaultValue)
  useBlocker({
    shouldBlockFn: () => dirty() && !window.confirm('Ai cantități scrise și nesalvate. Pleci oricum?'),
    enableBeforeUnload: dirty,
    disabled: !open,
  })

  /** Duce la fișa unui raft (și o arată, dacă era ascunsă), cu primul câmp gata de scris. */
  function goTo(code: string) {
    const target = document.getElementById(cardId(code))
    if (!target) return false
    if (target.hidden) flushSync(() => setOnlyLeft(false))
    target.scrollIntoView({ block: 'start', behavior: 'smooth' })
    target.animate([{ boxShadow: '0 0 0 2px var(--app-accent)' }, { boxShadow: '0 0 0 2px transparent' }], { duration: 1600 })
    ;(target.querySelector('input') ?? target.querySelector('button'))?.focus({ preventScroll: true })
    return true
  }

  // după o numărare: următorul raft de numărat (după el, apoi de la început)
  function saved(code: string) {
    const index = sheet.locations.findIndex((location) => location.code === code)
    const left = (location: CountLocationEntry) => location.countedAt === null && location.code !== code
    const next = sheet.locations.slice(index + 1).find(left) ?? sheet.locations.find(left)
    if (next) goTo(next.code)
  }

  function scan(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const input = event.currentTarget.elements.namedItem('code') as HTMLInputElement
    const code = input.value.trim().toUpperCase()
    if (!code) return
    if (goTo(code)) input.value = ''
    else toast(`Raftul ${code} nu e în inventarul ${sheet.number}.`, 'warning')
  }

  return (
    <div className="count-sheet">
      <title>{`Inventar ${sheet.number} · Logistics`}</title>
      <TitleActions>
        <Link to="/warehouse/locations/counts" className="btn btn-sm btn-outline-secondary">
          Toate inventarele
        </Link>
      </TitleActions>
      <section className="app-card count-toolbar" aria-label={`Inventarul ${sheet.number}`}>
        <div className="count-summary">
          <StatusChip title={sheet.statusTitle} tone={sheet.status === 'closed' ? 'success' : open ? 'warning' : ''} />
          <span>
            Început {dayTimeOf(sheet.startedAt)} de {sheet.startedBy}
            {sheet.blind && ' · numărătoare oarbă'}
          </span>
          {sheet.closedAt && (
            <span>
              {sheet.statusTitle} {dayTimeOf(sheet.closedAt)} de {sheet.closedBy}
            </span>
          )}
          <strong className="mono">
            {counted} / {sheet.locations.length}
          </strong>
          <span>rafturi numărate</span>
        </div>
        {open && (
          <>
            <form className="count-scan" onSubmit={scan} autoComplete="off">
              <label htmlFor="count-scan" className="visually-hidden">
                Raftul
              </label>
              <input
                type="search"
                id="count-scan"
                name="code"
                className="form-control form-control-sm mono"
                placeholder="Scanează raftul (A-01-2)"
                autoCapitalize="characters"
                spellCheck={false}
              />
              <button type="submit" className="btn btn-sm btn-outline-secondary">
                Du-mă la el
              </button>
            </form>
            <label className="form-check form-switch count-filter">
              <input className="form-check-input" type="checkbox" role="switch" checked={onlyLeft} onChange={(event) => setOnlyLeft(event.target.checked)} />
              <span className="form-check-label">Doar ce e de numărat</span>
            </label>
            <div className="count-actions">
              <button type="button" className="btn btn-sm btn-outline-danger" onClick={() => setDialog('cancel')} aria-haspopup="dialog">
                Anulează inventarul
              </button>
              <button type="button" className="btn btn-sm btn-primary" onClick={() => setDialog('close')} aria-haspopup="dialog">
                Închide inventarul
              </button>
            </div>
          </>
        )}
      </section>

      <div ref={cards} className="count-locations" aria-live="polite">
        {sheet.locations.map((location) => (
          <LocationCard key={location.code} sheet={sheet} location={location} hidden={onlyLeft && location.countedAt !== null} onSaved={saved} />
        ))}
        {onlyLeft && counted === sheet.locations.length && (
          <p className="list-panel app-card count-empty">Toate rafturile sunt numărate: închide inventarul.</p>
        )}
      </div>

      {dialog === 'close' && <CloseDialog sheet={sheet} onClose={() => setDialog(null)} />}
      {dialog === 'cancel' && <CancelDialog sheet={sheet} onClose={() => setDialog(null)} />}
    </div>
  )
}
