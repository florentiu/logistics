import { useCallback, useEffect, useRef, useState } from 'react'
import { usePutApiWarehouseLayoutDraft, type LayoutDraft } from '../api/generated.ts'
import { ApiError } from '../api/http.ts'
import { toast } from '../ui/toast.ts'
import type { Layout } from './layout.ts'
import { structureIssues } from './layout-rules.ts'

// Ciorna Configurației, salvată singură (layout-page.tsx): după o pauză în schimbări, peste revizia văzută. O ciornă
// salvată între timp de altcineva (409) oprește salvarea: pagina nu mai arată ce e pe server. Cu structura greșită
// (structureIssues, ca în server) ciorna nu se trimite, iar un refuz al serverului (422) o lasă nesalvată până la
// schimbarea următoare. Publicarea și restaurarea unei versiuni salvează întâi (ensureSaved): se publică ciorna salvată.

/** Pauza după ultima schimbare, până la salvare (ms). */
const SAVE_AFTER_MS = 1200

/**
 * Ce e cu ciorna: la zi, cu schimbări care așteaptă pauza, se salvează, oprită de structură sau de server (cu
 * motivul), nesalvată din altă cauză, ori salvată între timp de altcineva; și când s-a salvat ultima dată.
 */
export type SaveState = { status: 'idle' | 'pending' | 'saving' | 'blocked' | 'error' | 'conflict'; at: string | null; error: string | null }

/** `layout`: documentul de acum; `draft`: ciorna de pe server, de la care pornește editorul. */
export function useDraftSave(layout: Layout, draft: LayoutDraft, canEdit: boolean) {
  const { mutateAsync: put } = usePutApiWarehouseLayoutDraft()
  const [state, setState] = useState<SaveState>({ status: 'idle', at: draft.savedAt, error: null })
  const current = useRef(state) // starea, și pentru salvarea care e în curs
  const revision = useRef(draft.revision)
  const latest = useRef(layout) // documentul de acum, citit de salvare
  const saved = useRef(layout) // documentul de pe server
  const timer = useRef<number | undefined>(undefined)
  const saving = useRef<Promise<boolean> | null>(null)

  useEffect(() => {
    latest.current = layout
  }, [layout])
  useEffect(() => () => window.clearTimeout(timer.current), [])

  const show = useCallback((next: SaveState) => {
    current.current = next
    setState(next)
  }, [])

  /** Salvează acum ce e de salvat; true dacă ciorna e la zi. */
  const saveNow = useCallback(
    async function saveNow(): Promise<boolean> {
      window.clearTimeout(timer.current)
      if (saving.current) return saving.current
      const { status, at } = current.current
      if (status !== 'pending' && status !== 'error') return status === 'idle'
      const document = latest.current
      if (document === saved.current && revision.current > 0) {
        show({ status: 'idle', at, error: null })
        return true
      }
      const [broken] = structureIssues(document)
      if (broken) {
        show({ status: 'blocked', at, error: broken.message })
        return false
      }
      show({ status: 'saving', at, error: null })
      saving.current = (async () => {
        try {
          const answer = await put({ data: { layout: document, revision: revision.current } })
          revision.current = answer.draft.revision
          saved.current = document
          // între timp s-a mai schimbat ceva: se mai salvează o dată
          const again = latest.current !== document
          show({ status: again ? 'pending' : 'idle', at: answer.draft.savedAt, error: null })
          if (again) timer.current = window.setTimeout(() => void saveNow(), SAVE_AFTER_MS)
          return !again
        } catch (error) {
          const message = error instanceof Error ? error.message : String(error)
          if (error instanceof ApiError && error.status === 409) {
            toast(message, 'danger')
            show({ status: 'conflict', at, error: message })
          } else {
            show({ status: error instanceof ApiError && error.status === 422 ? 'blocked' : 'error', at, error: message })
          }
          return false
        } finally {
          saving.current = null
        }
      })()
      return saving.current
    },
    [put, show],
  )

  /** Documentul s-a schimbat: se salvează după o pauză în schimbări. */
  const changed = useCallback(() => {
    if (!canEdit || current.current.status === 'conflict') return
    show({ ...current.current, status: 'pending', error: null })
    window.clearTimeout(timer.current)
    timer.current = window.setTimeout(() => void saveNow(), SAVE_AFTER_MS)
  }, [canEdit, saveNow, show])

  /**
   * Ciorna salvată și la zi, și cea de pornire (care încă nu e pe server): întâi se salvează, apoi se publică. Întoarce
   * starea de după (status „idle”: la zi; altfel, de ce nu).
   */
  const ensureSaved = useCallback(async () => {
    if (revision.current === 0 && current.current.status === 'idle') show({ ...current.current, status: 'pending' })
    await saveNow()
    return current.current
  }, [saveNow, show])

  return {
    state,
    changed,
    ensureSaved,
    /** Revizia ciornei de pe server (cu ea se publică și se restaurează). */
    revision: () => revision.current,
    /** Schimbări care nu sunt încă pe server (și se mai pot salva). */
    unsaved: canEdit && state.status !== 'idle' && state.status !== 'conflict',
  }
}

export type DraftSave = ReturnType<typeof useDraftSave>
