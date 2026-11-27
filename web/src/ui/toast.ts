import { useSyncExternalStore } from 'react'

// Mesajele scurte despre rezultatul unui pas („AWB … generat pentru …”), jos, peste pagină. Le arată
// <Toasts /> din fereastra aplicației; fiecare pleacă singur după câteva secunde sau la clic.

export type Tone = 'success' | 'warning' | 'danger'
export type Toast = { id: number; text: string; tone: Tone }

let toasts: readonly Toast[] = []
let last = 0
const listeners = new Set<() => void>()

function publish(next: readonly Toast[]) {
  toasts = next
  listeners.forEach((listener) => listener())
}

/** Arată un mesaj: reușit (implicit), de luat aminte sau o eroare. */
export function toast(text: string, tone: Tone = 'success'): void {
  publish([...toasts, { id: ++last, text, tone }])
}

export function dismiss(id: number): void {
  publish(toasts.filter((toast) => toast.id !== id))
}

const subscribe = (listener: () => void) => {
  listeners.add(listener)
  return () => listeners.delete(listener)
}

/** Mesajele de pe ecran, în ordinea în care au venit. */
export const useToasts = () => useSyncExternalStore(subscribe, () => toasts)
