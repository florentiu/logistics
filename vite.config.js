import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { defineConfig } from "vite";

// Interfața aplicației (src/Tms.Web/Assets), pentru paginile Razor. Le leagă
// src/Tms.Web/Infrastructure/Vite.cs:
//  - `npm run build`: fișierele în src/Tms.Web/wwwroot/build, cu manifest.json (ce fișiere are
//    intrarea main.js); aplicația le servește la /build.
//  - `npm run dev`: serverul Vite, pe portul 5173; fișierul wwwroot/hot are adresa lui, iar
//    paginile iau scripturile de acolo (cu reîncărcare la fiecare schimbare).

const root = fileURLToPath(new URL("src/Tms.Web/Assets", import.meta.url));
const webroot = fileURLToPath(new URL("src/Tms.Web/wwwroot", import.meta.url));
const devServer = "http://localhost:5173";

// wwwroot/hot: cât rulează serverul Vite, aplicația știe de unde să ia scripturile
function hotFile() {
  const file = path.join(webroot, "hot");
  const remove = () => fs.rmSync(file, { force: true });

  return {
    name: "tms-hot-file",
    apply: "serve",
    configureServer(server) {
      server.httpServer?.once("listening", () => fs.writeFileSync(file, devServer));
      server.httpServer?.once("close", remove);
      for (const signal of ["SIGINT", "SIGTERM", "SIGHUP"]) {
        process.once(signal, () => {
          remove();
          process.exit();
        });
      }
      process.once("exit", remove);
    },
  };
}

export default defineConfig(({ command }) => ({
  root,
  // la build, fișierele stau la /build (adresele din CSS, de exemplu fonturile, le includ)
  base: command === "build" ? "/build/" : "/",
  publicDir: false,
  plugins: [hotFile()],

  build: {
    outDir: path.join(webroot, "build"),
    emptyOutDir: true,
    manifest: "manifest.json",
    rollupOptions: { input: [path.join(root, "main.js"), path.join(root, "styles/theme.scss")] },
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
