// Omul din cont, de la API. Intrarea în cont e a serverului: fără cont, browserul merge la pagina
// lui de login, care îl întoarce apoi la adresa de acum.
import { getApiMe, type MeResponse } from './api/generated.ts'

export type Me = MeResponse

/** Omul din cont (GET /api/me), sau null fără cont (401). */
export async function currentUser(): Promise<Me | null> {
  const me = await getApiMe()
  switch (me.status) {
    case 200:
      return me.data
    case 401:
      return null
    default:
      throw new Error('GET /api/me: răspuns neașteptat')
  }
}

/** La login, cu adresa de acum ca ReturnUrl. */
export function goToLogin(): void {
  const here = window.location.pathname + window.location.search
  window.location.assign(`/login?ReturnUrl=${encodeURIComponent(here)}`)
}
