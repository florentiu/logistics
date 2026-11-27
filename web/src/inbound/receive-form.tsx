import { useBlocker, useNavigate } from '@tanstack/react-router'
import { useRef, useState, type FormEvent } from 'react'
import { usePostApiArrivalsIdReceive, type ArrivalLineEntry, type ArrivalResponse, type BatchRequest } from '../api/generated.ts'
import { count, formatNumber } from '../ui/format.ts'
import { toast } from '../ui/toast.ts'

/** Un lot al marfii bune, cum se scrie: numărul, data expirării și cantitatea (doar când sunt mai multe loturi). */
type Lot = { key: number; batch: string; expires: string; quantity: string }

/** Ce s-a scris pentru un produs: cât a venit, cât e deteriorat și loturile. */
type Input = { received: string; damaged: string; lots: Lot[] }

const amount = (value: string) => Number(value || 0)

/** Diferența unui produs, ca pe server (ArrivalLine.Issue): „lipsă 4 BUC, deteriorat 1 BUC”; goală: niciuna. */
function differenceOf(line: ArrivalLineEntry, input: Input): string[] {
  const received = amount(input.received)
  const damaged = amount(input.damaged)
  const quantity = (value: number) => `${formatNumber(value)} ${line.unit}`
  return [
    ...(received < line.expected ? [`lipsă ${quantity(line.expected - received)}`] : []),
    ...(received > line.expected ? [`în plus ${quantity(received - line.expected)}`] : []),
    ...(damaged > 0 ? [`deteriorat ${quantity(damaged)}`] : []),
  ]
}

/** Loturile de trimis: cele cu număr sau dată; la unul singur, fără cantitate (e toată marfa bună). */
function batchesOf(lots: Lot[]): BatchRequest[] {
  const written = lots
    .filter((lot) => lot.batch.trim() || lot.expires)
    .map((lot) => ({ number: lot.batch.trim().toUpperCase(), expires: lot.expires || null, quantity: lot.quantity === '' ? null : Number(lot.quantity) }))
  return written.length === 1 ? [{ ...written[0]!, quantity: null }] : written
}

/**
 * Recepția, cât se descarcă: pentru fiecare produs cât a venit și cât e deteriorat (implicit, cât s-a
 * anunțat), cu diferența pe loc, și loturile marfii bune. Cât sunt diferențe neconfirmate, plecarea de pe
 * pagină întreabă întâi.
 */
export function ReceiveForm({ arrival }: { arrival: ArrivalResponse }) {
  const navigate = useNavigate()
  const receive = usePostApiArrivalsIdReceive()
  const [inputs, setInputs] = useState<Record<string, Input>>(() =>
    Object.fromEntries(
      arrival.lines.map((line) => [line.code, { received: String(line.expected), damaged: '0', lots: [{ key: 0, batch: '', expires: '', quantity: '' }] }]),
    ),
  )
  const lastLot = useRef(0)
  const saved = useRef(false)
  const rows = useRef(new Map<string, HTMLLIElement>())
  const shown = useRef(-1) // diferența arătată ultima dată de „Vezi diferențele”
  const issues = arrival.lines.filter((line) => differenceOf(line, inputs[line.code]!).length > 0)

  useBlocker({
    shouldBlockFn: () => !saved.current && !window.confirm('Recepția nu e confirmată. Pleci fără să o confirmi?'),
    enableBeforeUnload: issues.length > 0,
    disabled: issues.length === 0,
  })

  const change = (code: string, next: Partial<Input>) => setInputs((previous) => ({ ...previous, [code]: { ...previous[code]!, ...next } }))
  const changeLot = (code: string, key: number, next: Partial<Lot>) =>
    setInputs((previous) => ({
      ...previous,
      [code]: { ...previous[code]!, lots: previous[code]!.lots.map((lot) => (lot.key === key ? { ...lot, ...next } : lot)) },
    }))
  const addLot = (code: string) => change(code, { lots: [...inputs[code]!.lots, { key: ++lastLot.current, batch: '', expires: '', quantity: '' }] })
  const removeLot = (code: string, key: number) => change(code, { lots: inputs[code]!.lots.filter((lot) => lot.key !== key) })

  function showNextIssue() {
    if (issues.length === 0) return
    shown.current = (shown.current + 1) % issues.length
    const row = rows.current.get(issues[shown.current]!.code)
    row?.focus({ preventScroll: true })
    row?.scrollIntoView({ block: 'nearest' })
  }

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const lines = Object.fromEntries(
      arrival.lines.map((line) => {
        const input = inputs[line.code]!
        return [line.code, { received: amount(input.received), damaged: amount(input.damaged), batches: batchesOf(input.lots) }]
      }),
    )
    try {
      const done = (await receive.mutateAsync({ id: arrival.id, data: { lines } })).arrival
      saved.current = true
      toast(done.issues ? `${done.number} recepționată, cu ${done.issues} ${done.issues === 1 ? 'diferență' : 'diferențe'}.` : `${done.number} recepționată.`)
      void navigate({ to: '/inbound', search: { date: arrival.date } })
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    }
  }

  return (
    <form className="app-card receive-entry" onSubmit={submit} noValidate>
      <ul className="quantity-lines" aria-label="Produse de recepționat">
        {arrival.lines.map((line) => {
          const input = inputs[line.code]!
          const difference = differenceOf(line, input)
          return (
            <li
              key={line.code}
              ref={(element) => {
                if (element) rows.current.set(line.code, element)
                return () => {
                  rows.current.delete(line.code)
                }
              }}
              tabIndex={-1}
              className="quantity-line receive-line"
            >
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
                    className="form-control"
                    type="number"
                    inputMode="decimal"
                    min={0}
                    step="any"
                    value={input.received}
                    onChange={(event) => change(line.code, { received: event.target.value })}
                    aria-label={`Primit: ${line.name}`}
                    required
                  />
                </label>
                <label className="quantity-field">
                  <span>Deteriorat</span>
                  <input
                    className="form-control"
                    type="number"
                    inputMode="decimal"
                    min={0}
                    step="any"
                    value={input.damaged}
                    onChange={(event) => change(line.code, { damaged: event.target.value })}
                    aria-label={`Deteriorat: ${line.name}`}
                  />
                </label>
              </div>
              <span className={difference.length ? 'receive-difference text-danger' : 'receive-difference cell-muted'}>
                {difference.length ? difference.join(', ') : '—'}
              </span>
              {/* lotul și data expirării, dacă marfa le are; „+ Alt lot” împarte marfa bună pe loturi */}
              <div className="receive-lots">
                {input.lots.map((lot, index) => (
                  <div key={lot.key} className="receive-lot">
                    <label className="quantity-field receive-lot-number">
                      <span>Lot</span>
                      <input
                        type="text"
                        className="form-control mono"
                        maxLength={40}
                        autoCapitalize="characters"
                        spellCheck={false}
                        value={lot.batch}
                        onChange={(event) => changeLot(line.code, lot.key, { batch: event.target.value })}
                        aria-label={`Lotul: ${line.name}`}
                        autoFocus={lot.key > 0}
                      />
                    </label>
                    <label className="quantity-field">
                      <span>Expiră</span>
                      <input
                        className="form-control"
                        type="date"
                        value={lot.expires}
                        onChange={(event) => changeLot(line.code, lot.key, { expires: event.target.value })}
                        aria-label={`Data expirării: ${line.name}`}
                      />
                    </label>
                    {input.lots.length > 1 && (
                      <label className="quantity-field">
                        <span>Cantitate</span>
                        <input
                          className="form-control"
                          type="number"
                          inputMode="decimal"
                          min={0}
                          step="any"
                          value={lot.quantity}
                          onChange={(event) => changeLot(line.code, lot.key, { quantity: event.target.value })}
                          aria-label={`Cantitatea lotului: ${line.name}`}
                        />
                      </label>
                    )}
                    {index > 0 && (
                      <button
                        type="button"
                        className="btn btn-sm btn-outline-secondary icon-btn"
                        onClick={() => removeLot(line.code, lot.key)}
                        aria-label="Scoate lotul"
                      >
                        ×
                      </button>
                    )}
                  </div>
                ))}
                <button type="button" className="btn btn-sm btn-link receive-add-lot" onClick={() => addLot(line.code)}>
                  + Alt lot
                </button>
              </div>
            </li>
          )
        })}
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
        <button type="submit" className="btn btn-sm btn-primary" disabled={receive.isPending}>
          {receive.isPending ? 'Se trimite…' : 'Confirmă recepția'}
        </button>
      </div>
    </form>
  )
}
