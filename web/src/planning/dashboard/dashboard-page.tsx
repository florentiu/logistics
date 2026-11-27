import { useQuery, useQueryClient } from '@tanstack/react-query'
import { useLayoutEffect, useRef, useState } from 'react'
import {
  getGetApiDashboardQueryKey,
  useGetApiAttention,
  useGetApiDashboard,
  usePutApiDashboard,
  type DashboardLayout,
  type DashboardResponse,
} from '../../api/generated.ts'
import { http } from '../../api/http.ts'
import { toast } from '../../ui/toast.ts'
import type { DashboardPlan } from './dashboard-data.ts'
import type { DashboardEditor } from './dashboard-editor.tsx'
import { DashboardMetrics } from './dashboard-metrics.tsx'
import { DashboardWidgets } from './dashboard-widgets.tsx'

export function DashboardPage({ layout }: { layout: DashboardResponse }) {
  const client = useQueryClient()
  const { mutateAsync: save } = usePutApiDashboard()
  const { data: configuration = layout } = useGetApiDashboard({ query: { initialData: layout } })
  const [Editor, setEditor] = useState<typeof DashboardEditor | null>(null)
  const [opening, setOpening] = useState(false)
  const arrangeButton = useRef<HTMLButtonElement>(null)
  const restoreFocus = useRef(false)
  const plan = useQuery({
    queryKey: ['/api/plan'],
    queryFn: ({ signal }) => http<DashboardPlan>('/api/plan', { method: 'GET', signal }),
    refetchInterval: 30_000,
  })
  const attention = useGetApiAttention({ query: { refetchInterval: 60_000 } })
  const data = {
    plan: plan.data,
    planFailed: plan.isLoadingError,
    attention: attention.data,
    attentionFailed: attention.isLoadingError,
  }

  function closeEditor() {
    restoreFocus.current = true
    setEditor(null)
  }

  useLayoutEffect(() => {
    if (!Editor && restoreFocus.current) {
      arrangeButton.current?.focus()
      restoreFocus.current = false
    }
  }, [Editor])

  async function openEditor() {
    setOpening(true)
    try {
      const { DashboardEditor } = await import('./dashboard-editor.tsx')
      setEditor(() => DashboardEditor)
    } catch {
      toast('Aranjarea nu s-a putut deschide. Reîncarcă pagina și încearcă din nou.', 'danger')
    } finally {
      setOpening(false)
    }
  }

  async function saveLayout(next: DashboardLayout) {
    const saved = await save({ data: next })
    client.setQueryData<DashboardResponse>(getGetApiDashboardQueryKey(), (current) => ({ ...(current ?? configuration), layout: saved }))
    closeEditor()
    toast('Aranjarea panoului a fost salvată pentru toți utilizatorii.')
  }

  return (
    <>
      <title>Panou principal · Logistics</title>
      <div className="dash">
        <DashboardMetrics
          plan={data.plan}
          failed={data.planFailed}
          arranging={Boolean(Editor)}
          opening={opening}
          arrangeButton={arrangeButton}
          onArrange={configuration.canArrange ? () => void openEditor() : undefined}
        />
        {Editor && configuration.canArrange ? (
          <Editor configuration={configuration} data={data} onCancel={closeEditor} onSave={saveLayout} />
        ) : (
          <DashboardWidgets configuration={configuration} layout={configuration.layout} data={data} />
        )}
      </div>
    </>
  )
}
