import { Link, getRouteApi } from '@tanstack/react-router'
import { useState } from 'react'
import {
  useDeleteApiContainersNumber,
  useGetApiContainersNumberSuspense,
  usePostApiContainers,
  usePostApiContainersNumberRefresh,
  type ContainerEntry,
} from '../api/generated.ts'
import { Button } from '../components/ui/button.tsx'
import { TitleActions } from '../shell/title-actions.tsx'
import { ActionDialog } from '../ui/action-dialog.tsx'
import { dayTimeOf } from '../ui/format.ts'
import { StatusChip } from '../ui/statuses.tsx'
import { StepButton } from '../ui/step-button.tsx'
import { toast } from '../ui/toast.ts'

const route = getRouteApi('/_app/containers/$number')

/** Sosirea, cu anul: cea reală, altfel cea estimată (și, dacă a trecut fără ca nava să fi ajuns, spus). */
function Arrival({ container }: { container: ContainerEntry }) {
  if (container.ata) return <>{dayTimeOf(container.ata, true)}</>
  if (!container.eta) return <>—</>
  return (
    <>
      <span className={container.etaPassed ? 'text-danger' : undefined}>{dayTimeOf(container.eta, true)}</span>
      {container.etaPassed && <span className="container-sub text-danger">a trecut, nava nu a sosit</span>}
    </>
  )
}

function StopDialog({ number, onClose }: { number: string; onClose: () => void }) {
  const stop = useDeleteApiContainersNumber()
  return (
    <ActionDialog
      title={`Oprești urmărirea lui ${number}?`}
      submit="Oprește urmărirea"
      onClose={onClose}
      onSubmit={async () => {
        await stop.mutateAsync({ number })
        toast(`${number}: nu se mai urmărește.`)
      }}
    >
      <p className="mb-0">Containerul rămâne în listă, cu ce se știe acum, dar sursa nu mai e întrebată. Îl poți urmări din nou oricând.</p>
    </ActionDialog>
  )
}

/**
 * Un container: unde e, linia, nava, drumul, sosirea și când s-a întrebat sursa, apoi drumul pe porturi, cu
 * evenimentele fiecăruia (cele estimate, marcate). Cât e urmărit, „Întreabă acum” și „Oprește urmărirea”; oprit,
 * „Urmărește din nou”.
 */
export function ContainerPage() {
  const { number } = route.useParams()
  const { data } = useGetApiContainersNumberSuspense(number) // încărcat deja de rută
  const refresh = usePostApiContainersNumberRefresh()
  const track = usePostApiContainers()
  const [stopping, setStopping] = useState(false)
  const { container, stops } = data

  return (
    <div className="container-page">
      <title>{`Container ${container.number} · Logistics`}</title>
      <TitleActions>
        <Button asChild variant="outline" size="sm">
          <Link to="/containers">
            Toate containerele
          </Link>
        </Button>
      </TitleActions>
      <div className="page-toolbar">
        {container.active ? (
          <>
            <StepButton
              variant="outline"
              size="sm"
              busy="Se întreabă…"
              onRun={async () => {
                await refresh.mutateAsync({ number })
                return `${number}: întrebat acum.`
              }}
            >
              Întreabă acum
            </StepButton>
            <Button type="button" variant="destructive" size="sm" onClick={() => setStopping(true)} aria-haspopup="dialog">
              Oprește urmărirea
            </Button>
          </>
        ) : (
          <StepButton
            variant="outline"
            size="sm"
            busy="Se întreabă…"
            onRun={async () => {
              await track.mutateAsync({ data: { number } })
              return `${number}: urmărit din nou.`
            }}
          >
            Urmărește din nou
          </StepButton>
        )}
        <span className="ms-auto">
          <StatusChip title={container.statusTitle} tone={container.tone} />
        </span>
      </div>

      <section className="app-card container-facts">
        <dl>
          <div>
            <dt>Container</dt>
            <dd className="mono fw-medium">{container.number}</dd>
          </div>
          <div>
            <dt>Linia</dt>
            <dd>
              {container.line?.name ?? '—'}
              {container.line && <span className="container-sub mono">{container.line.code}</span>}
            </dd>
          </div>
          <div>
            <dt>Unde e</dt>
            <dd>
              {container.text}
              {container.vessel && (
                <span className="container-sub">
                  {container.vessel.name}
                  {container.vessel.imo && ` · IMO ${container.vessel.imo}`}
                </span>
              )}
            </dd>
          </div>
          <div>
            <dt>Drumul</dt>
            <dd>
              {container.origin?.name ?? '—'} → {container.destination?.name ?? '—'}
            </dd>
          </div>
          <div>
            <dt>{container.ata ? 'Sosit' : 'Sosire estimată'}</dt>
            <dd className="mono">
              <Arrival container={container} />
            </dd>
          </div>
          <div>
            <dt>Întrebat</dt>
            <dd>
              <span className="mono">{container.checkedAt ? dayTimeOf(container.checkedAt) : '—'}</span>
              <span className="container-sub">{container.active ? (container.sourceName ?? 'nicio sursă') : 'urmărire oprită'}</span>
            </dd>
          </div>
        </dl>
      </section>

      {container.problem && (
        <div className={`alert alert-${container.problemTone} small`} role="status">
          {container.problem}
        </div>
      )}

      <section className="app-card container-route" aria-labelledby="route-heading">
        <header className="app-card-head">
          <h2 id="route-heading">Drumul pe porturi</h2>
        </header>
        {stops.length === 0 && <p className="cell-muted p-3 mb-0">Nicio știre de la linie încă.</p>}
        {stops.map((stop, index) => (
          <section key={index} className="container-stop" aria-label={stop.port?.name ?? 'Fără port'}>
            <h3>
              {stop.port?.name ?? 'Fără port'}
              {stop.port?.code && <span className="container-sub mono">{stop.port.code}</span>}
            </h3>
            <ol className="container-events">
              {stop.events.map((item, position) => (
                <li key={position} className={item.actual ? undefined : 'is-estimated'}>
                  <time className="mono" dateTime={item.at}>
                    {dayTimeOf(item.at, true)}
                  </time>
                  <span>
                    <strong className="fw-medium">{item.title}</strong>
                    {!item.actual && <span className="status-chip">estimat</span>}
                    {item.vessel && (
                      <span className="container-sub">
                        {item.vessel.name}
                        {item.voyage && ` · voiaj ${item.voyage}`}
                      </span>
                    )}
                  </span>
                </li>
              ))}
            </ol>
          </section>
        ))}
      </section>

      {stopping && <StopDialog number={number} onClose={() => setStopping(false)} />}
    </div>
  )
}
