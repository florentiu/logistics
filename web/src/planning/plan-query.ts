import { queryOptions } from '@tanstack/react-query'
import { getApiPlan, getGetApiPlanQueryKey, type PlanResponse } from '../api/generated.ts'
import { ApiError } from '../api/http.ts'
import { today } from '../ui/format.ts'

/** Ziua cerută e azi (sau nicio zi): planul în lucru, care se schimbă și se confirmă. */
export const isToday = (date: string | undefined) => !date || date === today()

/**
 * Planul unei zile. Azi, cel în lucru, citit din nou la 30 de secunde (același cu al panoului); altă zi, cel
 * confirmat, doar de citit, sau null dacă ziua n-are plan confirmat.
 */
export function planQuery(date: string | undefined) {
  if (isToday(date)) {
    return queryOptions({
      queryKey: getGetApiPlanQueryKey(),
      queryFn: ({ signal }): Promise<PlanResponse | null> => getApiPlan(undefined, { signal }),
      refetchInterval: 30_000,
    })
  }
  return queryOptions({
    queryKey: getGetApiPlanQueryKey({ date }),
    queryFn: async ({ signal }): Promise<PlanResponse | null> => {
      try {
        return await getApiPlan({ date }, { signal })
      } catch (error) {
        if (error instanceof ApiError && error.status === 404) return null
        throw error
      }
    },
  })
}
