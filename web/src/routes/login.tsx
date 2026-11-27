import { createFileRoute, redirect } from '@tanstack/react-router'
import { getGetApiLoginSuspenseQueryOptions } from '../api/generated.ts'
import { LoginPage } from '../login/login-page.tsx'
import { appPath, text } from '../ui/search.ts'

/** Din adresă: pagina cerută înainte de login (o cale din aplicație) și ce n-a mers la intrarea de dinainte (un cod). */
export type LoginSearch = { ReturnUrl?: string; error?: string }

// Login-ul, și fără cont; cine e deja în cont merge mai departe, la pagina cerută.
export const Route = createFileRoute('/login')({
  validateSearch: (search: Record<string, unknown>): LoginSearch => ({ ReturnUrl: appPath(search.ReturnUrl), error: text(search.error) }),
  loaderDeps: ({ search }) => search,
  loader: async ({ context, deps }) => {
    const login = await context.queryClient.ensureQueryData(getGetApiLoginSuspenseQueryOptions({ error: deps.error }))
    if (login.signedIn) throw redirect({ href: deps.ReturnUrl ?? '/' })
  },
  component: LoginPage,
})
