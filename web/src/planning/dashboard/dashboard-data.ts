import type { AttentionResponse } from '../../api/generated.ts'
import type { PlanningHours } from '../day-phase.ts'

/** Câmpurile din GET /api/plan pe care le citește panoul. */
export type DashboardPlan = {
  settings: PlanningHours & { carriers: { id: string; name: string; color: number }[] }
  orders: { parcels: number; m3: number }[]
  tomorrow: unknown[]
  confirmedAt: string | null
  totals: Record<string, { count: number; parcels: number; m3: number; cost: number }>
  vehicles: { id: string; plate: string; m3: number; capacityM3: number | null; km: number; orders: unknown[] }[]
  byZone: ({ id: string; name: string; total: number } & Record<string, string | number>)[]
}

export type DashboardData = {
  plan?: DashboardPlan
  planFailed: boolean
  attention?: AttentionResponse
  attentionFailed: boolean
}
