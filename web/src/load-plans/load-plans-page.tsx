import { zodResolver } from '@hookform/resolvers/zod'
import { Link, getRouteApi, useNavigate } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useForm } from 'react-hook-form'
import type { z } from 'zod'
import { useGetApiLoadPlansSpacesSuspense, useGetApiLoadPlansSuspense, usePostApiLoadPlans, type LoadPlanEntry } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { controlProps } from '../ui/form.ts'
import { count, dayTimeOf, formatDecimal, formatNumber, rangeOf } from '../ui/format.ts'
import { Pager } from '../ui/pager.tsx'
import { toast } from '../ui/toast.ts'
import { DEFAULT_SPACE, NAME_MAX, createSchema, sizeOf, spaceGroups } from './spaces.ts'
import { Input } from '../components/ui/input.tsx'
import { NativeSelect } from '../components/ui/native-select.tsx'

const route = getRouteApi('/_app/load-plans/')

const column = createColumnHelper<ListFeatures, LoadPlanEntry>()
const idOf = (plan: LoadPlanEntry) => String(plan.id)

const columns = column.columns([
  column.accessor('name', {
    header: 'Simularea',
    cell: ({ row: { original: plan } }) => (
      <Link to="/load-plans/$id" params={{ id: plan.id }} className="fw-medium">
        {plan.name}
      </Link>
    ),
  }),
  column.display({
    id: 'space',
    header: 'Spațiul',
    cell: ({ row: { original: plan } }) => (
      <>
        {plan.space.name} <span className="load-plans-sub">{sizeOf(plan.space)}</span>
      </>
    ),
  }),
  column.display({
    id: 'goods',
    header: 'Marfa',
    meta: { className: 'text-end' },
    cell: ({ row: { original: plan } }) => (
      <>
        {formatNumber(plan.placed)} din {formatNumber(plan.units)} bucăți
        {plan.units > plan.placed && <span className="load-plans-sub text-danger">{formatNumber(plan.units - plan.placed)} afară</span>}
      </>
    ),
  }),
  column.accessor('placedVolumeRatio', { header: 'Volum', meta: { className: 'text-end mono' }, cell: (info) => `${formatDecimal(info.getValue() * 100, 0)}%` }),
  column.display({
    id: 'weight',
    header: 'Greutate',
    meta: { className: 'text-end mono' },
    cell: ({ row: { original: plan } }) => (
      <>
        {formatNumber(Math.round(plan.placedWeight))} kg
        {plan.space.payload !== null && <span className="load-plans-sub">din {formatNumber(plan.space.payload)} kg</span>}
      </>
    ),
  }),
  column.accessor('savedAt', {
    header: 'Salvată',
    cell: ({ row: { original: plan } }) => (
      <>
        <span className="mono">{dayTimeOf(plan.savedAt)}</span> <span className="load-plans-sub">{plan.savedBy}</span>
      </>
    ),
  }),
])

/** Simularea nouă: numele și spațiul; se face, apoi se deschide editorul ei. */
function CreateForm() {
  const navigate = useNavigate()
  const { data } = useGetApiLoadPlansSpacesSuspense() // încărcate deja de rută
  const { mutateAsync: create } = usePostApiLoadPlans()
  const form = useForm<z.input<typeof createSchema>, unknown, z.output<typeof createSchema>>({
    resolver: zodResolver(createSchema),
    defaultValues: { name: '', space: DEFAULT_SPACE },
  })
  const { errors, isSubmitting } = form.formState

  async function submit(values: z.output<typeof createSchema>) {
    try {
      const { plan } = await create({ data: values })
      void navigate({ to: '/load-plans/$id', params: { id: plan.id! } })
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    }
  }

  return (
    <form className="list-filters" onSubmit={(event) => void form.handleSubmit(submit)(event)} aria-label="Simulare nouă" noValidate>
      <div className="list-filter list-search">
        <label htmlFor="f-name">Simulare nouă</label>
        <Input
          size="sm"
          type="text"
          {...controlProps('name', errors)}
          placeholder="ex. Import ianuarie"
          autoComplete="off"
          maxLength={NAME_MAX}
          required
          {...form.register('name')}
        />
        <FieldMessage path="name" errors={errors} />
      </div>
      <div className="list-filter">
        <label htmlFor="f-space">Container sau camion</label>
        <NativeSelect size="sm" {...controlProps('space', errors)} {...form.register('space')}>
          {spaceGroups(data.spaces).map((group) => (
            <optgroup key={group.label} label={group.label}>
              {group.spaces.map((space) => (
                <option key={space.key} value={space.key}>
                  {space.name} · {sizeOf(space)}
                </option>
              ))}
            </optgroup>
          ))}
        </NativeSelect>
      </div>
      <div className="list-filter-actions">
        <Button type="submit" size="sm" disabled={isSubmitting}>
          Creează
        </Button>
      </div>
    </form>
  )
}

/**
 * Simulări încărcare: cele salvate mai recent întâi, pe pagini, cu cât din marfă e pusă, volumul și greutatea; sus,
 * una nouă (numele și containerul sau camionul).
 */
export function LoadPlansPage() {
  const search = route.useSearch()
  const { data } = useGetApiLoadPlansSuspense(search) // încărcate deja de rută
  const summary = data.total === 1 ? 'O simulare' : count(data.total, 'simulare', 'simulări')

  return (
    <div className="load-plans-page list-page">
      <title>Simulări încărcare · Logistics</title>
      <section className="list-panel app-card" aria-label="Simulările de încărcare">
        <CreateForm />
        <DataTable
          tableClassName="table table-striped table-hover align-top app-table load-plans-table"
          columns={columns}
          data={data.plans}
          rowId={idOf}
          label="Tabel simulări"
          empty="Nicio simulare încă. Alege containerul sau camionul și dă-i un nume."
        />
        <footer className="list-footer">
          <span className="small text-body-secondary">
            {rangeOf(data.page, data.perPage, data.total)}
            {summary}
          </span>
          <Pager page={data.page} lastPage={Math.max(Math.ceil(data.total / data.perPage), 1)} label="Paginile simulărilor" />
        </footer>
      </section>
    </div>
  )
}
