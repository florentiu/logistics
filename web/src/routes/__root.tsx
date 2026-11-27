import { createRootRouteWithContext } from '@tanstack/react-router'
import { NotFound } from '../errors/not-found.tsx'
import type { Session } from '../session.ts'
import { Shell } from '../shell/shell.tsx'

// Toate paginile au sesiunea (main.tsx o dă routerului) și fereastra aplicației.
export const Route = createRootRouteWithContext<Session>()({
  component: Shell,
  notFoundComponent: NotFound,
})
