import type { QueryClient } from '@tanstack/react-query'
import { Outlet, createRootRouteWithContext, useLocation } from '@tanstack/react-router'
import { useLayoutEffect } from 'react'
import { NotFound } from '../errors/not-found.tsx'
import loginStyles from '../styles/login.scss?url'
import appStyles from '../styles/main.scss?url'
import componentStyles from '../styles/tailwind.css?url'

/** Ce au toate rutele, prin router (main.tsx): datele de pe server (React Query). */
export type RouterContext = { queryClient: QueryClient }

// Login-ul e o pagină singură; celelalte au fereastra aplicației și cer pe cineva în cont (_app.tsx).
// Foile de stil au `precedence`: React le pune în <head>, în ordinea în care le întâlnește, și arată pagina
// abia după ce s-au încărcat, nu întâi fără stil. Întâi componentele (tailwind.css), apoi foaia paginii, care
// le poate ajusta. O foaie pusă așa rămâne în document: după un 401 în aplicație, login-ul are și foaia
// aplicației, care îi dă aceleași valori (login.scss e făcut din aceleași surse).
export const Route = createRootRouteWithContext<RouterContext>()({
  component: Root,
  notFoundComponent: () => (
    <>
      <link rel="stylesheet" href={componentStyles} precedence="components" />
      <link rel="stylesheet" href={appStyles} precedence="app" />
      <NotFound />
    </>
  ),
})

function Root() {
  const login = useLocation({ select: (location) => location.pathname === '/login' })

  useLayoutEffect(() => {
    document.documentElement.classList.toggle('login-document', login)
    return () => document.documentElement.classList.remove('login-document')
  }, [login])

  return (
    <>
      <link rel="stylesheet" href={componentStyles} precedence="components" />
      <link rel="stylesheet" href={login ? loginStyles : appStyles} precedence="app" />
      <Outlet />
    </>
  )
}
