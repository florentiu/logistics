import { Link } from '@tanstack/react-router'
import { createContext, useContext, useEffect, useRef, useState, type CSSProperties, type KeyboardEvent, type ReactNode } from 'react'
import type { Cell } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { count } from '../ui/format.ts'
import { locationCode, type Layout, type LayoutClass, type LayoutDock, type LayoutEquipment, type LayoutRack, type LayoutZone } from './layout.ts'
import { numberingFor, type Picked } from './layout-edit.ts'
import type { FieldInput } from './layout-fields.ts'
import { locationCount, zoneKinds, type IssueKind, type LayoutRuleIssue } from './layout-rules.ts'
import { RACK_TYPES, rackTypeOf, rackTypes } from './rack-types.ts'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'
import { Textarea } from '../components/ui/textarea.tsx'

// Panoul de proprietăți al editorului Configurației (layout-page.tsx): ce se vede pentru elementul ales (un raft, o
// zonă, o rampă, un echipament, mai multe) sau, fără niciunul, hala, ce oprește publicarea și clasele de marfă. Un câmp
// schimbă documentul când omul iese din el sau apasă Enter (o listă, pe loc): onField (layout-fields.ts) spune dacă
// valoarea s-a putut folosi; altfel câmpul se arată greșit. Măsurile se scriu în metri.

const ZONE_LABELS: Record<string, string> = {
  receiving: 'Recepție',
  dispatch: 'Expediere',
  staging: 'Pregătire',
  charging: 'Încărcare AGV',
  quarantine: 'Carantină',
  aisle: 'Culoar',
  highway: 'Cale principală',
  storage: 'Zona rafturilor',
  custom: 'Altă zonă',
}

const EQUIPMENT_LABELS: Record<string, string> = { conveyor: 'Bandă transportoare', charger: 'Stație de încărcare AGV', agv: 'AGV' }

const WALLS: [string, string][] = [
  ['N', 'Nord'],
  ['S', 'Sud'],
  ['E', 'Est'],
  ['W', 'Vest'],
]
const FACING: Record<number, string> = { 0: 'nord', 90: 'vest', 180: 'sud', 270: 'est' }

/** Ce poate cere panoul, în afara câmpurilor: butoanele elementului ales, ale claselor, celulele, problemele. */
export type InspectorAction =
  | { type: 'rotate' }
  | { type: 'duplicate' }
  | { type: 'pair' }
  | { type: 'delete' }
  | { type: 'add-class' }
  | { type: 'remove-class'; id: string }
  | { type: 'cell'; cell: Cell }
  /** Alege elementul unei probleme. */
  | { type: 'pick'; kind: IssueKind; id: string }

/** Ce a scris omul; false dacă valoarea nu e de folosit. */
const Commit = createContext<(input: FieldInput) => boolean>(() => false)

const metersOf = (mm: number | null | undefined) => (mm == null ? '' : String(Math.round(mm) / 1000))
const metersFormat = new Intl.NumberFormat('ro-RO', { maximumFractionDigits: 2 })

/**
 * Ce scrie omul într-un câmp, până iese din el: valoarea din document rămâne cea arătată cât nu e scrisă alta, și
 * vine din nou când documentul se schimbă (o anulare, alt element ales).
 */
function useDraft(value: string, field: string, owner?: string) {
  const commit = useContext(Commit)
  const [draft, setDraft] = useState(value)
  const [shown, setShown] = useState(value)
  const [invalid, setInvalid] = useState(false)
  if (shown !== value) {
    setShown(value)
    setDraft(value)
    setInvalid(false)
  }
  const save = (text = draft) => {
    if (text !== value) setInvalid(!commit({ field, value: text, owner }))
  }
  const keys = (event: KeyboardEvent<HTMLInputElement>) => {
    if (event.key === 'Enter') save()
  }
  return { draft, setDraft, invalid, save, keys }
}

type FieldProps = { label: string; field: string; owner?: string; hint?: ReactNode }

function Labelled({ label, hint, children }: { label: string; hint?: ReactNode; children: ReactNode }) {
  return (
    <label className="layout-field">
      <span>{label}</span>
      {children}
      {hint && <small>{hint}</small>}
    </label>
  )
}

/** O măsură în metri (documentul o ține în mm). */
function Meters({ label, field, owner, hint, mm }: FieldProps & { mm: number | null }) {
  const { draft, setDraft, invalid, save, keys } = useDraft(metersOf(mm), field, owner)
  return (
    <Labelled label={label} hint={hint}>
      <span className="layout-input">
        <Input
          size="sm"
          aria-invalid={invalid || undefined}
          type="number"
          value={draft}
          min={0}
          step={0.01}
          inputMode="decimal"
          onChange={(event) => setDraft(event.target.value)}
          onBlur={() => save()}
          onKeyDown={keys}
        />
        <span className="layout-unit">m</span>
      </span>
    </Labelled>
  )
}

/** Un număr întreg (coloanele, nivelurile, numărul rampei). */
function Whole({ label, field, value, max = 999 }: FieldProps & { value: number; max?: number }) {
  const { draft, setDraft, invalid, save, keys } = useDraft(String(value), field)
  return (
    <Labelled label={label}>
      <Input
        size="sm"
        aria-invalid={invalid || undefined}
        type="number"
        value={draft}
        min={1}
        max={max}
        step={1}
        inputMode="numeric"
        onChange={(event) => setDraft(event.target.value)}
        onBlur={() => save()}
        onKeyDown={keys}
      />
    </Labelled>
  )
}

/** Sarcina pe locație, în kg (gol: nu se știe, sau ca rândul). */
function Kilograms({ label, field, value, placeholder }: FieldProps & { value: number | null | undefined; placeholder: string }) {
  const { draft, setDraft, invalid, save, keys } = useDraft(value == null ? '' : String(value), field)
  return (
    <Labelled label={label}>
      <span className="layout-input">
        <Input
          size="sm"
          aria-invalid={invalid || undefined}
          type="number"
          value={draft}
          min={1}
          max={100000}
          step={1}
          inputMode="numeric"
          placeholder={placeholder}
          onChange={(event) => setDraft(event.target.value)}
          onBlur={() => save()}
          onKeyDown={keys}
        />
        <span className="layout-unit">kg</span>
      </span>
    </Labelled>
  )
}

function Text({
  label,
  field,
  owner,
  value,
  max = 60,
  upper = false,
  placeholder,
}: FieldProps & { value: string | null; max?: number; upper?: boolean; placeholder?: string }) {
  const { draft, setDraft, invalid, save, keys } = useDraft(value ?? '', field, owner)
  return (
    <Labelled label={label}>
      <Input
        size="sm"
        type="text"
        className={upper ? 'mono' : undefined}
        aria-invalid={invalid || undefined}
        value={draft}
        maxLength={max}
        placeholder={placeholder}
        autoCapitalize={upper ? 'characters' : undefined}
        spellCheck={upper ? false : undefined}
        onChange={(event) => setDraft(event.target.value)}
        onBlur={() => save()}
        onKeyDown={keys}
      />
    </Labelled>
  )
}

/** O listă de ales: se schimbă pe loc. */
function Select({ label, field, owner, value, options }: FieldProps & { value: string | number; options: [string | number, string][] }) {
  const commit = useContext(Commit)
  return (
    <Labelled label={label}>
      <NativeSelect size="sm" value={String(value)} onChange={(event) => commit({ field, value: event.target.value, owner })}>
        {options.map(([key, title]) => (
          <option key={key} value={key}>
            {title}
          </option>
        ))}
      </NativeSelect>
    </Labelled>
  )
}

const classOptions = (layout: Layout, none = 'Orice marfă'): [string, string][] => [
  ['', none],
  ...layout.storageClasses.map((c): [string, string] => [c.id, c.name]),
]

/** Măsurile egale ale unei liste (lățimea coloanelor), sau null dacă diferă. */
const same = (values: number[]) => (values.every((v) => v === values[0]) ? (values[0] ?? null) : null)

function RackForm({ layout, rack, act }: { layout: Layout; rack: LayoutRack; act: (action: InspectorAction) => void }) {
  const width = same(rack.bays.map((bay) => bay.width))
  const elevations = rack.levels.map((level) => level.elevation)
  const pitches = elevations.slice(1).map((e, i) => e - elevations[i])
  const pitch = pitches.length ? same(pitches) : 1500
  const skip = new Set(rack.skip.map((cell) => `${cell.column}:${cell.level}`))
  const along = rack.rotation % 180 === 0
  const [start, end] = along ? ['vest', 'est'] : ['nord', 'sud']
  const column01 = numberingFor(rack.rotation, 'start') === rack.numbering ? 'start' : 'end'
  const locations = rack.bays.length * rack.levels.length - skip.size
  const type = rackTypeOf(rack)
  const label = type.fields
  const floor = rack.type === 'floor'
  const levelsTopDown = rack.levels.map((_, l) => rack.levels.length - l)

  return (
    <>
      <p className="layout-summary">
        <span className="mono">
          {locationCode(rack.row, 1, 1)} … {locationCode(rack.row, rack.bays.length, rack.levels.length)}
        </span>{' '}
        · {count(locations, 'locație', 'locații')}
      </p>
      <div className="layout-grid">
        <Select label="Felul" field="type" value={rack.type} options={rackTypes.map((key) => [key, RACK_TYPES[key].label])} />
        <Text label="Rândul" field="row" value={rack.row} max={4} upper />
        <Select label="Clasa de marfă" field="storageClass" value={rack.storageClass ?? ''} options={classOptions(layout)} />
        <Meters label="De la vest (x)" field="x" mm={rack.x} />
        <Meters label="De la nord (z)" field="z" mm={rack.z} />
        <Select
          label="Fața spre"
          field="rotation"
          value={rack.rotation}
          options={[
            [0, 'nord (0°)'],
            [90, 'vest (90°)'],
            [180, 'sud (180°)'],
            [270, 'est (270°)'],
          ]}
        />
        <Select
          label={floor ? 'Locul 01 la' : 'Coloana 01 la'}
          field="column01"
          value={column01}
          options={[
            ['start', start],
            ['end', end],
          ]}
        />
        {label.depth && <Meters label={label.depth} field="depth" mm={rack.depth} />}
        {label.height && <Meters label={label.height} field="height" mm={rack.height} />}
        {label.bays && <Whole label={label.bays} field="bays" value={rack.bays.length} max={200} />}
        {label.bayWidth && <Meters label={label.bayWidth} field="bayWidth" mm={width} hint={width == null ? 'Diferite: vezi mai jos.' : undefined} />}
        {label.levels && <Whole label={label.levels} field="levels" value={rack.levels.length} max={floor ? 8 : 30} />}
        {label.pitch && <Meters label={label.pitch} field="pitch" mm={pitch} hint={pitch == null ? 'Diferit: vezi mai jos.' : undefined} />}
        {label.firstLevel && <Meters label={label.firstLevel} field="firstLevel" mm={elevations[0] ?? 0} />}
        <Kilograms label="Sarcina pe locație" field="maxLoad" value={rack.maxLoad} placeholder="Nu se știe" />
      </div>
      <p className="layout-note">{type.note}</p>
      <details className="layout-details">
        <summary>{floor ? 'Locurile, unul câte unul' : 'Coloanele, una câte una'}</summary>
        <div className="layout-list">
          {rack.bays.map((bay, i) => (
            <Meters key={i} label={`${floor ? 'Locul' : 'Coloana'} ${String(i + 1).padStart(2, '0')}`} field={`bay.${i}`} mm={bay.width} />
          ))}
        </div>
      </details>
      <details className="layout-details">
        <summary>Nivelurile, unul câte unul</summary>
        <div className="layout-list">
          {rack.levels.map((level, i) => (
            <div key={i} className="layout-level">
              <Meters label={`Nivelul ${i + 1}`} field={`level.${i}`} mm={level.elevation} />
              <Select label="Clasa" field={`levelClass.${i}`} value={level.storageClass ?? ''} options={classOptions(layout, 'Ca rândul')} />
              <Kilograms label="Sarcina" field={`levelLoad.${i}`} value={level.maxLoad} placeholder="Ca rândul" />
            </div>
          ))}
        </div>
      </details>
      <details className="layout-details" open={skip.size > 0 || undefined}>
        <summary>Celule fără locație ({skip.size})</summary>
        <p className="layout-note">Apasă o celulă ca să nu mai fie locație (deasupra unei uși, lângă un stâlp). Sus e ultimul nivel.</p>
        <div
          className="layout-cells"
          style={{ '--columns': rack.bays.length } as CSSProperties}
          role="group"
          aria-label={`Celulele rândului ${rack.row}`}
        >
          {levelsTopDown.map((level) =>
            rack.bays.map((_, c) => {
              const off = skip.has(`${c + 1}:${level}`)
              const code = locationCode(rack.row, c + 1, level)
              return (
                <button
                  key={`${c}:${level}`}
                  type="button"
                  className={off ? 'layout-cell is-off' : 'layout-cell'}
                  aria-pressed={off}
                  title={`${code}${off ? ' · fără locație' : ''}`}
                  onClick={() => act({ type: 'cell', cell: { column: c + 1, level } })}
                >
                  <span className="visually-hidden">{code}</span>
                </button>
              )
            }),
          )}
        </div>
      </details>
      <div className="layout-actions">
        <Button type="button" variant="outline" size="sm" onClick={() => act({ type: 'rotate' })}>
          Rotește 90°
        </Button>
        <Button type="button" variant="outline" size="sm" onClick={() => act({ type: 'duplicate' })}>
          Duplică
        </Button>
        <Button type="button" variant="outline" size="sm" onClick={() => act({ type: 'pair' })}>
          Pereche spate în spate
        </Button>
        <Button type="button" variant="destructive" size="sm" onClick={() => act({ type: 'delete' })}>
          Șterge
        </Button>
        <Button asChild variant="outline" size="sm">
          <Link
            to="/warehouse/locations/labels"
            search={{ rows: rack.row }}
            target="_blank"
            title="Etichetele locațiilor publicate ale rândului"
          >
            Etichete
          </Link>
        </Button>
      </div>
      <p className="layout-note">
        Fața raftului (linia groasă) e spre {FACING[rack.rotation]}: acolo trebuie să rămână culoarul de {metersFormat.format(layout.minAisle / 1000)}{' '}
        m.
      </p>
    </>
  )
}

function Delete({ act }: { act: (action: InspectorAction) => void }) {
  return (
    <div className="layout-actions">
      <Button type="button" variant="destructive" size="sm" onClick={() => act({ type: 'delete' })}>
        Șterge
      </Button>
    </div>
  )
}

function ZoneForm({ zone, act }: { zone: LayoutZone; act: (action: InspectorAction) => void }) {
  return (
    <>
      <div className="layout-grid">
        <Select label="Felul" field="kind" value={zone.kind} options={zoneKinds.map((kind) => [kind, ZONE_LABELS[kind] ?? kind])} />
        <Text label="Numele, scris pe podea" field="name" value={zone.name} max={60} />
        <Meters label="De la vest (x)" field="x" mm={zone.x} />
        <Meters label="De la nord (z)" field="z" mm={zone.z} />
        <Meters label="Lungimea (est–vest)" field="length" mm={zone.length} />
        <Meters label="Lățimea (nord–sud)" field="width" mm={zone.width} />
      </div>
      <Delete act={act} />
    </>
  )
}

function DockForm({ dock, act }: { dock: LayoutDock; act: (action: InspectorAction) => void }) {
  const from = dock.wall === 'N' || dock.wall === 'S' ? 'de la colțul de vest' : 'de la colțul de nord'
  return (
    <>
      <div className="layout-grid">
        <Whole label="Numărul" field="number" value={dock.number} max={999} />
        <Select label="Peretele" field="wall" value={dock.wall} options={WALLS} />
        <Meters label={`Mijlocul ușii, ${from}`} field="offset" mm={dock.offset} />
        <Meters label="Lățimea ușii" field="width" mm={dock.width} />
        <Text label="Scris deasupra ușii" field="name" value={dock.name} max={30} placeholder={`RAMPA ${String(dock.number).padStart(2, '0')}`} />
        <Text label="Scris pe asfalt" field="floorLabel" value={dock.floorLabel} max={60} />
      </div>
      <Delete act={act} />
    </>
  )
}

function EquipmentForm({ item, act }: { item: LayoutEquipment; act: (action: InspectorAction) => void }) {
  return (
    <>
      <div className="layout-grid">
        <Select label="Felul" field="kind" value={item.kind} options={Object.entries(EQUIPMENT_LABELS)} />
        <Text label="Numele" field="name" value={item.name} max={60} />
        <Meters label="De la vest (x)" field="x" mm={item.x} />
        <Meters label="De la nord (z)" field="z" mm={item.z} />
        <Select
          label="Rotația"
          field="rotation"
          value={item.rotation}
          options={[
            [0, '0°'],
            [90, '90°'],
            [180, '180°'],
            [270, '270°'],
          ]}
        />
        {item.kind === 'conveyor' && <Meters label="Lungimea benzii" field="length" mm={item.length ?? 10000} />}
      </div>
      <Delete act={act} />
    </>
  )
}

// câmpul de culoare: un pătrat cu culoarea, fără marginea desenată de browser în jurul ei
const colorField =
  'tw:h-[calc(1.45em+0.375rem+2px)] tw:w-12 tw:p-1.25 tw:[&:not(:disabled):not([readonly])]:cursor-pointer tw:[&::-moz-color-swatch]:rounded-md tw:[&::-moz-color-swatch]:border-0! tw:[&::-webkit-color-swatch]:rounded-md tw:[&::-webkit-color-swatch]:border-0!'

/** Culoarea clasei: se schimbă când omul a ales-o (nu la fiecare mișcare prin paletă). */
function ClassColor({ storageClass }: { storageClass: LayoutClass }) {
  const commit = useContext(Commit)
  const input = useRef<HTMLInputElement>(null)
  useEffect(() => {
    const element = input.current!
    const chosen = () => commit({ field: 'class.color', value: element.value, owner: storageClass.id })
    element.addEventListener('change', chosen)
    return () => element.removeEventListener('change', chosen)
  }, [commit, storageClass.id])
  return (
    <Input
      size="sm"
      className={colorField}
      ref={input}
      type="color"
      defaultValue={storageClass.color}
      key={storageClass.color}
      aria-label={`Culoarea clasei ${storageClass.name}`}
    />
  )
}

/** Codurile clasei, câte unul pe rând. */
function Products({ storageClass }: { storageClass: LayoutClass }) {
  const commit = useContext(Commit)
  const value = storageClass.products.join('\n')
  const [draft, setDraft] = useState(value)
  const [shown, setShown] = useState(value)
  if (shown !== value) {
    setShown(value)
    setDraft(value)
  }
  return (
    <label className="layout-field">
      <span>Coduri (câte unul pe rând)</span>
      <Textarea
        size="sm"
        className="mono"
        rows={2}
        value={draft}
        onChange={(event) => setDraft(event.target.value)}
        onBlur={() => draft !== value && commit({ field: 'class.products', value: draft, owner: storageClass.id })}
      />
    </label>
  )
}

function ClassesForm({ layout, act }: { layout: Layout; act: (action: InspectorAction) => void }) {
  const used = new Map<string, number>()
  for (const rack of layout.racks) if (rack.storageClass) used.set(rack.storageClass, (used.get(rack.storageClass) ?? 0) + 1)
  return (
    <section className="layout-section" aria-labelledby="layout-classes-title">
      <h3 id="layout-classes-title">Clasele de marfă</h3>
      <p className="layout-note">
        Ce marfă stă pe un rând: după începutul codului (EL-, PH-) sau după cod. „Doar ea”: rândurile clasei nu primesc altă marfă.
      </p>
      {layout.storageClasses.map((c) => (
        <fieldset key={c.id} className="layout-class">
          <legend className="visually-hidden">{c.name}</legend>
          <div className="layout-class-head">
            <ClassColor storageClass={c} />
            <ClassName storageClass={c} />
            <Button
              type="button"
              variant="destructive"
              size="sm"
              aria-label={`Șterge clasa ${c.name}`}
              onClick={() => act({ type: 'remove-class', id: c.id })}
            >
              ×
            </Button>
          </div>
          <div className="layout-grid">
            <Select
              label="Rândurile ei"
              field="class.mode"
              owner={c.id}
              value={c.mode}
              options={[
                ['preferred', 'o preferă'],
                ['exclusive', 'doar ea'],
              ]}
            />
            <Text label="Începutul codului" field="class.prefixes" owner={c.id} value={c.prefixes.join(', ')} max={2000} placeholder="EL-, TV-" />
          </div>
          <Products storageClass={c} />
          <p className="layout-note">{(used.get(c.id) ?? 0) > 0 ? count(used.get(c.id) ?? 0, 'rând', 'rânduri') : 'Pe niciun rând încă.'}</p>
        </fieldset>
      ))}
      <Button type="button" variant="outline" size="sm" onClick={() => act({ type: 'add-class' })}>
        + Clasă de marfă
      </Button>
    </section>
  )
}

/** Numele clasei, în capul ei (fără etichetă: e chiar titlul clasei). */
function ClassName({ storageClass }: { storageClass: LayoutClass }) {
  const { draft, setDraft, invalid, save, keys } = useDraft(storageClass.name, 'class.name', storageClass.id)
  return (
    <Input
      size="sm"
      aria-invalid={invalid || undefined}
      type="text"
      value={draft}
      maxLength={40}
      aria-label="Numele clasei"
      onChange={(event) => setDraft(event.target.value)}
      onBlur={() => save()}
      onKeyDown={keys}
    />
  )
}

function Issues({ issues, act }: { issues: LayoutRuleIssue[]; act: (action: InspectorAction) => void }) {
  if (!issues.length) return <p className="layout-ok">Gata de publicat: nicio regulă încălcată.</p>
  return (
    <section className="layout-section" aria-labelledby="layout-issues-title">
      <h3 id="layout-issues-title" className="text-danger">
        De rezolvat înainte de publicare ({issues.length})
      </h3>
      <ul className="layout-issues" role="list">
        {issues.slice(0, 40).map(({ kind, id, message }, i) => (
          <li key={i}>
            {kind && id ? (
              <Button type="button" variant="link" size="sm" className="p-0" onClick={() => act({ type: 'pick', kind, id })}>
                {message}
              </Button>
            ) : (
              message
            )}
          </li>
        ))}
      </ul>
    </section>
  )
}

function HallForm({ layout, issues, act }: { layout: Layout; issues: LayoutRuleIssue[]; act: (action: InspectorAction) => void }) {
  const { building } = layout
  return (
    <>
      <p className="layout-summary">
        {count(layout.racks.length, 'rând', 'rânduri')} · {count(locationCount(layout), 'locație', 'locații')} ·{' '}
        {count(layout.zones.length, 'zonă', 'zone')} · {count(layout.docks.length, 'rampă', 'rampe')}
      </p>
      <div className="layout-grid">
        <Meters label="Lungimea (est–vest)" field="building.length" mm={building.length} />
        <Meters label="Lățimea (nord–sud)" field="building.width" mm={building.width} />
        <Meters label="Înălțimea liberă" field="building.height" mm={building.height} />
        <Meters label="Între stâlpi" field="building.columnSpacing" mm={building.columnSpacing} hint="Pe pereții de nord și de sud." />
        <Meters
          label="Culoarul din fața rafturilor"
          field="minAisle"
          mm={layout.minAisle}
          hint="Cât lasă stivuitorul: frontal ~3,5 m, retractabil ~2,8 m."
        />
      </div>
      <Issues issues={issues} act={act} />
      <ClassesForm layout={layout} act={act} />
    </>
  )
}

/** Mai multe elemente alese: câte sunt, clasa rafturilor deodată și ștergerea lor. */
function ManyForm({ layout, picked, act }: { layout: Layout; picked: Picked[]; act: (action: InspectorAction) => void }) {
  const racks = picked.flatMap((p) => (p.kind === 'rack' ? [p.item] : []))
  const others = picked.length - racks.length
  const shared = racks.length ? racks.map((rack) => rack.storageClass ?? '').every((id, _, all) => id === all[0]) : false
  const parts = [racks.length ? count(racks.length, 'raft', 'rafturi') : '', others ? count(others, 'alt element', 'alte elemente') : ''].filter(
    Boolean,
  )
  return (
    <>
      <p className="layout-summary">{parts.join(' și ')}. Trage-le pe plan ca să le muți împreună.</p>
      {racks.length > 0 && (
        <Select
          label="Clasa de marfă a rândurilor"
          field="bulkClass"
          value={shared ? (racks[0].storageClass ?? '') : '*'}
          options={[['*', '—'], ...classOptions(layout)]}
        />
      )}
      <div className="layout-actions">
        <Button type="button" variant="destructive" size="sm" onClick={() => act({ type: 'delete' })}>
          Șterge tot ce e ales
        </Button>
      </div>
    </>
  )
}

/** Titlul panoului: elementul ales, câte sunt alese sau hala. */
function titleOf(picked: Picked[]) {
  if (picked.length > 1) return `${picked.length} elemente alese`
  const [only] = picked
  if (!only) return 'Hala'
  switch (only.kind) {
    case 'rack':
      return `Rândul ${only.item.row}`
    case 'zone':
      return only.item.name || ZONE_LABELS[only.item.kind] || 'Zona'
    case 'dock':
      return `Rampa ${only.item.number}`
    case 'equipment':
      return only.item.name || EQUIPMENT_LABELS[only.item.kind] || 'Echipament'
  }
}

type Props = {
  layout: Layout
  picked: Picked[]
  issues: LayoutRuleIssue[]
  canEdit: boolean
  /** Ce a scris omul într-un câmp; false dacă valoarea nu e de folosit. */
  onField: (input: FieldInput) => boolean
  onAction: (action: InspectorAction) => void
}

export function LayoutInspector({ layout, picked, issues, canEdit, onField, onAction }: Props) {
  const [only] = picked
  // fiecare element are formularul lui (cheia): ce scrie omul nu trece la altul
  const body =
    picked.length > 1 ? (
      <ManyForm layout={layout} picked={picked} act={onAction} />
    ) : !only ? (
      <HallForm layout={layout} issues={issues} act={onAction} />
    ) : only.kind === 'rack' ? (
      <RackForm key={only.item.id} layout={layout} rack={only.item} act={onAction} />
    ) : only.kind === 'zone' ? (
      <ZoneForm key={only.item.id} zone={only.item} act={onAction} />
    ) : only.kind === 'dock' ? (
      <DockForm key={only.item.id} dock={only.item} act={onAction} />
    ) : (
      <EquipmentForm key={only.item.id} item={only.item} act={onAction} />
    )
  return (
    <aside className="app-card layout-inspector" aria-labelledby="layout-inspector-title">
      <header className="app-card-head">
        <h2 id="layout-inspector-title">{titleOf(picked)}</h2>
      </header>
      <form className="layout-inspector-body" noValidate aria-live="polite" onSubmit={(event) => event.preventDefault()}>
        <fieldset disabled={!canEdit}>
          <Commit value={onField}>{body}</Commit>
        </fieldset>
      </form>
    </aside>
  )
}
