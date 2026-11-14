import { defineConfig } from "vite";
import fs from "node:fs";
import path from "node:path";

const DEV_PORT = 5173;
const hotFile = path.resolve("public/hot");

// Legătura cu CodeIgniter:
// - cât timp rulează `npm run dev`, scrie public/hot cu adresa serverului Vite
//   (helper-ul vite() din PHP îl citește);
// - reîncarcă pagina când se schimbă un fișier PHP din app/.
function codeigniter() {
  const removeHotFile = () => fs.rmSync(hotFile, { force: true });

  return {
    name: "codeigniter",
    configureServer(server) {
      server.httpServer?.once("listening", () => {
        fs.writeFileSync(hotFile, `http://localhost:${DEV_PORT}`);
      });
      server.httpServer?.once("close", removeHotFile);
      for (const signal of ["SIGINT", "SIGTERM", "SIGHUP"]) {
        process.once(signal, () => {
          removeHotFile();
          process.exit();
        });
      }

      server.watcher.add(path.resolve("app"));
      server.watcher.on("change", (file) => {
        if (file.endsWith(".php")) server.ws.send({ type: "full-reload" });
      });
    },
  };
}

export default defineConfig(({ command }) => ({
  plugins: [codeigniter()],

  // În producție fișierele sunt servite din public/build/
  base: command === "build" ? "/build/" : "/",

  // public/ e web root-ul CodeIgniter, nu folderul static al Vite
  publicDir: false,

  build: {
    outDir: "public/build",
    emptyOutDir: true,
    manifest: true,
    // three.js singur are ~560 KB; se încarcă doar pe paginile cu scene 3D
    chunkSizeWarningLimit: 700,
    rolldownOptions: {
      input: "src/main.js",
    },
  },

  server: {
    port: DEV_PORT,
    strictPort: true,
    origin: `http://localhost:${DEV_PORT}`,
    watch: {
      ignored: ["**/vendor/**", "**/writable/**"],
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
}));
