import { Outlet, createRootRouteWithContext } from '@tanstack/react-router'
import type { Me } from '../auth.ts'
import { NotFound } from '../errors/not-found.tsx'

/** Ce au toate paginile: omul din cont (main.tsx îl dă routerului). */
export type RouterContext = { me: Me }

export const Route = createRootRouteWithContext<RouterContext>()({
  component: Outlet,
  notFoundComponent: NotFound,
})
