import { zodResolver } from '@hookform/resolvers/zod'
import { Link } from '@tanstack/react-router'
import { createColumnHelper } from '@tanstack/react-table'
import { useMemo } from 'react'
import { FormProvider, useForm, useFormContext, useFormState } from 'react-hook-form'
import type { z } from 'zod'
import { useGetApiContainersSourcesSuspense, usePutApiContainersSources, type SourceEntry, type SourcesResponse } from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { DataTable, type ListFeatures } from '../ui/data-table.tsx'
import { FieldMessage } from '../ui/field-message.tsx'
import { amountOf, controlProps } from '../ui/form.ts'
import { formatNumber } from '../ui/format.ts'
import { toast } from '../ui/toast.ts'
import { sourcesRequestOf, sourcesSchema, type SourcesFields } from './container-schemas.ts'
import { Input } from '../components/ui/input.tsx'

/** Formularul din sursele primite; una nefolosită își păstrează locul din listă. */
const fieldsOf = ({ sources }: SourcesResponse): SourcesFields => ({
  sources: sources.map((entry, index) => ({
    source: entry.source,
    used: entry.position !== null,
    position: entry.position ?? index + 1,
    monthlyLimit: entry.monthlyLimit,
    key: '',
  })),
})

/** Un număr al unei surse (locul în ordine, limita lunară), cu greșeala lui sub el. */
function NumberCell({ index, field, label, placeholder }: { index: number; field: 'position' | 'monthlyLimit'; label: string; placeholder?: string }) {
  const { register, control } = useFormContext<SourcesFields>()
  const { errors } = useFormState({ control, name: `sources.${index}.${field}` })
  const path = `sources.${index}.${field}`
  return (
    <>
      <Input
        size="sm"
        type="number"
        {...controlProps(path, errors)}
        min="1"
        step="1"
        placeholder={placeholder}
        aria-label={label}
        {...register(`sources.${index}.${field}`, { setValueAs: amountOf })}
      />
      <FieldMessage path={path} errors={errors} />
    </>
  )
}

function UsedCell({ index, name }: { index: number; name: string }) {
  const { register } = useFormContext<SourcesFields>()
  return <input type="checkbox" className="form-check-input" aria-label={`Folosește ${name}`} {...register(`sources.${index}.used`)} />
}

function KeyCell({ index, entry }: { index: number; entry: SourceEntry }) {
  const { register } = useFormContext<SourcesFields>()
  return (
    <Input
      size="sm"
      type="password"
      autoComplete="new-password"
      placeholder={entry.hasKey ? 'Salvată' : `Din contul ${entry.name}`}
      aria-label={`Cheia API ${entry.name}`}
      {...register(`sources.${index}.key`)}
    />
  )
}

const column = createColumnHelper<ListFeatures, SourceEntry>()

/** Coloanele surselor; cheia o scrie doar administratorul, ceilalți văd dacă e salvată. */
const columnsFor = (canEdit: boolean) =>
  column.columns([
    column.accessor('name', { header: 'Sursa', cell: (info) => <strong className="fw-medium">{info.getValue()}</strong> }),
    column.display({ id: 'used', header: 'Folosită', cell: ({ row }) => <UsedCell index={row.index} name={row.original.name} /> }),
    column.display({
      id: 'position',
      header: 'Ordinea',
      cell: ({ row }) => <NumberCell index={row.index} field="position" label={`Ordinea pentru ${row.original.name}`} />,
    }),
    column.display({
      id: 'monthlyLimit',
      header: 'Containere noi pe lună',
      cell: ({ row }) => (
        <NumberCell index={row.index} field="monthlyLimit" label={`Containere noi pe lună la ${row.original.name}`} placeholder="Fără limită" />
      ),
    }),
    column.display({
      id: 'key',
      header: 'Cheia API',
      cell: ({ row }) =>
        canEdit ? <KeyCell index={row.index} entry={row.original} /> : <span className="cell-muted">{row.original.hasKey ? 'Salvată' : 'Lipsește'}</span>,
    }),
    column.accessor('takenThisMonth', { header: 'Luna asta', meta: { className: 'num mono' }, cell: (info) => formatNumber(info.getValue()) }),
  ])

/**
 * Sursele containerelor: care se folosesc, în ce ordine, cu ce limită lunară și cheie. Le vede oricine; le schimbă
 * doar administratorul. Greșelile unui câmp apar sub el; o sursă aleasă de două ori o refuză serverul.
 */
export function SourcesPage() {
  const { data } = useGetApiContainersSourcesSuspense() // încărcate deja de rută
  const { mutateAsync: save } = usePutApiContainersSources()
  const form = useForm<SourcesFields, unknown, z.output<typeof sourcesSchema>>({ resolver: zodResolver(sourcesSchema), defaultValues: fieldsOf(data) })
  const { isSubmitting } = form.formState
  const { canEdit } = data
  const columns = useMemo(() => columnsFor(canEdit), [canEdit])

  async function submit(values: z.output<typeof sourcesSchema>) {
    try {
      form.reset(fieldsOf(await save({ data: sourcesRequestOf(values) })))
      toast('Sursele s-au salvat.')
    } catch (error) {
      toast(error instanceof Error ? error.message : String(error), 'danger')
    }
  }

  return (
    <div className="container-sources-page">
      <title>Surse containere · Logistics</title>
      <TitleActions>
        <Button asChild variant="outline" size="sm">
          <Link to="/containers">
            Toate containerele
          </Link>
        </Button>
      </TitleActions>
      {!canEdit && <div className="alert alert-info small">Sursele le poate schimba doar un administrator.</div>}
      <FormProvider {...form}>
        <form className="app-card container-sources" onSubmit={(event) => void form.handleSubmit(submit)(event)} noValidate>
          <header className="app-card-head">
            <h2>Surse</h2>
          </header>
          <p className="form-text px-3">
            Un container nou se caută la sursele bifate, în ordinea lor; prima care îl găsește îl urmărește până la capăt (reîntrebarea e gratuită). Limita
            lunară oprește sursa după atâtea containere noi în luna curentă, ca să nu treacă peste cota gratuită a contului. Cheia API se scrie doar când e
            nouă.
          </p>
          <fieldset disabled={!canEdit || isSubmitting}>
            <DataTable
              tableClassName="table align-middle app-table"
              columns={columns}
              data={data.sources}
              rowId={(entry) => entry.source}
              label="Sursele containerelor"
              empty="Nicio sursă știută."
            />
          </fieldset>
          {canEdit && (
            <footer className="container-sources-actions">
              <Button type="submit" size="sm" disabled={isSubmitting}>
                Salvează
              </Button>
            </footer>
          )}
        </form>
      </FormProvider>
    </div>
  )
}
