import type { Me } from './auth.ts'

// Aplicația; paginile vin pe rând. Deocamdată arată doar cine e în cont.
function App({ me }: { me: Me }) {
  return <main>{me.name}</main>
}

export default App
