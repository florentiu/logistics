import type { QueryClient } from '@tanstack/react-query'
import { Outlet, createRootRouteWithContext } from '@tanstack/react-router'
import { NotFound } from '../errors/not-found.tsx'

/** Ce au toate rutele, prin router (main.tsx): datele de pe server (React Query). */
export type RouterContext = { queryClient: QueryClient }

// Login-ul e o pagină singură; celelalte au fereastra aplicației și cer pe cineva în cont (_app.tsx).
export const Route = createRootRouteWithContext<RouterContext>()({
  component: Outlet,
  notFoundComponent: NotFound,
})
