import type { AttentionResponse, PlanResponse } from '../../api/generated.ts'

/** Ce arată panoul: planul de azi și „De rezolvat”, fiecare cu dacă nu s-a putut citi. */
export type DashboardData = {
  plan?: PlanResponse
  planFailed: boolean
  attention?: AttentionResponse
  attentionFailed: boolean
}
