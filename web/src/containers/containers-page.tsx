import { zodResolver } from '@hookform/resolvers/zod'
import { Link, getRouteApi, useNavigate } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useForm } from 'react-hook-form'
import type { z } from 'zod'
import { useGetApiContainersSuspense, usePostApiContainers, type ContainerEntry } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { controlProps } from '../ui/form.ts'
import { count, dayTimeOf, formatNumber, rangeOf } from '../ui/format.ts'
import { Pager } from '../ui/pager.tsx'
import { StatusChip } from '../ui/statuses.tsx'
import { toast } from '../ui/toast.ts'
import { addSchema } from './container-schemas.ts'
import { Input } from '../components/ui/input.tsx'

const route = getRouteApi('/_app/containers/')

const column = createColumnHelper<ListFeatures, ContainerEntry>()
const numberOf = (container: ContainerEntry) => container.number

/** Sosirea: cea reală, altfel cea estimată (roșie, dacă a trecut fără ca nava să fi ajuns). */
function Arrival({ container }: { container: ContainerEntry }) {
  if (container.ata) return <span title="Sosit">{dayTimeOf(container.ata)}</span>
  if (!container.eta) return <span className="cell-muted">—</span>
  return (
    <span className={container.etaPassed ? 'text-danger' : undefined} title={container.etaPassed ? 'ETA a trecut, nava nu a sosit' : 'Sosire estimată'}>
      {dayTimeOf(container.eta)}
    </span>
  )
}

const columns = column.columns([
  column.accessor('number', {
    header: 'Container',
    cell: ({ row: { original: container } }) => (
      <>
        <Link to="/containers/$number" params={{ number: container.number }} className="mono fw-medium">
          {container.number}
        </Link>
        <span className="container-sub">{container.line?.name ?? 'Linia nu e știută încă'}</span>
      </>
    ),
  }),
  column.accessor('statusTitle', {
    header: 'Unde e',
    cell: ({ row: { original: container } }) => (
      <>
        <StatusChip title={container.statusTitle} tone={container.tone} />
        <span className="container-sub">{container.text}</span>
      </>
    ),
  }),
  column.accessor((container) => container.vessel?.name ?? '—', { id: 'vessel', header: 'Nava' }),
  column.display({
    id: 'route',
    header: 'Drumul',
    cell: ({ row: { original: container } }) => `${container.origin?.name ?? '—'} → ${container.destination?.name ?? '—'}`,
  }),
  column.display({ id: 'eta', header: 'ETA', meta: { className: 'mono' }, cell: ({ row: { original: container } }) => <Arrival container={container} /> }),
  column.accessor('checkedAt', {
    header: 'Întrebat',
    cell: ({ row: { original: container } }) => (
      <>
        {!container.active ? (
          <span className="cell-muted">Oprit</span>
        ) : (
          container.checkedAt && (
            <>
              <span className="mono">{dayTimeOf(container.checkedAt)}</span>
              <span className="container-sub">{container.sourceName ?? 'nicio sursă'}</span>
            </>
          )
        )}
        {container.problem && <span className={`container-sub text-${container.problemTone}`}>{container.problem}</span>}
      </>
    ),
  }),
])

/** „Urmărește”: codul scris (cu sau fără spații și liniuțe) se urmărește, apoi se deschide pagina lui. */
function AddForm() {
  const navigate = useNavigate()
  const { mutateAsync: add } = usePostApiContainers()
  const form = useForm<z.input<typeof addSchema>, unknown, z.output<typeof addSchema>>({ resolver: zodResolver(addSchema), defaultValues: { number: '' } })
  const { errors, isSubmitting } = form.formState

  async function submit({ number }: z.output<typeof addSchema>) {
    try {
      const { container } = await add({ data: { number } })
      toast(`${container.number}: urmărit.`)
      void navigate({ to: '/containers/$number', params: { number: container.number } })
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    }
  }

  return (
    <form className="list-filters" onSubmit={(event) => void form.handleSubmit(submit)(event)} aria-label="Urmărește un container" noValidate>
      <div className="list-filter list-search">
        <label htmlFor="f-number">Codul containerului</label>
        <Input
          size="sm"
          className="mono"
          type="text"
          {...controlProps('number', errors)}
          placeholder="ex. MSKU1234565"
          autoComplete="off"
          maxLength={20}
          required
          {...form.register('number')}
        />
        <FieldMessage path="number" errors={errors} />
      </div>
      <div className="list-filter-actions">
        <Button type="submit" size="sm" disabled={isSubmitting}>
          Urmărește
        </Button>
      </div>
    </form>
  )
}

/**
 * Containere: cele urmărite întâi, apoi după ETA, pe pagini: unde e fiecare, nava, drumul, sosirea și când s-a
 * întrebat sursa (sau de ce nu vin date). Un cod nou se urmărește de sus; harta și sursele, lângă titlu.
 */
export function ContainersPage() {
  const search = route.useSearch()
  const { data } = useGetApiContainersSuspense(search) // încărcate deja de rută
  const stopped = data.total - data.active
  const summary =
    (data.active === 1 ? 'Un container urmărit' : count(data.active, 'container urmărit', 'containere urmărite')) +
    (stopped > 0 ? ` · ${formatNumber(stopped)} oprite` : '')

  return (
    <div className="containers-page list-page">
      <title>Containere · Logistics</title>
      <TitleActions>
        <Button asChild variant="outline" size="sm">
          <Link to="/containers/map">
            Harta
          </Link>
        </Button>
        <Button asChild variant="outline" size="sm">
          <Link to="/containers/sources">
            Surse
          </Link>
        </Button>
      </TitleActions>
      <section className="list-panel app-card" aria-label="Containerele urmărite">
        <AddForm />
        <DataTable
          tableClassName="table table-striped table-hover align-top app-table containers-table"
          columns={columns}
          data={data.containers}
          rowId={numberOf}
          rowClassName={(container) => (container.active ? undefined : 'is-stopped')}
          label="Tabel containere"
          empty="Niciun container urmărit. Scrie codul de pe container sau din documente."
        />
        <footer className="list-footer">
          <span className="small text-body-secondary">
            {rangeOf(data.page, data.perPage, data.total)}
            {summary}
          </span>
          <Pager page={data.page} lastPage={Math.max(Math.ceil(data.total / data.perPage), 1)} label="Paginile containerelor" />
        </footer>
      </section>
    </div>
  )
}
