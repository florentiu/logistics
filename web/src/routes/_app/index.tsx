import { createFileRoute } from '@tanstack/react-router'

// Pagina de pornire; deocamdată arată doar cine e în cont.
export const Route = createFileRoute('/_app/')({
  component: Home,
})

function Home() {
  const { me } = Route.useRouteContext()
  return <div>{me.name}</div>
}
