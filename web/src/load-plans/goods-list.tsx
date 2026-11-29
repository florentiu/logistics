import { keepPreviousData } from '@tanstack/react-query'
import { Modal } from 'bootstrap'
import { useEffect, useLayoutEffect, useRef, useState, type CSSProperties, type Dispatch } from 'react'
import { useGetApiLoadPlansProducts, type ProductSheetResponse } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { formatDecimal } from '../ui/format.ts'
import { Icon } from '../ui/icon.tsx'
import { ModalFrame } from '../ui/modal.tsx'
import { goodsFromChoice, goodsFromProduct, goodsStates, type DraftGoods, type EditorAction, type EditorState, type GoodsField } from './load-plan-editor.ts'
import { NAME_MAX } from './spaces.ts'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'

const KIND = { pallet: 'Palet', box: 'Cutie' } as const
/** Pauza în tastare după care se caută produsele. */
const SEARCH_AFTER_MS = 200
// la un produs din fișe, măsurile, greutatea și stivuirea sunt ale fișei: se văd, nu se schimbă aici
const SHEET_FIELDS = new Set(['length', 'width', 'height', 'weight', 'stackable'])
const locked = (goods: DraftGoods, field: string) => goods.product !== null && SHEET_FIELDS.has(field)
const fieldId = (goods: DraftGoods, field: string) => `goods-${goods.id}-${field}`

/** Produsele din fișe cu paletul complet, căutate după cod sau denumire; ales, unul se adaugă după închidere. */
function ProductDialog({ onClose }: { onClose: (sheet: ProductSheetResponse | null) => void }) {
  const dialog = useRef<HTMLDivElement>(null)
  const picked = useRef<ProductSheetResponse | null>(null)
  const [query, setQuery] = useState('')
  const [searched, setSearched] = useState('')
  const products = useGetApiLoadPlansProducts({ q: searched }, { query: { placeholderData: keepPreviousData } })

  useEffect(() => {
    const timer = window.setTimeout(() => setSearched(query), SEARCH_AFTER_MS)
    return () => window.clearTimeout(timer)
  }, [query])

  function pick(sheet: ProductSheetResponse) {
    picked.current = sheet
    if (dialog.current) Modal.getInstance(dialog.current)?.hide()
  }

  const found = products.data?.products ?? []
  return (
    <ModalFrame element={dialog} onClose={() => onClose(picked.current)} labelledBy="loadplan-product-title">
      <div className="modal-content">
        <div className="modal-header">
          <h2 id="loadplan-product-title" className="modal-title fs-6">
            Produs din fișe
          </h2>
          <button type="button" className="btn-close" data-bs-dismiss="modal" aria-label="Închide">
            <Icon name="x" />
          </button>
        </div>
        <div className="modal-body">
          <label className="form-label" htmlFor="loadplan-product-search">
            Codul sau denumirea
          </label>
          <Input
            type="search"
            id="loadplan-product-search"
            autoComplete="off"
            data-autofocus
            value={query}
            onChange={(event) => setQuery(event.currentTarget.value)}
          />
          <ul className="loadplan-products" aria-busy={products.isFetching}>
            {products.isError ? (
              <li className="loadplan-empty text-danger" role="alert">
                {products.error.message}
              </li>
            ) : found.length ? (
              found.map((sheet) => (
                <li key={sheet.code}>
                  <button type="button" className="loadplan-product" onClick={() => pick(sheet)}>
                    <strong>{sheet.name}</strong> <span className="mono">{sheet.code}</span>
                    <span className="loadplan-product-meta">{sheet.summary}</span>
                  </button>
                </li>
              ))
            ) : (
              products.isSuccess && (
                <li className="loadplan-empty">Niciun produs cu paletul complet în fișă (laturile, greutatea și bucățile pe palet). Le completezi în Depozit → Produse.</li>
              )
            )}
          </ul>
        </div>
      </div>
    </ModalFrame>
  )
}

/** O cifră a mărfii; gol: nescrisă. La un produs din fișe, măsurile și greutatea sunt ale fișei. */
function Figure({ goods, field, label, step, dispatch }: { goods: DraftGoods; field: GoodsField; label: string; step: string; dispatch: Dispatch<EditorAction> }) {
  return (
    <Input
      size="sm"
      className="mono"
      type="number"
      id={fieldId(goods, field)}
      min={1}
      step={step}
      value={goods[field] ?? ''}
      disabled={locked(goods, field)}
      aria-label={label}
      title={label}
      placeholder={label.split(' ')[0]}
      onChange={(event) => dispatch({ type: 'goods', id: goods.id, field, value: event.currentTarget.value === '' ? null : Number(event.currentTarget.value) })}
    />
  )
}

/**
 * Marfa simulării: paleți (ISO 6780 sau alt format), cutii fără palet și produse din fișe, fiecare cu culoarea ei din
 * scenă, laturile unei bucăți (mm), greutatea ei (kg), câte sunt și dacă se stivuiește; dedesubt, câte stau în spațiu
 * și câte afară, cu motivul.
 */
export function GoodsList({ state, colors, dispatch }: { state: EditorState; colors: Map<string, string>; dispatch: Dispatch<EditorAction> }) {
  const { goods } = state.draft
  const states = goodsStates(state)
  const [picking, setPicking] = useState(false)
  // marfa nouă: focusul pe primul câmp de completat, după ce apare
  const focusNext = useRef<string | null>(null)

  useLayoutEffect(() => {
    if (!focusNext.current) return
    document.getElementById(focusNext.current)?.focus()
    focusNext.current = null
  }, [goods])

  function add(fresh: DraftGoods, focus: GoodsField) {
    focusNext.current = fieldId(fresh, focus)
    dispatch({ type: 'add', goods: fresh })
  }

  function choose(choice: string) {
    if (choice === 'product') setPicking(true)
    else if (choice) {
      const fresh = goodsFromChoice(choice, goods)
      add(fresh, fresh.length === null ? 'length' : 'height')
    }
  }

  return (
    <>
      <header className="app-card-head loadplan-goods-head">
        <h2 id="loadplan-goods-title">Marfa</h2>
        <label className="visually-hidden" htmlFor="loadplan-add">
          Adaugă marfă
        </label>
        <NativeSelect size="sm" className="loadplan-add" id="loadplan-add" value="" onChange={(event) => choose(event.currentTarget.value)}>
          <option value="">Adaugă…</option>
          <option value="product">Produs din fișe…</option>
          <optgroup label="Paleți (ISO 6780)">
            <option value="pallet:1200:800">Palet EUR · 1200 × 800</option>
            <option value="pallet:1200:1000">Palet industrial · 1200 × 1000</option>
            <option value="pallet:1100:1100">Palet Asia · 1100 × 1100</option>
            <option value="pallet:1219:1016">Palet America · 1219 × 1016</option>
            <option value="pallet">Palet, alt format</option>
          </optgroup>
          <optgroup label="Fără palet">
            <option value="box">Cutie</option>
          </optgroup>
        </NativeSelect>
      </header>
      <ol className="loadplan-goods" aria-labelledby="loadplan-goods-title">
        {goods.length === 0 ? (
          <li className="loadplan-empty">Nicio marfă încă. Alege din „Adaugă…” un palet sau o cutie.</li>
        ) : (
          <>
            {/* antetul coloanelor, aliniat cu câmpurile de dedesubt */}
            <li className="loadplan-goods-line loadplan-goods-sizes loadplan-goods-legend" aria-hidden="true">
              <span>Lungime</span>
              <span className="loadplan-sep">×</span>
              <span>Lățime</span>
              <span className="loadplan-sep">×</span>
              <span>Înălțime</span>
              <span>Kg/buc.</span>
              <span>Bucăți</span>
            </li>
            {goods.map((each) => {
              const status = states.get(each.id)!
              const [text, tone] = !status.ready
                ? ['Completează măsurile, greutatea și bucățile.', 'text-warning']
                : status.outside
                  ? [`${formatDecimal(status.inside, 0)} în spațiu · ${formatDecimal(status.outside, 0)} afară${status.reasons.length ? ` (${status.reasons.join(', ')})` : ''}`, 'text-danger']
                  : [`Toate ${formatDecimal(status.inside, 0)} în spațiu`, 'text-body-secondary']
              return (
                <li key={each.id} className="loadplan-goods-item" style={{ '--goods-color': colors.get(each.id) } as CSSProperties}>
                  <div className="loadplan-goods-line">
                    <span className="loadplan-swatch" aria-hidden="true" />
                    <span className="loadplan-kind" title={each.product ? `Din fișa produsului ${each.product}` : undefined}>
                      {each.product ? 'Produs' : KIND[each.kind]}
                    </span>
                    <Input
                      size="sm"
                      type="text"
                      value={each.name}
                      maxLength={NAME_MAX}
                      aria-label="Numele mărfii"
                      onChange={(event) => dispatch({ type: 'goods-name', id: each.id, name: event.currentTarget.value })}
                    />
                    <Button
                      type="button"
                      variant="outline"
                      size="sm"
                      className="loadplan-remove"
                      aria-label={`Scoate ${each.name}`}
                      title="Scoate marfa"
                      onClick={() => dispatch({ type: 'remove', id: each.id })}
                    >
                      ×
                    </Button>
                  </div>
                  <div className="loadplan-goods-line loadplan-goods-sizes">
                    <Figure goods={each} field="length" label="Lungimea (mm)" step="1" dispatch={dispatch} />
                    <span className="loadplan-sep" aria-hidden="true">
                      ×
                    </span>
                    <Figure goods={each} field="width" label="Lățimea (mm)" step="1" dispatch={dispatch} />
                    <span className="loadplan-sep" aria-hidden="true">
                      ×
                    </span>
                    <Figure goods={each} field="height" label="Înălțimea (mm)" step="1" dispatch={dispatch} />
                    <Figure goods={each} field="weight" label="Kg pe bucată" step="0.001" dispatch={dispatch} />
                    <Figure goods={each} field="quantity" label="Bucăți" step="1" dispatch={dispatch} />
                  </div>
                  <div className="loadplan-goods-line">
                    <label className="form-check form-check-inline mb-0">
                      <input
                        className="form-check-input"
                        type="checkbox"
                        checked={each.stackable}
                        disabled={locked(each, 'stackable')}
                        onChange={(event) => dispatch({ type: 'stackable', id: each.id, stackable: event.currentTarget.checked })}
                      />
                      <span className="form-check-label">Se stivuiește</span>
                    </label>
                    <span className={`loadplan-goods-state ${tone}`}>{text}</span>
                  </div>
                </li>
              )
            })}
          </>
        )}
      </ol>
      <p className="loadplan-hint loadplan-goods-hint">Măsurile unei bucăți (cu paletul), în mm; greutatea, în kg. Când schimbi marfa, așezarea se face din nou.</p>
      {picking && (
        <ProductDialog
          onClose={(sheet) => {
            setPicking(false)
            if (sheet) add(goodsFromProduct(sheet, goods), 'quantity')
          }}
        />
      )}
    </>
  )
}
