// Ce află aplicația la pornire: omul din cont, instalarea și tokenul pentru cererile care schimbă
// ceva. Intrarea în cont e a serverului: fără cont, api/http.ts trimite browserul la login.
import {
  getApiAntiforgery,
  getApiApp,
  getApiMe,
  type AntiforgeryResponse,
  type AppResponse,
  type MeResponse,
} from './api/generated.ts'

export type Session = { me: MeResponse; app: AppResponse; antiforgery: AntiforgeryResponse }

/** Sesiunea: întâi contul (fără el, celelalte nu se mai cer), apoi instalarea și tokenul. */
export async function startSession(): Promise<Session> {
  const me = await getApiMe()
  const [app, antiforgery] = await Promise.all([getApiApp(), getApiAntiforgery()])
  return { me, app, antiforgery }
}
