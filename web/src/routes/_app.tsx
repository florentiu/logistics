import { createFileRoute, redirect } from '@tanstack/react-router'
import { ApiError } from '../api/http.ts'
import { loadSession } from '../session.ts'
import { Shell } from '../shell/shell.tsx'

// Paginile aplicației, în fereastra ei: cer pe cineva în cont (sesiunea din API, în contextul rutelor de
// sub ea); fără, duc la login, cu pagina cerută (după intrare, API-ul trimite înapoi acolo).
export const Route = createFileRoute('/_app')({
  beforeLoad: async ({ context, location }) => {
    try {
      return await loadSession(context.queryClient)
    } catch (error) {
      if (error instanceof ApiError && error.status === 401) throw redirect({ to: '/login', search: { ReturnUrl: location.href } })
      throw error
    }
  },
  component: Shell,
})
