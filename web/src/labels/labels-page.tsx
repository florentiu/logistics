import { useSuspenseQuery } from '@tanstack/react-query'
import { getRouteApi } from '@tanstack/react-router'
import { useCallback, useEffect, useLayoutEffect, useRef, useState, type FormEvent } from 'react'
import { useGetApiParcelsSuspense, type ParcelGroup } from '../api/generated.ts'
import { ButtonGroup } from '../components/ui/button-group.tsx'
import { Button } from '../components/ui/button.tsx'
import { laneOf, lanesOf, type Lane } from '../planning/lanes.ts'
import { planQuery } from '../planning/plan-query.ts'
import { DateField } from '../ui/date-field.tsx'
import { count, formatNumber, tomorrow } from '../ui/format.ts'
import { useMediaQuery } from '../ui/media.ts'
import { ParcelEditor } from './parcel-editor.tsx'
import { codeOf, entryOf, filterGroups, firstParcel, neighbourOf, parcelOf, parcelsIn, type ParcelRef } from './parcel-list.ts'
import { Input } from '../components/ui/input.tsx'

const route = getRouteApi('/_app/labels/')

/** Ce se vede pe ecran îngust: lista, formularul sau foaia. */
type View = 'list' | 'edit' | 'preview'

const views: { view: View; label: string; controls: string }[] = [
  { view: 'list', label: 'Listă', controls: 'labels-parcels' },
  { view: 'edit', label: 'Editează', controls: 'labels-editor' },
  { view: 'preview', label: 'Previzualizare', controls: 'labels-sheet' },
]

/** Grupurile listei: cursa sau transportatorul (în culoarea lui), apoi comenzile, fiecare cu coletele ei. */
function ParcelGroups({ groups, lanes, selected, onSelect }: { groups: ParcelGroup[]; lanes: Lane[]; selected: string | null; onSelect: (parcel: ParcelRef) => void }) {
  return groups.map((group) => (
    <section key={group.id} className="labels-group">
      <header className="labels-group-head">
        <span className={`method-dot lane-${laneOf(lanes, group.method).color}`} />
        <h2>{group.title}</h2>
        <span>
          {count(
            group.orders.reduce((sum, order) => sum + order.parcels.length, 0),
            'colet',
            'colete',
          )}
        </span>
      </header>
      {group.orders.map((order) => (
        <div key={order.id} className="labels-order">
          <div className="labels-order-head">
            {order.stop !== null && <span className="order-stop">{order.stop}</span>}
            <span className="order-id">{order.id}</span>
          </div>
          <div className="labels-order-client">
            {order.client} · {order.city}
          </div>
          <div className="labels-chips">
            {order.parcels.map((parcel) => {
              const active = parcel.code === selected
              return (
                <button
                  key={parcel.n}
                  type="button"
                  className={`labels-chip${active ? ' is-active' : ''}${parcel.edited ? ' is-edited' : ''}`}
                  title={`${parcel.dims} · ${formatNumber(parcel.kg)} kg`}
                  aria-label={`Colet ${parcel.code}`}
                  aria-pressed={active}
                  aria-description={parcel.edited ? 'Cu corecturi salvate' : undefined}
                  onClick={() => onSelect({ order: order.id, n: parcel.n })}
                >
                  {parcel.n}
                </button>
              )
            })}
          </div>
        </div>
      ))}
    </section>
  ))
}

/**
 * Foi colete: coletele din planul de azi, pe transport (căutate după comandă, client, localitate sau cod), și foaia
 * celui ales, cu corecturile și previzualizarea. Coletul ales și ziua livrării de pe foi (implicit mâine) stau în
 * adresă (?parcel=, ?date=); din Curse, ?trip= alege primul colet al cursei. Pe ecran îngust, lista, formularul sau
 * foaia.
 */
export function LabelsPage() {
  const search = route.useSearch()
  const navigate = route.useNavigate()
  const { data } = useGetApiParcelsSuspense() // încărcate deja de rută
  const { data: plan } = useSuspenseQuery(planQuery(undefined))
  const compact = useMediaQuery('(max-width: 1199.98px)')
  const [query, setQuery] = useState('')
  const [view, setView] = useState<View>('list')
  const list = useRef<HTMLDivElement>(null)
  // coletul a cărui foaie primește focusul când apare (ales din listă pe ecran îngust)
  const focusOn = useRef<string | null>(null)
  const lanes = plan ? lanesOf(plan.settings) : []
  const shown = filterGroups(data.groups, query)
  const results = parcelsIn(shown)
  const orders = shown.reduce((sum, group) => sum + group.orders.length, 0)
  const selected = search.parcel !== undefined ? parcelOf(search.parcel) : firstParcel(data.groups, search.trip)
  const code = selected && codeOf(selected)

  const select = useCallback(
    (parcel: ParcelRef, show?: View) => {
      if (show) {
        focusOn.current = codeOf(parcel)
        setView(show)
      }
      void navigate({ search: (previous) => ({ ...previous, parcel: codeOf(parcel), trip: undefined }), replace: true })
    },
    [navigate],
  )

  function chooseDay(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const date = String(new FormData(event.currentTarget).get('date') ?? '')
    void navigate({ search: (previous) => ({ ...previous, date: date === tomorrow() ? undefined : date }), replace: true })
  }

  // coletul ales rămâne în vedere în listă; ales din listă pe ecran îngust, focusul trece pe foaia lui
  useEffect(() => {
    if (!compact) list.current?.querySelector('.labels-chip.is-active')?.scrollIntoView({ block: 'nearest' })
  }, [code, compact])
  useLayoutEffect(() => {
    if (focusOn.current === null || focusOn.current !== code) return
    focusOn.current = null
    document.getElementById('labels-code')?.focus({ preventScroll: true })
  }, [code, view])

  return (
    <div className="labels-page" data-view={view}>
      <title>Foi colete · Logistics</title>
      <ButtonGroup className="labels-views" aria-label="Flux foi colete">
        {views.map((each) => (
          <Button
            key={each.view}
            type="button"
            variant="outline"
            size="sm"
            aria-pressed={view === each.view}
            aria-controls={each.controls}
            disabled={each.view !== 'list' && !selected}
            onClick={() => setView(each.view)}
          >
            {each.label}
          </Button>
        ))}
      </ButtonGroup>

      <aside className="app-card labels-panel" id="labels-parcels" aria-label="Coletele din plan">
        <div className="labels-tools list-filters">
          <div className="list-filter">
            <label htmlFor="labels-search">Caută</label>
            <Input
              size="sm"
              type="search"
              id="labels-search"
              placeholder="Comandă, client, localitate sau colet"
              value={query}
              onChange={(event) => setQuery(event.currentTarget.value)}
            />
          </div>
          <form key={search.date} className="list-filter" onSubmit={chooseDay} aria-label="Ziua livrării">
            <label id="labels-date-label" htmlFor="labels-date">
              Data livrării
            </label>
            <DateField id="labels-date" name="date" value={search.date ?? tomorrow()} />
          </form>
        </div>
        <div className="labels-list" role="region" aria-label="Lista coletelor" tabIndex={0} ref={list}>
          {shown.length ? (
            <ParcelGroups groups={shown} lanes={lanes} selected={code} onSelect={(parcel) => select(parcel, compact ? 'preview' : undefined)} />
          ) : (
            <p className="labels-empty">{query.trim() ? 'Niciun colet pentru căutarea introdusă.' : 'Nu sunt colete în planul de azi.'}</p>
          )}
        </div>
        <div className="list-footer small text-body-secondary">
          {count(results.length, 'colet', 'colete')} · {count(orders, 'comandă', 'comenzi')}
        </div>
      </aside>

      <section className="app-card labels-preview" aria-label="Foaia coletului">
        {selected ? (
          <ParcelEditor
            key={`${code}|${search.date ?? ''}`}
            parcel={selected}
            date={search.date}
            entry={entryOf(data.groups, selected)}
            previous={neighbourOf(results, selected, -1)}
            next={neighbourOf(results, selected, 1)}
            onStep={select}
            arrowKeys={!compact || view !== 'list'}
          />
        ) : (
          <p className="labels-empty">Alege un colet din listă.</p>
        )}
      </section>
    </div>
  )
}
