import { Link, getRouteApi } from '@tanstack/react-router'
import type { CSSProperties, ReactNode } from 'react'
import { useGetApiWarehouseLabelsRowsSuspense, useGetApiWarehouseLabelsSuspense, type LocationLabelEntry, type RowSignEntry } from '../api/generated.ts'
import { ButtonGroup } from '../components/ui/button-group.tsx'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { countWord, formatNumber } from '../ui/format.ts'
import { PrintOnly } from '../ui/print.tsx'
import { labelPages, labelsTitle, type LabelFormat } from './locations.ts'

const route = getRouteApi('/_app/warehouse/locations/labels')

/** „01”: coloanele se scriu din două cifre, ca în codul locației. */
const twoDigits = (value: number) => String(value).padStart(2, '0')

/** Dunga clasei de marfă, în culoarea ei (fără clasă, nimic). */
const band = (color: string | null) => (color ? ({ '--band': color } as CSSProperties) : undefined)

/**
 * Eticheta unei locații: codul mare, unde e (rândul, coloana sau locul, nivelul), clasa de marfă și codul QR, în care
 * e doar codul locației. La recepție și expediere, numele zonei.
 */
function LocationLabel({ label }: { label: LocationLabelEntry }) {
  const { place } = label
  return (
    <article className={place ? 'location-label' : 'location-label is-zone'} style={band(label.classColor)}>
      <span className="location-label-band" aria-hidden="true" />
      <div>
        <div className="location-label-code">{place ? label.code : label.title.toUpperCase()}</div>
        <div className="location-label-where">
          {place ? (
            <>
              Rândul {place.row} · {place.columnWord} {twoDigits(place.column)} · <span className="location-label-level">▲ nivelul {place.level}</span>
            </>
          ) : (
            <>
              Zona <span className="location-label-level">{label.code}</span>
            </>
          )}
        </div>
        {label.className && (
          <div className="location-label-class">
            {label.className}
            {label.exclusive ? ' · doar ea' : ''}
          </div>
        )}
      </div>
      {/* SVG-ul făcut de server (QrSvg), doar din codul locației */}
      <div className="location-label-qr" title={label.code} dangerouslySetInnerHTML={{ __html: label.qr }} />
    </article>
  )
}

/** Plăcuța de la capătul unui rând: rândul, mare, clasa lui, coloanele, nivelurile și câte locații are. */
function RowSign({ sign }: { sign: RowSignEntry }) {
  return (
    <article className="row-sign" style={band(sign.classColor)}>
      <div className="row-sign-caption">
        Rândul{sign.className ? ` · ${sign.className}` : ''}
      </div>
      <div className="row-sign-row">{sign.row}</div>
      <div className="row-sign-facts">
        <span>
          Coloanele{' '}
          <strong>
            {twoDigits(sign.firstColumn)}–{twoDigits(sign.lastColumn)}
          </strong>
        </span>
        <span>
          <strong>{formatNumber(sign.levels)}</strong> {countWord(sign.levels, 'nivel', 'niveluri')}
        </span>
        <span>
          <strong>{formatNumber(sign.locations)}</strong> {countWord(sign.locations, 'locație', 'locații')}
        </span>
      </div>
    </article>
  )
}

/**
 * Un format e un link spre aceeași selecție (codurile, rândurile, căutarea), în alt format (A4, cel obișnuit, fără
 * ?format). Cel ales îl marchează routerul, cu adresa întreagă.
 */
function FormatLink({ format, children }: { format: LabelFormat; children: ReactNode }) {
  return (
    <Button asChild variant="outline" size="sm">
      <Link
        to="."
        search={(previous: Record<string, unknown>) => ({ ...previous, format: format === 'a4' ? undefined : format })}
        activeOptions={{ exact: true }}
      >
        {children}
      </Link>
    </Button>
  )
}

/** Paginile de tipărit: câte sunt, formatul și „Printează” lângă titlu, paginile pe ecran și copia lor de tipărit. */
function Sheets({ format, total, children }: { format: LabelFormat; total: number; children: ReactNode }) {
  return (
    <div className="sheets-page">
      <title>Etichete locații · Logistics</title>
      <TitleActions>
        <div className="sheets-actions">
          <ButtonGroup aria-label="Formatul etichetelor">
            <FormatLink format="a4">A4 · 24 pe foaie (70 × 37 mm)</FormatLink>
            <FormatLink format="roll">Rolă · 100 × 50 mm</FormatLink>
            <FormatLink format="rows">Plăcuțe de rând · A4</FormatLink>
          </ButtonGroup>
          <Button type="button" size="sm" onClick={() => window.print()} disabled={total === 0}>
            Printează
          </Button>
        </div>
      </TitleActions>
      <header className="sheets-head">
        <h2>Etichete locații</h2>
        <span>{labelsTitle(total, format)}</span>
      </header>
      {total > 0 ? (
        <>
          <div className="sheets-pages">{children}</div>
          <PrintOnly>{children}</PrintOnly>
        </>
      ) : (
        <p className="app-card text-center cell-muted py-4 m-0">Nicio locație de etichetat.</p>
      )}
    </div>
  )
}

/** Etichetele alese (codurile, rândurile, căutarea; fără niciuna, toate): 24 pe o foaie A4 sau câte una pe rolă. */
function LabelSheets({ codes, rows, q, format }: { codes?: string; rows?: string; q?: string; format: Exclude<LabelFormat, 'rows'> }) {
  const { data } = useGetApiWarehouseLabelsSuspense({ codes, rows, q }) // încărcate deja de rută
  return (
    <Sheets format={format} total={data.labels.length}>
      {labelPages(data.labels, format).map((page) => (
        <section key={page[0]!.code} className={`sheet-page location-sheet is-${format}`}>
          {page.map((label) => (
            <LocationLabel key={label.code} label={label} />
          ))}
        </section>
      ))}
    </Sheets>
  )
}

/** Plăcuțele rândurilor alese (fără, toate), câte una pe un A4 culcat. */
function SignSheets({ rows }: { rows?: string }) {
  const { data } = useGetApiWarehouseLabelsRowsSuspense({ rows }) // încărcate deja de rută
  return (
    <Sheets format="rows" total={data.signs.length}>
      {data.signs.map((sign) => (
        <section key={sign.row} className="sheet-page location-sheet is-rows">
          <RowSign sign={sign} />
        </section>
      ))}
    </Sheets>
  )
}

/** Etichetele locațiilor, de tipărit: pe foi A4, pe rolă sau plăcuțele rândurilor (?format=). */
export function LocationLabelsPage() {
  const { codes, rows, q, format } = route.useSearch()
  return format === 'rows' ? <SignSheets rows={rows} /> : <LabelSheets codes={codes} rows={rows} q={q} format={format ?? 'a4'} />
}
