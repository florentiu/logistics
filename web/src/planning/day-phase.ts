import { timeOf } from '../ui/format.ts'

export type PlanningHours = { cutoff: string; planningEnd: string }

const minutesOf = (time: string) => {
  const [hours, minutes] = time.split(':').map(Number)
  return hours * 60 + minutes
}

export function duration(minutes: number) {
  const hours = Math.floor(minutes / 60)
  return hours ? `${hours} h ${minutes % 60} min` : `${minutes} min`
}

export function dayPhase(hours: PlanningHours, now: Date) {
  const minutes = minutesOf(timeOf(now.toISOString()))
  const cutoff = minutesOf(hours.cutoff)
  const end = minutesOf(hours.planningEnd)
  if (minutes < cutoff) return { id: 'orders', until: hours.cutoff, remaining: cutoff - minutes } as const
  if (minutes < end) return { id: 'planning', until: hours.planningEnd, remaining: end - minutes } as const
  return { id: 'closed', until: hours.planningEnd } as const
}
