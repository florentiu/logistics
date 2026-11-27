// Toate cererile spre API trec pe aici: funcțiile din generated.ts (orval) o cheamă pe http(). Un răspuns
// bun e JSON-ul lui; unul cu eroare devine ApiError. Fără cont (401), browserul merge la pagina de login a
// serverului, care îl întoarce apoi la adresa de acum.

/** Serverul a răspuns, dar cu o eroare (status 4xx sau 5xx). */
export class ApiError extends Error {
  readonly status: number

  constructor(status: number, message: string) {
    super(message)
    this.name = 'ApiError'
    this.status = status
  }
}

/** Tipul erorilor din funcțiile generate (orval îl dă cu forma corpului din contract, pe care nu o citim). */
export type ErrorType<_Body> = ApiError

export async function http<T>(url: string, init: RequestInit): Promise<T> {
  const response = await fetch(url, init)
  if (response.status === 401) goToLogin()
  if (!response.ok) throw new ApiError(response.status, `${init.method ?? 'GET'} ${url}: ${response.status}`)
  const body = await response.text()
  return (body ? JSON.parse(body) : undefined) as T
}

function goToLogin(): void {
  const here = window.location.pathname + window.location.search
  window.location.assign(`/login?ReturnUrl=${encodeURIComponent(here)}`)
}
