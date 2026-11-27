// Omul din cont, de la API. Intrarea în cont e a serverului: fără cont, browserul merge la pagina
// lui de login, care îl întoarce apoi la adresa de acum.

export type Me = {
  name: string
  email: string
  role: string
  permissions: string[]
}

/** Omul din cont (GET /api/me), sau null fără cont (401). */
export async function currentUser(): Promise<Me | null> {
  const response = await fetch('/api/me', { headers: { Accept: 'application/json' } })
  if (response.status === 401) return null
  if (!response.ok) throw new Error(`GET /api/me: ${response.status}`)
  return (await response.json()) as Me
}

/** La login, cu adresa de acum ca ReturnUrl. */
export function goToLogin(): void {
  const here = window.location.pathname + window.location.search
  window.location.assign(`/login?ReturnUrl=${encodeURIComponent(here)}`)
}
