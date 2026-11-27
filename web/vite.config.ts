import react from '@vitejs/plugin-react'
import { defineConfig } from 'vite'

// Aplicația pornită pe ASP.NET (dotnet run): API-ul și intrarea în cont
const backend = 'http://localhost:5000'

// https://vite.dev/config/
export default defineConfig({
  plugins: [react()],
  server: {
    // 5173 e serverul Vite al paginilor Razor
    port: 5174,
    strictPort: true,
    proxy: Object.fromEntries(
      ['/api', '/login', '/logout', '/signin-oidc', '/signout-callback-oidc'].map((path) => [path, backend]),
    ),
  },
})
