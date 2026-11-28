import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { MutationCache, QueryCache, QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { RouterProvider, createRouter } from '@tanstack/react-router'
import './i18n.ts'
import { ApiError, configureApi } from './api/http.ts'
import { loadConfig } from './config.ts'
import { routeTree } from './routeTree.gen.ts'

const root = createRoot(document.getElementById('root')!)

// Datele de pe server, ținute minte și citite din nou (React Query). O cerere la care serverul a răspuns
// cu o eroare nu se repetă: ar primi același răspuns. Una fără răspuns (rețeaua) se mai încearcă de trei
// ori, ca implicit în React Query. După orice pas (reușit sau refuzat), datele de pe ecran se citesc din
// nou: un pas poate schimba lista, „De rezolvat” și bara de status deodată. Fără cont (sesiunea a expirat
// între timp), oricare cerere duce la login, cu pagina de acum.
const queryClient: QueryClient = new QueryClient({
  defaultOptions: {
    queries: { retry: (failures, error) => !(error instanceof ApiError) && failures < 3 },
  },
  queryCache: new QueryCache({ onError: toLogin }),
  mutationCache: new MutationCache({ onError: toLogin, onSettled: () => queryClient.invalidateQueries() }),
})

const router = createRouter({ routeTree, context: { queryClient } })

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router
  }
}

function toLogin(error: Error) {
  if (error instanceof ApiError && error.status === 401 && router.state.location.pathname !== '/login') {
    void router.navigate({ to: '/login', search: { ReturnUrl: router.state.location.href } })
  }
}

/** Scoate ecranul de încărcare din index.html (#boot): se stinge în 0,2 s, sau pleacă direct dacă omul a cerut mai puțină mișcare. */
function hideBoot() {
  const boot = document.getElementById('boot')
  if (boot === null) return
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) {
    boot.remove()
    return
  }
  const remove = () => boot.remove()
  boot.animate({ opacity: 0 }, { duration: 200, easing: 'ease-out', fill: 'forwards' }).finished.then(remove, remove)
}

try {
  configureApi((await loadConfig()).apiUrl)
  // ecranul de încărcare stă până la prima pagină desenată: cu foaia ei de stil (__root.tsx) și cu datele ei
  const stopWaiting = router.subscribe('onRendered', () => {
    stopWaiting()
    hideBoot()
  })
  root.render(
    <StrictMode>
      <QueryClientProvider client={queryClient}>
        <RouterProvider router={router} />
      </QueryClientProvider>
    </StrictMode>,
  )
} catch (error) {
  // o instalare fără configurație: spune ce lipsește, în loc de o pagină goală
  root.render(<p role="alert">{error instanceof Error ? error.message : String(error)}</p>)
  hideBoot()
}
