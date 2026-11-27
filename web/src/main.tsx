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
import { currentUser, goToLogin } from './auth.ts'
import { routeTree } from './routeTree.gen.ts'

// omul din cont îl dă RouterProvider, mai jos
const router = createRouter({ routeTree, context: { me: undefined! } })

declare module '@tanstack/react-router' {
  interface Register {
    router: typeof router
  }
}

// Aplicația pornește doar cu cineva în cont; omul din cont ajunge la toate paginile prin router.
const me = await currentUser()
if (me) {
  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      <RouterProvider router={router} context={{ me }} />
    </StrictMode>,
  )
} else {
  goToLogin()
}
