import { zodResolver } from '@hookform/resolvers/zod'
import { Fragment, useEffect } from 'react'
import { useForm, useWatch } from 'react-hook-form'
import type { z } from 'zod'
import { useGetApiWarehouseLayoutVersions, type LayoutPreviewResponse } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { amountOf, controlProps } from '../ui/form.ts'
import { count, dayTimeOf, formatNumber } from '../ui/format.ts'
import { rackFootprint, type Layout } from './layout.ts'
import { FLUE, freeRows, type RowsSpec } from './layout-edit.ts'
import { RACK_TYPES, rackTypes, type RackTypeKey } from './rack-types.ts'
import { rowsSchema } from './step-schemas.ts'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'

// Ferestrele editorului Configurației (layout-page.tsx): generatorul de rânduri, publicarea (cu ce se schimbă la
// locații) și versiunile publicate, de pus înapoi în ciornă.

const metersFormat = new Intl.NumberFormat('ro-RO', { maximumFractionDigits: 2 })

type RowsInput = z.input<typeof rowsSchema>

/** Câmpurile cu măsuri ale generatorului, numite după felul raftului (null: felul nu-l are). */
const MEASURES = ['bays', 'bayWidth', 'depth', 'levels', 'firstLevel', 'pitch'] as const

/** Rândurile de rafturi de generat, de la colțul dat, rând după rând, cu culoarul în fața fiecăruia. */
export function GeneratorDialog({ layout, onGenerate, onClose }: { layout: Layout; onGenerate: (spec: RowsSpec) => void; onClose: () => void }) {
  const prints = layout.racks.map(rackFootprint)
  const preset = RACK_TYPES.pallet.preset
  const form = useForm<RowsInput, unknown, z.output<typeof rowsSchema>>({
    resolver: zodResolver(rowsSchema),
    defaultValues: {
      type: 'pallet',
      rows: 6,
      bays: 10,
      bayWidth: preset.bay / 1000,
      depth: preset.depth / 1000,
      levels: preset.levels,
      firstLevel: preset.firstLevel / 1000,
      pitch: preset.pitch / 1000,
      aisle: layout.minAisle / 1000,
      // sub rafturile de acum, după un culoar
      x: (prints.length ? Math.min(...prints.map((p) => p.x)) : 3000) / 1000,
      z: (prints.length ? Math.max(...prints.map((p) => p.z + p.width)) + layout.minAisle : layout.minAisle + 1000) / 1000,
      direction: 'x',
      column01: 'end',
      firstRow: freeRows(layout)[0] ?? 'A',
      storageClass: '',
      backToBack: true,
      markAisles: true,
    },
  })
  const { errors } = form.formState
  const type = useWatch({ control: form.control, name: 'type' }) as RackTypeKey
  const kind = RACK_TYPES[type] ?? RACK_TYPES.pallet

  // alt fel de raft: măsurile lui (la sol, primul palet e pe podea)
  useEffect(() => {
    const { bay, depth, levels, firstLevel, pitch } = RACK_TYPES[type].preset
    form.setValue('bayWidth', bay / 1000)
    form.setValue('depth', depth / 1000)
    form.setValue('levels', levels)
    form.setValue('firstLevel', firstLevel / 1000)
    form.setValue('pitch', pitch / 1000)
  }, [form, type])

  const names: Record<(typeof MEASURES)[number], string | null> = {
    bays: `${kind.fields.bays} pe rând`,
    bayWidth: kind.fields.bayWidth,
    depth: kind.fields.depth,
    levels: kind.fields.levels,
    firstLevel: kind.fields.firstLevel,
    pitch: kind.fields.pitch,
  }
  const number = (name: keyof RowsInput, label: string, unit = 'm', step = 0.01) => (
    <label className="layout-field">
      <span>{label}</span>
      <span className="layout-input">
        <Input
          size="sm"
          type="number"
          {...controlProps(name, errors, 'gen-')}
          step={step}
          inputMode="decimal"
          {...form.register(name, { setValueAs: amountOf })}
        />
        {unit && <span className="layout-unit">{unit}</span>}
      </span>
      <FieldMessage path={name} errors={errors} scope="gen-" />
    </label>
  )

  return (
    <ActionDialog title="Generează rânduri de rafturi" submit="Generează" onClose={onClose} form={form} onSubmit={async (spec) => onGenerate(spec)}>
      <p className="layout-note">
        Rafturile se pun de la colțul dat, rând după rând, cu culoarul în fața fiecăruia. Perechile spate în spate au între ele{' '}
        {metersFormat.format(FLUE / 1000)} m.
      </p>
      <div className="layout-grid">
        <label className="layout-field">
          <span>Felul rafturilor</span>
          <NativeSelect size="sm" {...form.register('type')}>
            {rackTypes.map((key) => (
              <option key={key} value={key}>
                {RACK_TYPES[key].label}
              </option>
            ))}
          </NativeSelect>
        </label>
        {number('rows', 'Câte rânduri', '', 1)}
        {MEASURES.map((name) => {
          const label = names[name]
          if (!label) return null
          const counted = name === 'bays' || name === 'levels'
          return <Fragment key={name}>{number(name, label, counted ? '' : 'm', counted ? 1 : 0.01)}</Fragment>
        })}
        {number('aisle', 'Culoarul')}
        {number('x', 'Colțul: de la vest (x)')}
        {number('z', 'Colțul: de la nord (z)')}
        <label className="layout-field">
          <span>Rândurile merg</span>
          <NativeSelect size="sm" {...form.register('direction')}>
            <option value="x">de la vest la est</option>
            <option value="z">de la nord la sud</option>
          </NativeSelect>
        </label>
        <label className="layout-field">
          <span>Coloana 01 la</span>
          <NativeSelect size="sm" {...form.register('column01')}>
            <option value="end">capătul de est / sud</option>
            <option value="start">capătul de vest / nord</option>
          </NativeSelect>
        </label>
        <label className="layout-field">
          <span>Primul rând</span>
          <Input
            size="sm"
            className="mono"
            type="text"
            {...controlProps('firstRow', errors, 'gen-')}
            maxLength={4}
            autoCapitalize="characters"
            {...form.register('firstRow')}
          />
          <FieldMessage path="firstRow" errors={errors} scope="gen-" />
        </label>
        <label className="layout-field">
          <span>Clasa de marfă</span>
          <NativeSelect size="sm" {...form.register('storageClass')}>
            <option value="">Orice marfă</option>
            {layout.storageClasses.map((c) => (
              <option key={c.id} value={c.id}>
                {c.name}
              </option>
            ))}
          </NativeSelect>
        </label>
      </div>
      <div className="form-check">
        <input className="form-check-input" type="checkbox" id="gen-back" {...form.register('backToBack')} />
        <label className="form-check-label" htmlFor="gen-back">
          Perechi spate în spate
        </label>
      </div>
      <div className="form-check">
        <input className="form-check-input" type="checkbox" id="gen-aisles" {...form.register('markAisles')} />
        <label className="form-check-label" htmlFor="gen-aisles">
          Marchează culoarele pe podea
        </label>
      </div>
    </ActionDialog>
  )
}

/** Codurile de locații, cel mult 12, apoi câte mai sunt. */
const codes = (list: string[]) => (list.length > 12 ? `${list.slice(0, 12).join(', ')} … (încă ${list.length - 12})` : list.join(', '))

/**
 * Publicarea: ce o oprește încă (regulile, locațiile scoase care au marfă) și cum se schimbă locațiile (noi, scoase,
 * rămase). Se publică doar fără nimic care s-o oprească.
 */
export function PublishDialog({
  preview,
  published,
  onPublish,
  onClose,
}: {
  preview: LayoutPreviewResponse
  published: number | null
  onPublish: () => Promise<unknown>
  onClose: () => void
}) {
  const { change, issues } = preview
  return (
    <ActionDialog
      title={published ? `Publici versiunea ${published + 1}` : 'Publici configurația'}
      submit="Publică"
      ready={preview.canPublish}
      onClose={onClose}
      onSubmit={onPublish}
    >
      {issues.length > 0 && (
        <div className="alert alert-danger small">
          <strong>Nu se poate publica încă:</strong>
          <ul className="mb-0">
            {issues.slice(0, 15).map((issue, i) => (
              <li key={i}>{issue.message}</li>
            ))}
          </ul>
        </div>
      )}
      {change.inUse.length > 0 && (
        <div className="alert alert-warning small">
          <strong>Locații scoase care au marfă</strong> (mut-o întâi pe alte rafturi):
          <ul className="mb-0">
            {change.inUse.slice(0, 15).map((location) => (
              <li key={location.code}>
                <span className="mono">{location.code}</span>:{' '}
                {location.stock.map((s) => `${s.name} (${formatNumber(s.quantity)} ${s.unit})`).join(', ')}
              </li>
            ))}
          </ul>
        </div>
      )}
      <dl className="layout-change">
        <div>
          <dt>Locații noi</dt>
          <dd>{formatNumber(change.added.length)}</dd>
        </div>
        <div>
          <dt>Scoase</dt>
          <dd>{formatNumber(change.removed.length)}</dd>
        </div>
        <div>
          <dt>Rămân</dt>
          <dd>{formatNumber(change.kept)}</dd>
        </div>
      </dl>
      {change.added.length > 0 && (
        <p className="layout-note">
          Noi: <span className="mono">{codes(change.added)}</span>
        </p>
      )}
      {change.removed.length > 0 && (
        <p className="layout-note">
          Scoase: <span className="mono">{codes(change.removed)}</span>
        </p>
      )}
      <p className="layout-note">
        Locațiile care rămân își păstrează stocul și blocarea. Publicarea intră în istoric; o versiune veche se poate pune oricând înapoi în ciornă.
      </p>
    </ActionDialog>
  )
}

/** Versiunile publicate, cea mai nouă întâi; cine poate schimba configurația pune una înapoi în ciornă. */
export function VersionsDialog({ canEdit, onRestore, onClose }: { canEdit: boolean; onRestore: (number: number) => void; onClose: () => void }) {
  const { data, isPending, isError } = useGetApiWarehouseLayoutVersions()
  const versions = data?.versions ?? []
  return (
    <ActionDialog title="Versiunile publicate" onClose={onClose}>
      {isPending ? (
        <p className="layout-note">Se încarcă versiunile…</p>
      ) : isError ? (
        <p className="layout-note text-danger">Versiunile nu s-au putut citi.</p>
      ) : versions.length === 0 ? (
        <p className="layout-note">Nicio versiune publicată încă.</p>
      ) : (
        <ul className="layout-versions" role="list">
          {versions.map((version) => (
            <li key={version.number}>
              <div>
                <strong>Versiunea {version.number}</strong> · {count(version.locations, 'locație', 'locații')}
                <br />
                <span className="layout-note">
                  {dayTimeOf(version.publishedAt, true)} · {version.publishedBy}
                </span>
              </div>
              {canEdit && (
                <Button type="button" variant="outline" size="sm" onClick={() => onRestore(version.number)}>
                  Pune în ciornă
                </Button>
              )}
            </li>
          ))}
        </ul>
      )}
    </ActionDialog>
  )
}
