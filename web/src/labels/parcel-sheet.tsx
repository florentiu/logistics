import { createPortal } from 'react-dom'
import type { ParcelSheet } from '../api/generated.ts'
import { dayOf, formatNumber } from '../ui/format.ts'
import { pagesOf, type SheetFormat } from './sheets.ts'

// Foaia din tiplă a unui colet (A6), alb-negru pentru imprimantă, desenată din ParcelSheet (API-ul foilor).

/** Ziua unui moment trimis de server: data din față, care e ziua din România (orele vin cu decalajul ei). */
const dayOfMoment = (moment: string) => dayOf(moment.slice(0, 10))

/** Un rând de completat de mână (UIT, AWB, conținutul), cu ce s-a scris deja pe el. */
function WriteIn({ caption, value = '' }: { caption?: string; value?: string }) {
  return (
    <div className="sheet-write">
      {caption && <span className="sheet-caption">{caption}</span>}
      <span className="sheet-field">{value}</span>
    </div>
  )
}

/** Cu ce pleacă: mașina proprie (oprirea și UIT-ul) sau un transportator (AWB-ul). */
function Transport({ sheet }: { sheet: ParcelSheet }) {
  const { transport } = sheet
  return (
    <div className="sheet-box sheet-transport">
      <div>
        <div className="sheet-caption">Transport · livrare {dayOf(sheet.date)}</div>
        <div className="sheet-what">
          {transport.label}
          {transport.plate && ` · ${transport.plate}`}
        </div>
      </div>
      {transport.isFleet && transport.stop !== null ? (
        <>
          <div className="sheet-stop">
            <div>
              <span>Oprirea</span>
              <br />
              <strong>{transport.stop}</strong>
            </div>
          </div>
          <div className="sheet-muted">
            Cursa → {transport.destination} · oprirea {transport.stop} din {transport.stops}
          </div>
          {transport.uitRequired || transport.uit !== '' ? (
            <WriteIn caption="UIT e-Transport" value={transport.uit} />
          ) : (
            <div className="sheet-muted">UIT e-Transport: nu e necesar (sub prag)</div>
          )}
        </>
      ) : (
        transport.isCourier && <WriteIn caption="AWB" value={transport.awb} />
      )}
    </div>
  )
}

/** O foaie: expeditorul și al câtelea colet e, destinatarul, codul QR (pagina coletului), transportul, conținutul și semnătura. */
export function ParcelSheetView({ sheet }: { sheet: ParcelSheet }) {
  const { recipient, sender, content } = sheet
  return (
    <article className="parcel-sheet">
      <div className="sheet-head">
        <strong className="sheet-brand">{sender.name.toUpperCase()}</strong>
        <div className="sheet-count">
          <div className="sheet-caption">Colet</div>
          <strong>
            {sheet.n} / {sheet.total}
          </strong>
        </div>
      </div>

      <div className="sheet-box">
        <div className="sheet-caption">Destinatar</div>
        <div className="sheet-name">{recipient.name}</div>
        {recipient.street && <div>{recipient.street}</div>}
        <div className="sheet-city">
          {recipient.city}, jud. {recipient.county}
        </div>
        {recipient.cui && <div className="sheet-muted">CUI {recipient.cui}</div>}
      </div>

      <div className="sheet-middle">
        {/* codul QR e un SVG făcut de server (biblioteca QR), fără text de la utilizatori */}
        <div className="sheet-qr" title={sheet.link} dangerouslySetInnerHTML={{ __html: sheet.qr }} />
        <div className="sheet-ids">
          <div className="sheet-caption">Cod colet</div>
          <div className="sheet-code">{sheet.code}</div>
          <div className="sheet-caption">Comanda</div>
          <div>
            {sheet.order} din {dayOfMoment(sheet.received)}
          </div>
          <div className="sheet-caption">Colet</div>
          <div>
            {content.dims}
            {content.kg !== null && ` · ${formatNumber(content.kg)} kg`}
          </div>
        </div>
      </div>

      <Transport sheet={sheet} />

      <div>
        <div className="sheet-caption">Conținut</div>
        {content.name !== '' ? (
          <div className="sheet-what">
            {content.name}
            {content.qty !== null && ` — ${formatNumber(content.qty)} ${content.unit}`}
          </div>
        ) : (
          <WriteIn />
        )}
        {sheet.notes !== '' && <div className="sheet-notes">{sheet.notes}</div>}
      </div>

      <div className="sheet-foot">
        <div className="sheet-muted">
          <strong>Expeditor:</strong> {sender.name} · {sender.street && `${sender.street}, `}
          {sender.city}, jud. {sender.county}
          {sender.cui && ` · CUI ${sender.cui}`}
        </div>
        <div className="sheet-sign">
          <div>Primit de (nume)</div>
          <div>Semnătura</div>
          <div>Data</div>
        </div>
      </div>
    </article>
  )
}

/** Foile, pe paginile de tipărit: câte una (A6) sau câte patru (A4). */
export function SheetPages({ sheets, format }: { sheets: ParcelSheet[]; format: SheetFormat }) {
  return pagesOf(sheets, format).map((page) => (
    <section key={page[0]!.code} className={`sheet-page is-${format}`}>
      {page.map((sheet) => (
        <ParcelSheetView key={sheet.code} sheet={sheet} />
      ))}
    </section>
  ))
}

/**
 * Ce iese la imprimantă cât e pe ecran: foile, pe paginile lor, fără nimic din fereastra aplicației. Stau direct
 * în `body`, ascunse pe ecran; la tipărire se vede doar ele (_parcel-sheets.scss).
 */
export function PrintSheets({ sheets, format }: { sheets: ParcelSheet[]; format: SheetFormat }) {
  return createPortal(
    <div className="print-sheets">
      <SheetPages sheets={sheets} format={format} />
    </div>,
    document.body,
  )
}
