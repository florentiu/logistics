import path from "node:path";
import { fileURLToPath } from "node:url";
import { defineConfig } from "vite";

// Interfața aplicației (src/Logistics.Host/Assets), pentru paginile Razor. Le leagă
// src/Logistics.Host/Infrastructure/Vite.cs:
//  - `npm run build`: fișierele în src/Logistics.Host/wwwroot/build, cu manifest.json (ce fișiere are
//    intrările aplicației, temei și loginului); aplicația le servește la /build.
//  - `npm run dev`: serverul Vite, pe portul 5173. În Development, aplicația ia scripturile de
//    aici (Vite:DevServer din appsettings.Development.json), cu reîncărcare la fiecare schimbare.

const root = fileURLToPath(new URL("src/Logistics.Host/Assets", import.meta.url));
const webroot = fileURLToPath(new URL("src/Logistics.Host/wwwroot", import.meta.url));
const devServer = "http://localhost:5173";

export default defineConfig(({ command }) => ({
  root,
  // la build, fișierele stau la /build (adresele din CSS, de exemplu fonturile, le includ)
  base: command === "build" ? "/build/" : "/",
  publicDir: false,

  build: {
    outDir: path.join(webroot, "build"),
    emptyOutDir: true,
    manifest: "manifest.json",
    rollupOptions: {
      input: [
        path.join(root, "main.js"),
        path.join(root, "styles/main.scss"),
        path.join(root, "styles/theme.scss"),
        path.join(root, "styles/login.scss"),
      ],
    },
    // three.js singur are ~560 KB; se încarcă doar pe paginile cu scene 3D
    chunkSizeWarningLimit: 700,
  },

  server: {
    port: 5173,
    strictPort: true,
    // fonturile și imaginile din CSS vin de la serverul Vite, nu de la aplicație
    origin: devServer,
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
}));
