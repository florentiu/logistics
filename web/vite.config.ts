import tailwindcss from '@tailwindcss/vite'
import { tanstackRouter } from '@tanstack/router-plugin/vite'
import react from '@vitejs/plugin-react'
import { fileURLToPath } from 'node:url'
import { defineConfig, type Plugin } from 'vite'

const api = {
  target: process.env.LOGISTICS_API_URL ?? 'http://localhost:5000',
  // ASP.NET construiește adresele de întoarcere OIDC cu portul API-ului.
  changeOrigin: true,
}

// https://vite.dev/config/
export default defineConfig({
  // routerul întâi: din src/routes face arborele rutelor (src/routeTree.gen.ts)
  plugins: [tanstackRouter({ target: 'react', autoCodeSplitting: true }), react(), tailwindcss(), installation()],
  // „@/…” = src/…, ca în componentele shadcn (components.json)
  resolve: { alias: { '@': fileURLToPath(new URL('./src', import.meta.url)) } },
  css: {
    preprocessorOptions: {
      scss: {
        // Aceleași opțiuni Sass ca în buildul din main.
        quietDeps: true,
        silenceDeprecations: ['import', 'global-builtin', 'color-functions', 'if-function'],
      },
    },
  },
  build: {
    // bucata three.js (0.187) are 658 kB (164 kB gzip, măsurat la build, cu BatchedMesh pentru rafturi) și nu se poate
    // împărți; restul stau sub 500 kB
    chunkSizeWarningLimit: 670,
    rolldownOptions: {
      output: {
        // three.js într-o bucată a lui: se încarcă doar pe paginile cu scene 3D și rămâne în cache între ele
        codeSplitting: { groups: [{ name: 'three', test: /node_modules[\\/]three[\\/]/ }] },
      },
    },
  },
  server: {
    // adresa pe care API-ul o știe ca a aplicației (Logistics__Frontend, appsettings.Development.json)
    port: 5174,
    strictPort: true,
    proxy: {
      '/api': api,
      '/login/sso': api,
      '/logout': api,
    },
  },
})

/**
 * În dezvoltare, browserul apelează API-ul prin Vite, de la aceeași origine cu aplicația.
 */
function installation(): Plugin {
  return {
    name: 'logistics-config',
    configureServer(server) {
      server.middlewares.use('/config.json', (_request, response) => {
        response.setHeader('Content-Type', 'application/json')
        response.setHeader('Cache-Control', 'no-cache')
        response.end(JSON.stringify({ apiUrl: `http://localhost:${server.config.server.port}` }))
      })
    },
  }
}
