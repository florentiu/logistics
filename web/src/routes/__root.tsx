import type { QueryClient } from '@tanstack/react-query'
import { createRootRouteWithContext } from '@tanstack/react-router'
import { NotFound } from '../errors/not-found.tsx'
import type { Session } from '../session.ts'
import { Shell } from '../shell/shell.tsx'

/** Ce au toate paginile, prin router (main.tsx): sesiunea și datele de pe server (React Query). */
export type RouterContext = Session & { queryClient: QueryClient }

// Toate paginile au fereastra aplicației.
export const Route = createRootRouteWithContext<RouterContext>()({
  component: Shell,
  notFoundComponent: NotFound,
})
