import { defineConfig } from 'orval'

// Clientul API-ului, din contractul backend-ului (src/Logistics.Web/openapi.json), în src/api/generated.ts
// (npm run api, și singur înainte de dev și build): tipurile, câte o funcție pe adresă, care întoarce
// datele și trece prin src/api/http.ts, și pentru React Query cheile, opțiunile și hook-urile (cu varianta
// Suspense, pentru paginile încărcate de router).
export default defineConfig({
  logistics: {
    input: '../src/Logistics.Web/openapi.json',
    output: {
      target: 'src/api/generated.ts',
      client: 'react-query',
      httpClient: 'fetch',
      override: {
        mutator: { path: 'src/api/http.ts', name: 'http' },
        fetch: { includeHttpResponseReturnType: false },
        query: { useSuspenseQuery: true },
      },
    },
  },
})
