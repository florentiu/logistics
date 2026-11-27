import { defineConfig } from 'orval'

// Clientul API-ului, din contractul backend-ului (src/Logistics.Web/openapi.json): tipurile și câte o
// funcție fetch pe adresă, în src/api/generated.ts (npm run api, și singur înainte de dev și build).
export default defineConfig({
  logistics: {
    input: '../src/Logistics.Web/openapi.json',
    output: {
      target: 'src/api/generated.ts',
      client: 'fetch',
    },
  },
})
