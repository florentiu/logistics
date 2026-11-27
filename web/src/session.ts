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
import { sendAntiforgery } from './api/http.ts'

export type Session = { me: MeResponse; app: AppResponse; antiforgery: AntiforgeryResponse }

/** Sesiunea: întâi contul (fără el, celelalte nu se mai cer), apoi instalarea și tokenul, cu care pleacă de acum cererile care schimbă ceva. */
export async function startSession(): Promise<Session> {
  const me = await getApiMe()
  const [app, antiforgery] = await Promise.all([getApiApp(), getApiAntiforgery()])
  sendAntiforgery(antiforgery)
  return { me, app, antiforgery }
}
