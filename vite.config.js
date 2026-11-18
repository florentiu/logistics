import { defineConfig } from "vite";
import laravel from "laravel-vite-plugin";

// Legătura cu Laravel (laravel-vite-plugin): @vite('src/main.js') în Blade,
// public/hot cât rulează `npm run dev`, manifestul în public/build la `npm run build`,
// reîncărcarea paginii când se schimbă un view sau o rută.
export default defineConfig({
  plugins: [
    laravel({
      input: ["src/main.js"],
      refresh: ["resources/views/**", "routes/**", "app/**"],
    }),
  ],

  build: {
    // three.js singur are ~560 KB; se încarcă doar pe paginile cu scene 3D
    chunkSizeWarningLimit: 700,
  },

  server: {
    watch: {
      ignored: ["**/vendor/**", "**/storage/**", "**/docker/**"],
    },
  },

  css: {
    preprocessorOptions: {
      scss: {
        // Bootstrap 5.3 folosește încă @import și funcții Sass vechi.
        // Ascundem avertismentele de depreciere care vin din el.
        quietDeps: true,
        silenceDeprecations: ["import", "global-builtin", "color-functions", "if-function"],
      },
    },
  },
});
