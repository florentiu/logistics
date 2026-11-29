import { Link, getRouteApi } from '@tanstack/react-router'
import { useVirtualizer } from '@tanstack/react-virtual'
import { useLayoutEffect, useMemo, useRef, useState, type CSSProperties, type FormEvent } from 'react'
import { useGetApiWarehouseLocationsSuspense, type LocationCell, type LocationProduct, type RackRowEntry } from '../api/generated.ts'
import { ButtonGroup } from '../components/ui/button-group.tsx'
import { Button } from '../components/ui/button.tsx'
import { count, formatNumber } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { LocationDialog, RelocateDialog } from './location-dialogs.tsx'
import { rowSummary } from './locations.ts'
import { Input } from '../components/ui/input.tsx'

const route = getRouteApi('/_app/warehouse/locations/')

/** Fereastra deschisă: o locație sau mutarea unui produs de pe ea. */
type Open = { kind: 'location'; code: string } | { kind: 'relocate'; from: string; product: LocationProduct }

/**
 * O locație pe hartă: codul, starea (cu ocuparea în procente), bara ocupării, motivul blocării, produsul de arătat
 * (la căutare, cel găsit), marfa expirată și câte alte produse are. Un clic o deschide.
 */
function RackCell({ cell, onOpen }: { cell: LocationCell; onOpen: (code: string) => void }) {
  const preview = cell.products.find((product) => product.code === cell.preview)
  const percent = cell.fill?.percent ?? null
  const blocked = cell.blocked !== null
  const classes = ['rack-cell', cell.products.length > 0 && 'is-used', blocked && 'is-blocked'].filter(Boolean).join(' ')
  const others = cell.products.length - 1
  return (
    <button type="button" className={classes} aria-haspopup="dialog" aria-label={`Detalii raft ${cell.code}, ${cell.state.toLowerCase()}`} onClick={() => onOpen(cell.code)}>
      <span className="rack-cell-head">
        <span className="mono rack-code">{cell.code}</span>
        <StatusChip title={percent !== null && !blocked ? `${cell.state} · ${percent}%` : cell.state} tone={cell.tone} />
      </span>
      {percent !== null && (
        <span
          className={['rack-fill', cell.fill?.full && 'is-full', cell.fill?.over && 'is-over'].filter(Boolean).join(' ')}
          style={{ '--fill': `${Math.min(100, percent)}%` } as CSSProperties}
          aria-hidden="true"
        />
      )}
      {blocked && <span className="rack-what text-danger">{cell.blocked}</span>}
      {preview && (
        <>
          <span className="rack-what">{preview.name}</span>
          <span className="rack-what">
            <span className="mono">{preview.code}</span> · {formatNumber(preview.quantity)} {preview.unit}
          </span>
        </>
      )}
      {cell.expired && <span className="rack-what text-danger">Marfă expirată</span>}
      {others > 0 && <span className="rack-what">{others === 1 ? 'Încă un produs' : `Încă ${count(others, 'produs', 'produse')}`}</span>}
    </button>
  )
}

/** Harta sau desenul 3D, cu aceeași căutare; vederea de acum o marchează routerul. */
export function LocationsViewSwitch({ q }: { q: string | undefined }) {
  return (
    <ButtonGroup aria-label="Vederea locațiilor">
      <Button asChild variant="outline" size="sm">
        <Link to="/warehouse/locations" search={{ q }} activeOptions={{ exact: true }}>
          Hartă
        </Link>
      </Button>
      <Button asChild variant="outline" size="sm">
        <Link to="/warehouse/locations" search={{ q, view: '3d' }} activeOptions={{ exact: true }}>
          3D
        </Link>
      </Button>
    </ButtonGroup>
  )
}

/** Un rând de rafturi: felul, coloanele și nivelurile, etichetele lui și harta, nivelurile de sus în jos. */
function RackRow({ row, onOpen }: { row: RackRowEntry; onOpen: (code: string) => void }) {
  return (
    <section className="app-card rack-row" aria-labelledby={`rack-row-${row.name}`}>
      <header className="app-card-head">
        <h2 id={`rack-row-${row.name}`}>Rândul {row.name}</h2>
        <span className="ms-auto small text-body-secondary">{rowSummary(row)}</span>
        <Button asChild variant="outline" size="sm">
          <Link
            to="/warehouse/locations/labels"
            search={{ rows: row.name }}
            target="_blank"
            aria-label={`Etichetele rândului ${row.name}`}
          >
            Etichete
          </Link>
        </Button>
      </header>
      <div className="list-table" role="region" aria-label={`Rafturi din rândul ${row.name}`} tabIndex={0}>
        <div className="rack-grid rack-map" style={{ '--columns': row.columns.length } as CSSProperties}>
          {row.levels.flatMap((level) =>
            row.columns.map((column) => {
              // o coloană fără nivelul acesta lasă loc gol, ca rafturile să stea una sub alta
              const cell = level.cells.find((each) => each.column === column)
              return cell ? <RackCell key={cell.code} cell={cell} onOpen={onOpen} /> : <span key={`${level.level} ${column}`} className="rack-cell is-none" aria-hidden="true" />
            }),
          )}
        </div>
      </div>
    </section>
  )
}

// Cât ocupă un rând de rafturi până se măsoară (antetul, apoi un nivel de celule), ca bara de derulare să aibă de la
// început aproape lungimea adevărată; după desenare contează înălțimea măsurată.
const ROW_HEAD_PX = 64
const LEVEL_PX = 118

/**
 * Rândurile de rafturi, desenate doar cele din dreptul ecranului și câte două de o parte și de alta: un depozit are mii
 * de locații, iar toate odată țin pagina blocată secunde întregi. Pagina derulează în fereastra aplicației
 * (`<main id="content">`); fiecare rând se măsoară după ce s-a desenat, cu distanța până la următorul.
 */
function RackRows({ rows, onOpen }: { rows: RackRowEntry[]; onOpen: (code: string) => void }) {
  const list = useRef<HTMLDivElement>(null)
  // unde începe lista în zona care derulează: sub căutare, care își schimbă înălțimea cu lățimea ferestrei
  const [top, setTop] = useState(0)
  const virtualizer = useVirtualizer({
    count: rows.length,
    getScrollElement: () => list.current?.closest<HTMLElement>('#content') ?? null,
    estimateSize: (index) => ROW_HEAD_PX + rows[index].levels.length * LEVEL_PX,
    getItemKey: (index) => rows[index].name,
    overscan: 2,
    scrollMargin: top,
  })

  useLayoutEffect(() => {
    const element = list.current
    const scroller = element?.closest('#content')
    if (!element || !scroller) return
    const measure = () => setTop(element.getBoundingClientRect().top - scroller.getBoundingClientRect().top + scroller.scrollTop)
    measure()
    const observer = new ResizeObserver(measure)
    observer.observe(scroller)
    return () => observer.disconnect()
  }, [])

  const items = virtualizer.getVirtualItems()
  return (
    <div ref={list} style={{ height: virtualizer.getTotalSize() }}>
      <div style={{ transform: `translateY(${(items[0]?.start ?? top) - top}px)` }}>
        {items.map((item) => (
          <div key={item.key} data-index={item.index} ref={virtualizer.measureElement} className="rack-row-slot">
            <RackRow row={rows[item.index]} onOpen={onOpen} />
          </div>
        ))}
      </div>
    </div>
  )
}

/**
 * Locații: rafturile pe rânduri și niveluri, cu ce e în fiecare, sau, la căutare (?q=, codul raftului sau produsul),
 * locațiile găsite. O locație se deschide într-o fereastră: ce e în ea, blocarea sau deblocarea și „Mută” pentru
 * fiecare produs. Lângă căutare, etichetele (ale tuturor sau ale celor găsite), inventarul și vederea 3D.
 */
export function LocationsPage() {
  const search = route.useSearch()
  const { data: map } = useGetApiWarehouseLocationsSuspense({ q: search.q }) // încărcată deja de rută
  const navigate = route.useNavigate()
  const [open, setOpen] = useState<Open | null>(null)
  const searching = map.query.length > 0

  // locațiile după cod: fereastra arată locația de acum, și după ce datele se citesc din nou
  const cells = useMemo(
    () => new Map([...map.rows.flatMap((row) => row.levels.flatMap((level) => level.cells)), ...map.results].map((cell) => [cell.code, cell])),
    [map],
  )
  const opened = open?.kind === 'location' ? cells.get(open.code) : undefined
  const openLocation = (code: string) => setOpen({ kind: 'location', code })

  function find(event: FormEvent<HTMLFormElement>) {
    event.preventDefault()
    const q = String(new FormData(event.currentTarget).get('q') ?? '').trim() || undefined
    void navigate({ search: { q } })
  }

  return (
    <div className="locations-page">
      <title>Locații · Logistics</title>
      <section className="app-card rack-toolbar" aria-label="Căutare locații">
        <form key={map.query} className="list-filters" onSubmit={find} aria-label="Caută locații">
          <div className="list-filter list-search">
            <label htmlFor="rack-query">Căutare</label>
            <Input size="sm" type="search" id="rack-query" name="q" defaultValue={map.query} placeholder="Codul raftului sau produsul" />
          </div>
          <div className="list-filter-actions">
            <Button type="submit" size="sm">
              Caută
            </Button>
            {searching && (
              <Button asChild variant="outline" size="sm">
                <Link to="/warehouse/locations">
                  Resetează căutarea
                </Link>
              </Button>
            )}
          </div>
          <div className="list-tools">
            {!searching && (
              <span className="small text-body-secondary">{map.blocked === 1 ? 'O locație blocată' : count(map.blocked, 'locație blocată', 'locații blocate')}</span>
            )}
            {(!searching || map.results.length > 0) && (
              <Button asChild variant="outline" size="sm">
                <Link
                  to="/warehouse/locations/labels"
                  search={{ q: searching ? map.query : undefined }}
                  target="_blank"
                  title={`${searching ? 'Etichetele locațiilor găsite' : 'Etichetele tuturor locațiilor'}, cu codul QR`}
                >
                  Etichete
                </Link>
              </Button>
            )}
            <Button asChild variant="outline" size="sm">
              <Link to="/warehouse/locations/counts" title="Numărarea rafturilor: cele în lucru și unul nou">
                Inventar
              </Link>
            </Button>
            <LocationsViewSwitch q={searching ? map.query : undefined} />
          </div>
        </form>
      </section>

      {searching ? (
        map.results.length === 0 ? (
          <p className="app-card text-center cell-muted m-0 p-4">Nicio locație pentru „{map.query}”.</p>
        ) : (
          <section className="app-card rack-row" aria-labelledby="rack-results-title">
            <header className="app-card-head">
              <h2 id="rack-results-title">{map.results.length === 1 ? 'O locație găsită' : count(map.results.length, 'locație găsită', 'locații găsite')}</h2>
            </header>
            <div className="rack-grid rack-results">
              {map.results.map((cell) => (
                <RackCell key={cell.code} cell={cell} onOpen={openLocation} />
              ))}
            </div>
          </section>
        )
      ) : (
        <>
          <RackRows rows={map.rows} onOpen={openLocation} />
          {map.rows.length === 0 && <div className="app-card p-4 text-center cell-muted">Depozitul nu are încă locații.</div>}
        </>
      )}

      {opened && (
        <LocationDialog key={opened.code} cell={opened} onRelocate={(product) => setOpen({ kind: 'relocate', from: opened.code, product })} onClose={() => setOpen(null)} />
      )}
      {open?.kind === 'relocate' && <RelocateDialog from={open.from} product={open.product} onClose={() => setOpen(null)} />}
    </div>
  )
}
