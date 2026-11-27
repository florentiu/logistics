import { tanstackRouter } from '@tanstack/router-plugin/vite'
import react from '@vitejs/plugin-react'
import { defineConfig, type Plugin } from 'vite'

// Aplicația React, pe adresa ei; API-ul îl apelează la adresa din /config.json (src/config.ts).
// https://vite.dev/config/
export default defineConfig({
  // routerul întâi: din src/routes face arborele rutelor (src/routeTree.gen.ts)
  plugins: [tanstackRouter({ target: 'react', autoCodeSplitting: true }), react(), installation()],
  server: {
    // adresa pe care API-ul o știe ca a aplicației (Logistics__Frontend, appsettings.Development.json)
    port: 5174,
    strictPort: true,
  },
})

/**
 * /config.json cât se lucrează la aplicație, din aceeași variabilă ca în containerul ei
 * (web/docker/config.sh): LOGISTICS_API_URL, implicit API-ul pornit local (dotnet run).
 */
function installation(): Plugin {
  return {
    name: 'logistics-config',
    configureServer(server) {
      server.middlewares.use('/config.json', (_request, response) => {
        response.setHeader('Content-Type', 'application/json')
        response.setHeader('Cache-Control', 'no-cache')
        response.end(JSON.stringify({ apiUrl: process.env.LOGISTICS_API_URL ?? 'http://localhost:5000' }))
      })
    },
  }
}
