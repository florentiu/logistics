import { StrictMode } from 'react'
import { createRoot } from 'react-dom/client'
import '@fontsource/ibm-plex-sans/400.css'
import '@fontsource/ibm-plex-sans/500.css'
import '@fontsource/ibm-plex-sans/600.css'
import '@fontsource/ibm-plex-mono/400.css'
import '@fontsource/ibm-plex-mono/500.css'
import './index.css'
import App from './App.tsx'
import { currentUser, goToLogin } from './auth.ts'

// Aplicația pornește doar cu cineva în cont.
const me = await currentUser()
if (me) {
  createRoot(document.getElementById('root')!).render(
    <StrictMode>
      <App me={me} />
    </StrictMode>,
  )
} else {
  goToLogin()
}
