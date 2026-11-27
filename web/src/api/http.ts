// Toate cererile spre API trec pe aici: funcțiile din generated.ts (orval) o cheamă pe http(). API-ul e pe
// adresa lui (config.ts), pe același site cu aplicația: cererile pleacă cu cookie-ul sesiunii, iar
// browserul pune singur Origin-ul aplicației, după care API-ul știe că o schimbare vine de aici. Un
// răspuns bun e JSON-ul lui; unul cu eroare devine ApiError, cu mesajul pentru om. Fără cont (401),
// cine a cerut duce la login (main.tsx).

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

let base: string | undefined

/** Adresa API-ului (main.tsx o dă la pornire, din config.ts). */
export function configureApi(apiUrl: string): void {
  base = apiUrl
}

/** Adresa unei căi din API, pentru ce deschide browserul singur: o descărcare, un formular (intrarea, ieșirea). */
export function apiAddress(path: string): string {
  if (base === undefined) throw new Error('Adresa API-ului nu e încă știută (configureApi).')
  return base + path
}

export async function http<T>(url: string, init: RequestInit): Promise<T> {
  const response = await fetch(apiAddress(url), { ...init, credentials: 'include' })
  const body = await response.text()
  const json = body !== '' && (response.headers.get('content-type') ?? '').includes('json') ? (JSON.parse(body) as unknown) : undefined
  if (!response.ok) throw new ApiError(response.status, messageOf(response.status, json), json)
  return json as T
}

/** Mesajul unei erori: al serverului (`detail` din ProblemDetails) sau unul după status. */
function messageOf(status: number, problem: unknown): string {
  const detail = typeof problem === 'object' && problem !== null && 'detail' in problem ? problem.detail : undefined
  if (typeof detail === 'string') return detail
  if (status === 401) return 'Nu ești în cont.'
  if (status === 403) return 'Nu ai drepturi pentru asta.'
  return `Eroare de la server (${status}).`
}
