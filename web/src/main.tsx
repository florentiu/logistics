import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import { RouterProvider, createRouter } from '@tanstack/react-router'
import '@fontsource/ibm-plex-sans/400.css'
import '@fontsource/ibm-plex-sans/500.css'
import '@fontsource/ibm-plex-sans/600.css'
import '@fontsource/ibm-plex-mono/400.css'
import '@fontsource/ibm-plex-mono/500.css'
import './index.css'
import './i18n.ts'
import { goToLogin, startSession } from './session.ts'
import { routeTree } from './routeTree.gen.ts'

// sesiunea o dă RouterProvider, mai jos
const router = createRouter({ routeTree, context: undefined! })

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router
  }
}

// Aplicația pornește doar cu cineva în cont; sesiunea ajunge la toate paginile prin router.
const session = await startSession()
if (session) {
  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      <RouterProvider router={router} context={session} />
    </StrictMode>,
  )
} else {
  goToLogin()
}
