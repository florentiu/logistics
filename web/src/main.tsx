import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { MutationCache, QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, createRouter } from '@tanstack/react-router'
import '@fontsource/ibm-plex-sans/400.css'
import '@fontsource/ibm-plex-sans/500.css'
import '@fontsource/ibm-plex-sans/600.css'
import '@fontsource/ibm-plex-mono/400.css'
import '@fontsource/ibm-plex-mono/500.css'
import './index.css'
import './i18n.ts'
import { ApiError } from './api/http.ts'
import { startSession } from './session.ts'
import { routeTree } from './routeTree.gen.ts'

// Datele de pe server, ținute minte și citite din nou (React Query). O cerere la care serverul a răspuns
// cu o eroare nu se repetă: ar primi același răspuns. Una fără răspuns (rețeaua) se mai încearcă de trei
// ori, ca implicit în React Query. După orice pas (reușit sau refuzat), datele de pe ecran se citesc din
// nou: un pas poate schimba lista, „De rezolvat” și bara de status deodată.
const queryClient: QueryClient = new QueryClient({
  defaultOptions: {
    queries: { retry: (failures, error) => !(error instanceof ApiError) && failures < 3 },
  },
  mutationCache: new MutationCache({ onSettled: () => queryClient.invalidateQueries() }),
})

// Aplicația pornește doar cu cineva în cont: fără cont, startSession nu ajunge până aici (login).
const session = await startSession()
const router = createRouter({ routeTree, context: { ...session, queryClient } })

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router
  }
}

createRoot(document.getElementById('root')!).render(
  <StrictMode>
    <QueryClientProvider client={queryClient}>
      <RouterProvider router={router} />
    </QueryClientProvider>
  </StrictMode>,
)
