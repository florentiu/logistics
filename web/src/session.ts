// Cine e în cont și instalarea, pentru paginile din fereastra aplicației (routes/_app.tsx). Intrarea în
// cont e a API-ului: fără ea, cererea răspunde 401, iar ruta duce la login.
import type { QueryClient } from '@tanstack/react-query'
import { getGetApiAppQueryOptions, getGetApiMeQueryOptions, type AppResponse, type MeResponse } from './api/generated.ts'

export type Session = { me: MeResponse; app: AppResponse }

/** Sesiunea: întâi contul (fără el, instalarea nu se mai cere), apoi instalarea; ținute minte de React Query. */
export async function loadSession(queryClient: QueryClient): Promise<Session> {
  const me = await queryClient.ensureQueryData(getGetApiMeQueryOptions())
  const app = await queryClient.ensureQueryData(getGetApiAppQueryOptions())
  return { me, app }
}
