import { Link, getRouteApi } from '@tanstack/react-router'
import { useEffect, useMemo, useRef, useState, type CSSProperties, type FormEvent } from 'react'
import {
  useGetApiPicksSuspense,
  useGetApiWarehouseSceneSuspense,
  type LocationProduct,
  type OpenPickEntry,
  type SceneLocation,
  type StorageClass,
  type WarehouseSceneResponse,
} from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import type { Hit, StockState } from '../three/warehouse/view.ts'
import { count, formatNumber } from '../ui/format.ts'
import { useMediaQuery } from '../ui/media.ts'
import { layoutSlots, normalizeLayout, type LayoutRack, type Slot } from './layout.ts'
import { LocationDialog, RackDetails, RelocateDialog } from './location-dialogs.tsx'
import { activityHeat, busiestRows, classLegend, figures, offPlan, pickActivity, sceneStock } from './locations-3d.ts'
import { LocationsViewSwitch } from './locations-page.tsx'
import { PickChooser, PickSimulation } from './pick-simulation.tsx'
import { rackTypeOf } from './rack-types.ts'
import { WarehouseScene } from './warehouse-scene.tsx'
import { Input } from '../components/ui/input.tsx'

const route = getRouteApi('/_app/warehouse/locations/')

/** Fereastra deschisă: blocarea sau deblocarea locației alese, sau mutarea unui produs de pe ea. */
type Open = { kind: 'location'; code: string } | { kind: 'relocate'; from: string; product: LocationProduct }

const found = (total: number) => (total === 1 ? 'O locație găsită' : count(total, 'locație găsită', 'locații găsite'))

function Swatch({ color }: { color?: string }) {
  return <span className="locations-swatch" style={color ? ({ '--swatch': color } as CSSProperties) : undefined} aria-hidden="true" />
}

/** Clasa unui rând sau a unui nivel: „Rând pentru Frig”, „(doar ea)” la una exclusivă. */
function OwnClass({ storageClass }: { storageClass: StorageClass }) {
  return (
    <p className="locations-class">
      <Swatch color={storageClass.color} />
      Rând pentru {storageClass.name}
      {storageClass.mode === 'exclusive' ? ' (doar ea)' : ''}
    </p>
  )
}

/** Câte locații sunt între codurile date: ocupate, libere, blocate. */
function Figures({ codes, stock }: { codes: Iterable<string>; stock: StockState }) {
  const { total, full, free, blocked } = figures(codes, stock)
  return (
    <dl className="locations-figures">
      {(
        [
          ['Locații', total],
          ['Ocupate', full],
          ['Libere', free],
          ['Blocate', blocked],
        ] as const
      ).map(([label, value]) => (
        <div key={label}>
          <dt>{label}</dt>
          <dd>{formatNumber(value)}</dd>
        </div>
      ))}
    </dl>
  )
}

type SummaryProps = {
  scene: WarehouseSceneResponse
  stock: StockState
  slots: Slot[]
  byCode: Map<string, Slot>
  classes: StorageClass[]
  rows: Map<string, number>
  picks: OpenPickEntry[]
  onChoose: (code: string) => void
  onPick: (id: number) => void
}

/**
 * Depozitul pe scurt: ce s-a găsit, cifrele, clasele de marfă, rândurile cele mai folosite, configurația desenată și
 * alegerea unei liste de cules de simulat.
 */
function Summary({ scene, stock, slots, byCode, classes, rows, picks, onChoose, onPick }: SummaryProps) {
  const { legend, unclassified } = classLegend(scene.locations, classes)
  const busiest = busiestRows(rows)
  const missing = offPlan(stock, byCode, scene.outside)
  return (
    <>
      {scene.matches && (
        <section className="locations-found">
          <h3>{scene.matches.length ? found(scene.matches.length) : 'Nicio locație găsită'}</h3>
          {scene.matches.length > 0 && (
            <div className="locations-codes">
              {scene.matches.slice(0, 60).map((code) => (
                <button key={code} type="button" className="stock-place mono" onClick={() => onChoose(code)}>
                  {code}
                </button>
              ))}
            </div>
          )}
        </section>
      )}
      <Figures codes={slots.map((slot) => slot.code)} stock={stock} />
      {(legend.length > 0 || unclassified > 0) && (
        <ul className="locations-legend" role="list" aria-label="Clasele de marfă">
          {legend.map(({ storageClass, count: used }) => (
            <li key={storageClass.id}>
              <Swatch color={storageClass.color} />
              <span>
                {storageClass.name}
                {storageClass.mode === 'exclusive' && <span className="text-body-secondary"> · doar ea</span>}
              </span>
              <span className="mono">{formatNumber(used)}</span>
            </li>
          ))}
          {unclassified > 0 && (
            <li>
              <Swatch />
              <span>Fără clasă</span>
              <span className="mono">{formatNumber(unclassified)}</span>
            </li>
          )}
        </ul>
      )}
      {busiest.length > 0 && (
        <section className="locations-found">
          <h3>Cele mai folosite rânduri ({count(scene.activityDays, 'zi', 'zile')})</h3>
          <ol className="locations-busiest">
            {busiest.map(([row, picks]) => (
              <li key={row}>
                <span className="mono">{row}</span>
                <span>{count(picks, 'culegere', 'culegeri')}</span>
              </li>
            ))}
          </ol>
        </section>
      )}
      <p className="locations-note">
        În recepție: {count(scene.areas.receiving, 'produs', 'produse')} · la expediere: {count(scene.areas.dispatch, 'produs', 'produse')}.
      </p>
      <p className="locations-note">
        {scene.version !== null
          ? `Configurația publicată, versiunea ${scene.version}.`
          : 'Configurația de pornire, făcută din locațiile de acum (nepublicată încă).'}
      </p>
      {missing.length > 0 && (
        <p className="locations-note text-danger">
          {missing.length === 1 ? 'O locație nu e' : count(missing.length, 'locație nu e', 'locații nu sunt')} pe plan:{' '}
          {missing.slice(0, 8).join(', ')}
          {missing.length > 8 ? ' …' : ''}
        </p>
      )}
      <section className="locations-found">
        <h3>Simulează culegerea</h3>
        <p className="locations-note">Traseul stivuitorului pentru o listă de cules: pe unde merge, în ce ordine și cât durează.</p>
        <PickChooser picks={picks} onPick={onPick} />
      </section>
      <p className="locations-hint">Alege o locație în desen: un clic pe ea; tot rândul, din plăcuța lui de sus.</p>
    </>
  )
}

type RackPanelProps = {
  rack: LayoutRack
  codes: string[]
  stock: StockState
  classes: Map<string, StorageClass>
  picks: number
  days: number
  /** „Înapoi la depozit” sau, în simulare, „Înapoi la traseu”. */
  back: string
  onBack: () => void
}

/** Rândul ales: felul raftului, coloanele și nivelurile, clasa lui, ocuparea și culegerile. */
function RackPanel({ rack, codes, stock, classes, picks, days, back, onBack }: RackPanelProps) {
  const own = rack.storageClass ? classes.get(rack.storageClass) : undefined
  const floor = rack.type === 'floor' // la stivuirea la sol, o coloană e un loc
  return (
    <>
      <p className="locations-where">
        {rackTypeOf(rack).label} · {floor ? count(rack.bays.length, 'loc', 'locuri') : count(rack.bays.length, 'coloană', 'coloane')}
        {floor ? '' : ` · ${count(rack.levels.length, 'nivel', 'niveluri')}`}
      </p>
      {own && <OwnClass storageClass={own} />}
      <Figures codes={codes} stock={stock} />
      {picks > 0 && (
        <p className="locations-note">
          {count(picks, 'culegere', 'culegeri')} în ultimele {count(days, 'zi', 'zile')}.
        </p>
      )}
      <div className="locations-actions">
        <Button type="button" variant="outline" size="sm" onClick={onBack}>
          {back}
        </Button>
      </div>
    </>
  )
}

type LocationPanelProps = {
  slot: Slot
  rack: LayoutRack | undefined
  located: SceneLocation | undefined
  classes: Map<string, StorageClass>
  onOpen: () => void
  onRelocate: (product: LocationProduct) => void
  /** „Înapoi la depozit” sau, în simulare, „Înapoi la traseu”. */
  back: string
  onBack: () => void
}

/** Locația aleasă: unde e, clasa rândului (și a mărfii, dacă e alta), ce e în ea, blocarea și eticheta. */
function LocationPanel({ slot, rack, located, classes, onOpen, onRelocate, back, onBack }: LocationPanelProps) {
  const own = slot.storageClass ? classes.get(slot.storageClass) : undefined
  const goods = located?.class ? classes.get(located.class) : undefined
  const cell = located?.cell
  return (
    <>
      <p className="locations-where mono">
        Rândul {slot.row} · {slot.type === 'floor' ? 'locul' : 'coloana'} {String(slot.column).padStart(2, '0')} · nivelul {slot.level}
      </p>
      {rack && rack.type !== 'pallet' && <p className="locations-class">{rackTypeOf(rack).label}</p>}
      {own && <OwnClass storageClass={own} />}
      {goods && goods !== own && cell && cell.products.length > 0 && (
        <p className="locations-class text-danger">
          <Swatch color={goods.color} />
          Marfă {goods.name}
        </p>
      )}
      {cell && <RackDetails cell={cell} onRelocate={onRelocate} />}
      <div className="locations-actions">
        {cell && (
          <Button type="button" size="sm" aria-haspopup="dialog" onClick={onOpen}>
            {cell.blocked !== null ? 'Deblochează raftul' : 'Blochează raftul'}
          </Button>
        )}
        <Button asChild variant="outline" size="sm">
          <Link
            to="/warehouse/locations/labels"
            search={{ codes: slot.code, format: 'roll' }}
            target="_blank"
          >
            Etichetă
          </Link>
        </Button>
        <Button type="button" variant="outline" size="sm" onClick={onBack}>
          {back}
        </Button>
      </div>
    </>
  )
}

/**
 * Locațiile în 3D (?view=3d): depozitul desenat după configurația lui, cu stocul pe locații și ce s-a căutat scos în
 * evidență. Alături: locația aleasă (unde e, ce e în ea, blocarea, „Mută”), rândul ales din plăcuța lui de sus (în
 * față, cu celelalte rafturi aproape transparente) sau, fără nimic ales, depozitul pe scurt; cu ?pick=, simularea
 * culegerii unei liste ține locul depozitului. ?perf=1: contorul de cadre. După o blocare sau o mutare datele se
 * citesc din nou, iar desenul rămâne cum era (camera, straturile, alegerea, plimbarea, simularea).
 */
export function Locations3dPage() {
  const search = route.useSearch()
  const { data: scene } = useGetApiWarehouseSceneSuspense({ q: search.q }) // încărcate deja de rută
  const { data: picks } = useGetApiPicksSuspense()
  const navigate = route.useNavigate()
  const searching = scene.query.length > 0
  // lista de simulat, dintre cele deschise (una culeasă între timp nu mai e)
  const simulating = search.pick !== undefined
  const pick = simulating ? picks.open.find((each) => each.id === search.pick) : undefined
  const simulate = (id: number | undefined) => void navigate({ search: (previous) => ({ ...previous, pick: id }) })

  const layout = useMemo(() => normalizeLayout(scene.layout), [scene.layout])
  const { slots, byCode } = useMemo(() => layoutSlots(layout), [layout])
  const classes = useMemo(() => new Map(layout.storageClasses.map((each) => [each.id, each])), [layout])
  const located = useMemo(() => new Map(scene.locations.map((each) => [each.cell.code, each])), [scene.locations])
  const stock = useMemo(() => sceneStock(scene.locations, layout.storageClasses), [scene.locations, layout])
  const activity = useMemo(() => pickActivity(scene.activity, byCode), [scene.activity, byCode])
  const heat = useMemo(
    () =>
      activityHeat(
        activity.racks,
        layout.racks.map((rack) => rack.id),
      ),
    [activity, layout],
  )

  const [chosen, setChosen] = useState<{ code: string | null; rack: string | null }>({ code: null, rack: null })
  const [focus, setFocus] = useState<{ code: string } | null>(null)
  const [open, setOpen] = useState<Open | null>(null)
  // ce e ales și nu mai e pe plan (altă configurație) nu mai e ales
  const selected = chosen.code && byCode.has(chosen.code) ? chosen.code : null
  const rack = chosen.rack ? layout.racks.find((each) => each.id === chosen.rack) : undefined

  /** O locație (codul) sau nimic: doar ea, scoasă în evidență; niciun rând în față. focus: camera se apropie de ea. */
  function choose(code: string | null, { focus = false } = {}) {
    setChosen({ code, rack: null })
    if (code && focus) setFocus({ code })
  }

  /** Un rând (id): în față, cu datele lui în panou; nicio locație aleasă. */
  const chooseRack = (id: string) => setChosen({ code: null, rack: id })

  // după o căutare cu un singur rezultat, direct la el
  const [answered, setAnswered] = useState<string[] | null | undefined>(undefined)
  if (answered !== scene.matches) {
    setAnswered(scene.matches)
    if (scene.matches?.length === 1) choose(scene.matches[0], { focus: true })
  }

  // pe telefon panoul e sub desen: ce s-a ales vine pe ecran
  const phone = useMediaQuery('(max-width: 767.98px)')
  const inspector = useRef<HTMLDivElement>(null)
  useEffect(() => {
    if (phone && (selected || rack)) inspector.current?.scrollIntoView({ block: 'nearest' })
  }, [phone, selected, rack])

  function find(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const q = String(new FormData(event.currentTarget).get('q') ?? '').trim() || undefined
    void navigate({ search: (previous) => ({ ...previous, q }) })
  }

  const slot = selected ? byCode.get(selected) : undefined
  const cell = open?.kind === 'location' ? located.get(open.code)?.cell : undefined

  return (
    <div className="locations-page is-3d">
      <title>Locații 3D · Logistics</title>
      <TitleActions>
        <form key={scene.query} className="locations-search" onSubmit={find} aria-label="Caută locații">
          <div className="locations-search-field">
            <label htmlFor="rack-query" className="visually-hidden">
              Căutare
            </label>
            <Input
              size="sm"
              type="search"
              id="rack-query"
              name="q"
              defaultValue={scene.query}
              placeholder="Codul raftului sau produsul"
            />
          </div>
          <div className="locations-search-actions">
            <Button type="submit" size="sm">
              Caută
            </Button>
            {searching && (
              <Button asChild variant="outline" size="sm">
                <Link to="/warehouse/locations" search={(previous) => ({ ...previous, q: undefined })}>
                  Resetează căutarea
                </Link>
              </Button>
            )}
          </div>
        </form>
      </TitleActions>

      <div className="locations-3d">
        <WarehouseScene
          layout={scene.layout}
          stock={stock}
          matches={scene.matches}
          activity={heat}
          activityDays={scene.activityDays}
          selected={selected}
          rack={rack?.id ?? null}
          focus={focus}
          onSelect={(hit: Hit | null) => (hit?.type === 'rack' ? chooseRack(hit.id) : choose(hit?.type === 'location' ? hit.code : null))}
          measure={search.perf === 1}
        >
          {(view) => (
            // în dreapta: etichetele, inventarul și harta sau 3D-ul, deasupra panoului
            <div className="locations-side">
              <div className="locations-tools">
                <span className="small text-body-secondary">
                  {searching
                    ? found(scene.matches?.length ?? 0)
                    : stock.blocked.length === 1
                      ? 'O locație blocată'
                      : count(stock.blocked.length, 'locație blocată', 'locații blocate')}
                </span>
                <Button asChild variant="outline" size="sm">
                  <Link
                    to="/warehouse/locations/labels"
                    search={{ q: searching ? scene.query : undefined }}
                    target="_blank"
                    title={`${searching ? 'Etichetele locațiilor găsite' : 'Etichetele tuturor locațiilor'}, cu codul QR`}
                  >
                    Etichete
                  </Link>
                </Button>
                <Button asChild variant="outline" size="sm">
                  <Link
                    to="/warehouse/locations/counts"
                    title="Numărarea rafturilor: cele în lucru și unul nou"
                  >
                    Inventar
                  </Link>
                </Button>
                <LocationsViewSwitch q={searching ? scene.query : undefined} />
              </div>
              <aside className="app-card locations-inspector" aria-labelledby="locations-inspector-title" ref={inspector}>
                <header className="app-card-head">
                  <h2 id="locations-inspector-title">
                    {slot
                      ? `Raftul ${slot.code}`
                      : rack
                        ? `Rândul ${rack.row}`
                        : pick
                          ? `Culegerea ${pick.order}`
                          : simulating
                            ? 'Simularea culegerii'
                            : 'Depozitul'}
                  </h2>
                </header>
                <div className="locations-inspector-body" aria-live="polite">
                  {slot ? (
                    <LocationPanel
                      slot={slot}
                      rack={layout.racks.find((each) => each.id === slot.rack)}
                      located={located.get(slot.code)}
                      classes={classes}
                      onOpen={() => setOpen({ kind: 'location', code: slot.code })}
                      onRelocate={(product) => setOpen({ kind: 'relocate', from: slot.code, product })}
                      back={simulating ? 'Înapoi la traseu' : 'Înapoi la depozit'}
                      onBack={() => choose(null)}
                    />
                  ) : rack ? (
                    <RackPanel
                      rack={rack}
                      codes={slots.filter((each) => each.rack === rack.id).map((each) => each.code)}
                      stock={stock}
                      classes={classes}
                      picks={activity.racks.get(rack.id) ?? 0}
                      days={scene.activityDays}
                      back={simulating ? 'Înapoi la traseu' : 'Înapoi la depozit'}
                      onBack={() => choose(null)}
                    />
                  ) : !simulating ? (
                    <Summary
                      scene={scene}
                      stock={stock}
                      slots={slots}
                      byCode={byCode}
                      classes={layout.storageClasses}
                      rows={activity.rows}
                      picks={picks.open}
                      onChoose={(code) => choose(code, { focus: true })}
                      onPick={simulate}
                    />
                  ) : (
                    !pick && (
                      <>
                        <p className="locations-note">Lista de cules nu mai e deschisă: s-a cules între timp.</p>
                        <PickChooser picks={picks.open} onPick={simulate} />
                        <div className="locations-actions">
                          <Button type="button" variant="outline" size="sm" onClick={() => simulate(undefined)}>
                            Închide simularea
                          </Button>
                        </div>
                      </>
                    )
                  )}
                  {/* simularea merge mai departe și cât panoul arată o locație sau un rând */}
                  {pick && (
                    <PickSimulation
                      key={pick.id}
                      view={view}
                      layout={layout}
                      slots={slots}
                      pick={pick}
                      picks={picks.open}
                      hidden={Boolean(slot || rack)}
                      onPick={simulate}
                      onClose={() => simulate(undefined)}
                    />
                  )}
                </div>
              </aside>
            </div>
          )}
        </WarehouseScene>
      </div>

      {cell && (
        <LocationDialog
          key={cell.code}
          cell={cell}
          onRelocate={(product) => setOpen({ kind: 'relocate', from: cell.code, product })}
          onClose={() => setOpen(null)}
        />
      )}
      {open?.kind === 'relocate' && <RelocateDialog from={open.from} product={open.product} onClose={() => setOpen(null)} />}
    </div>
  )
}
