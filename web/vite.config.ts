import { tanstackRouter } from '@tanstack/router-plugin/vite'
import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Aplicația pornită pe ASP.NET (dotnet run): API-ul și intrarea în cont
const backend = 'http://localhost:5000'

// https://vite.dev/config/
export default defineConfig({
  // routerul întâi: din src/routes face arborele rutelor (src/routeTree.gen.ts)
  plugins: [tanstackRouter({ target: 'react', autoCodeSplitting: true }), react()],
  server: {
    // 5173 e serverul Vite al paginilor Razor
    port: 5174,
    strictPort: true,
    // API-ul și intrarea în cont, plus fișierele paginii de login (Razor), prin care trece intrarea
    proxy: Object.fromEntries(
      ['/api', '/login', '/logout', '/signin-oidc', '/signout-callback-oidc', '/build', '/icons'].map((path) => [path, backend]),
    ),
  },
})
