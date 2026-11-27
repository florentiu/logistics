// Ce află aplicația la pornire: omul din cont, instalarea și tokenul pentru cererile care schimbă
// ceva. Intrarea în cont e a serverului: fără cont, browserul merge la pagina lui de login, care îl
// întoarce apoi la adresa de acum.
import {
  getApiAntiforgery,
  getApiApp,
  getApiMe,
  type AntiforgeryResponse,
  type AppResponse,
  type MeResponse,
} from './api/generated.ts'

export type Session = { me: MeResponse; app: AppResponse; antiforgery: AntiforgeryResponse }

/** Sesiunea, sau null fără cont (401). */
export async function startSession(): Promise<Session | null> {
  const me = await getApiMe()
  switch (me.status) {
    case 200:
      break
    case 401:
      return null
    default:
      throw new Error('GET /api/me: răspuns neașteptat')
  }
  const [app, antiforgery] = await Promise.all([getApiApp(), getApiAntiforgery()])
  if (app.status !== 200 || antiforgery.status !== 200) throw new Error('GET /api/app, /api/antiforgery: răspuns neașteptat')
  return { me: me.data, app: app.data, antiforgery: antiforgery.data }
}

/** La login, cu adresa de acum ca ReturnUrl. */
export function goToLogin(): void {
  const here = window.location.pathname + window.location.search
  window.location.assign(`/login?ReturnUrl=${encodeURIComponent(here)}`)
}
