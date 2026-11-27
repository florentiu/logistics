import { useBlocker } from '@tanstack/react-router'
import { Dropdown } from 'bootstrap'
import { GridStack } from 'gridstack'
import 'gridstack/dist/gridstack.min.css'
import { useLayoutEffect, useRef, useState } from 'react'
import { flushSync } from 'react-dom'
import type { DashboardLayout, DashboardResponse, DashboardWidgetKind } from '../../api/generated.ts'
import { Icon } from '../../ui/icon.tsx'
import { toast } from '../../ui/toast.ts'
import type { DashboardData } from './dashboard-data.ts'
import { DashboardWidgets } from './dashboard-widgets.tsx'

type Props = {
  configuration: DashboardResponse
  data: DashboardData
  onCancel: () => void
  onSave: (layout: DashboardLayout) => Promise<void>
}

export function DashboardEditor(props: Props) {
  const [seed, setSeed] = useState({ layout: props.configuration.layout, revision: 0 })
  return (
    <GridEditor
      key={seed.revision}
      {...props}
      initial={seed.layout}
      reset={seed.revision > 0}
      onReset={() => setSeed({ layout: props.configuration.default, revision: seed.revision + 1 })}
    />
  )
}

function GridEditor({
  configuration,
  initial,
  reset,
  data,
  onReset,
  onCancel,
  onSave,
}: Props & {
  initial: DashboardLayout
  reset: boolean
  onReset: () => void
}) {
  const container = useRef<HTMLDivElement>(null)
  const grid = useRef<GridStack>(null)
  const addButton = useRef<HTMLButtonElement>(null)
  const saveButton = useRef<HTMLButtonElement>(null)
  const [visible, setVisible] = useState(() => new Set(initial.widgets.map(({ id }) => id)))
  const [dirty, setDirty] = useState(reset)
  const [saving, setSaving] = useState(false)
  const hidden = configuration.kinds.filter(({ id }) => !visible.has(id))

  useBlocker({
    shouldBlockFn: () => dirty && !window.confirm('Aranjarea panoului nu e salvată. Pleci fără să o salvezi?'),
    enableBeforeUnload: dirty,
  })

  useLayoutEffect(() => {
    const instance = GridStack.init(
      {
        column: 12,
        cellHeight: 40,
        margin: 6,
        handle: '.app-card-head',
        alwaysShowResizeHandle: true,
        resizable: { handles: 'se' },
        animate: false,
      },
      container.current!,
    )!
    const menu = addButton.current!
    grid.current = instance
    instance.on('change', () => setDirty(true))
    saveButton.current?.focus()
    return () => {
      const dropdown = Dropdown.getInstance(menu)
      dropdown?.hide()
      dropdown?.dispose()
      instance.destroy(false)
      grid.current = null
    }
  }, [])

  useLayoutEffect(() => {
    grid.current?.enableMove(!saving).enableResize(!saving)
  }, [saving])

  function elementFor(id: string) {
    return container.current!.querySelector<HTMLDivElement>(`:scope > [data-widget="${CSS.escape(id)}"]`)!
  }

  function show(kind: DashboardWidgetKind) {
    const button = addButton.current!
    Dropdown.getInstance(button)?.hide()
    const { id, minW, minH } = kind
    const { w, h } = configuration.default.widgets.find((widget) => widget.id === id)!
    flushSync(() => setVisible(new Set([...visible, id])))
    const element = elementFor(id)
    grid.current!.makeWidget(element, { id, w, h, minW, minH, autoPosition: true })
    setDirty(true)
    element.querySelector<HTMLButtonElement>('.dash-widget-hide')?.focus({ preventScroll: true })
    element.scrollIntoView({ block: 'nearest' })
  }

  function hide(id: string) {
    const element = elementFor(id)
    grid.current!.removeWidget(element, false)
    element.removeAttribute('style')
    element.removeAttribute('gs-x')
    element.removeAttribute('gs-y')
    flushSync(() => setVisible(new Set([...visible].filter((widget) => widget !== id))))
    setDirty(true)
    addButton.current?.focus()
  }

  async function save() {
    const widgets = grid
      .current!.getGridItems()
      .flatMap(({ gridstackNode: node }) =>
        node?.id && node.x !== undefined && node.y !== undefined && node.w !== undefined && node.h !== undefined
          ? [{ id: node.id, x: node.x, y: node.y, w: node.w, h: node.h }]
          : [],
      )
    if (widgets.length !== visible.size) {
      toast('Aranjarea panoului nu s-a putut citi.', 'danger')
      return
    }
    setSaving(true)
    try {
      await onSave({ widgets })
    } catch (error) {
      toast(error instanceof Error ? error.message : 'Aranjarea panoului nu s-a putut salva.', 'danger')
    } finally {
      setSaving(false)
    }
  }

  return (
    <>
      <div className="dash-island" role="region" aria-label="Aranjarea panoului">
        <div className="dash-island-title">
          <Icon name="layout-dashboard" />
          <strong>Aranjezi panoul</strong>
          <span className="dash-island-hint">trage de titlu ca să muți, de colț ca să schimbi mărimea</span>
        </div>
        <div className="dash-island-actions">
          <div className="dropdown">
            <button
              ref={addButton}
              type="button"
              className="dash-island-btn dropdown-toggle"
              data-bs-toggle="dropdown"
              aria-expanded="false"
              disabled={!hidden.length || saving}
            >
              Adaugă widget
            </button>
            <ul className="dropdown-menu">
              {hidden.map((kind) => (
                <li key={kind.id}>
                  <button type="button" className="dropdown-item" disabled={saving} onClick={() => show(kind)}>
                    {kind.title}
                  </button>
                </li>
              ))}
            </ul>
          </div>
          <button type="button" className="dash-island-btn" disabled={saving} onClick={onReset}>
            Aranjarea implicită
          </button>
          <button type="button" className="dash-island-btn" disabled={saving} onClick={onCancel}>
            Renunță
          </button>
          <button ref={saveButton} type="button" className="dash-island-btn is-primary" disabled={saving} onClick={() => void save()}>
            Salvează
          </button>
        </div>
      </div>
      <DashboardWidgets configuration={configuration} layout={initial} data={data} editor={{ ref: container, visible, saving, onHide: hide }} />
    </>
  )
}
