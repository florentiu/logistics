// Toate cererile spre API trec pe aici: funcțiile din generated.ts (orval) o cheamă pe http(). O cerere
// care schimbă ceva poartă tokenul antiforgery al sesiunii. Un răspuns bun e JSON-ul lui; unul cu eroare
// devine ApiError, cu mesajul pentru om. Fără cont (401), browserul merge la pagina de login a serverului,
// care îl întoarce apoi la adresa de acum.

/** Serverul a răspuns, dar cu o eroare (status 4xx sau 5xx): mesajul e pentru om, corpul (ProblemDetails) e cum a venit. */
export class ApiError extends Error {
  readonly status: number
  readonly problem: unknown

  constructor(status: number, message: string, problem: unknown) {
    super(message)
    this.name = 'ApiError'
    this.status = status
    this.problem = problem
  }
}

/** Tipul erorilor din funcțiile generate (orval îl dă cu forma corpului din contract, pe care nu o citim). */
export type ErrorType<_Body> = ApiError

/** Tokenul antiforgery: numele antetului și valoarea. */
export type Antiforgery = { headerName: string; token: string }

let antiforgery: Antiforgery | undefined

/** Tokenul cu care pleacă de acum cererile care schimbă ceva (session.ts îl dă la pornire). */
export function sendAntiforgery(value: Antiforgery): void {
  antiforgery = value
}

export async function http<T>(url: string, init: RequestInit): Promise<T> {
  const headers = new Headers(init.headers)
  if (antiforgery && (init.method ?? 'GET') !== 'GET') headers.set(antiforgery.headerName, antiforgery.token)
  const response = await fetch(url, { ...init, headers })
  if (response.status === 401) goToLogin()
  const body = await response.text()
  const json = body !== '' && (response.headers.get('content-type') ?? '').includes('json') ? (JSON.parse(body) as unknown) : undefined
  if (!response.ok) throw new ApiError(response.status, messageOf(response.status, json), json)
  return json as T
}

/** Mesajul unei erori: al serverului (`detail` din ProblemDetails) sau unul după status. */
function messageOf(status: number, problem: unknown): string {
  const detail = typeof problem === 'object' && problem !== null && 'detail' in problem ? problem.detail : undefined
  if (typeof detail === 'string') return detail
  if (status === 400) return 'Pagina a expirat. Reîncarcă pagina și încearcă din nou.'
  if (status === 403) return 'Nu ai drepturi pentru asta.'
  return `Eroare de la server (${status}).`
}

function goToLogin(): void {
  const here = window.location.pathname + window.location.search
  window.location.assign(`/login?ReturnUrl=${encodeURIComponent(here)}`)
}
