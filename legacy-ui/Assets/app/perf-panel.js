import { num } from "./format.js";

// Contorul de cadre peste desenul unei scene de depozit (Locații 3D și pagina de probă, cu
// ?perf=1), reîmprospătat o dată pe secundă: cadrele pe secundă, cât durează unul și cât lucrează
// procesorul la el (puțin, cu cadre puține: placa video nu ține pasul), ce se desenează (toate
// trecerile cadrului) și câți pixeli, la ce calitate. Scena trebuie făcută cu measure. Scena se
// desenează doar când se schimbă ceva: în repaus, panoul spune asta, iar cadrele pe secundă se
// măsoară cât se desenează încontinuu (camera rotită câteva secunde).

const IDLE = "repaus";

/** Cere adresa contorul (?perf=1)? */
export const perfRequested = (search = location.search) => new URLSearchParams(search).get("perf") === "1";

/**
 * @param {ReturnType<import("../three/warehouse/view.js").createWarehouseView>} view scena, cu measure
 * @param {HTMLElement} viewport elementul în care desenează (panoul stă peste desen, sus în stânga)
 */
export function mountPerfPanel(view, viewport) {
  const panel = document.createElement("p");
  panel.className = "locations-perf";
  panel.setAttribute("aria-hidden", "true"); // pentru măsurat, nu pentru citit
  viewport.append(panel);
  const canvas = viewport.querySelector("canvas");
  let shown;
  view.onTick(() => {
    const stats = view.drawing ? view.stats : IDLE;
    if (stats === shown) return;
    shown = stats;
    if (stats === IDLE) {
      panel.textContent = "În repaus: nu se desenează nimic.";
      return;
    }
    if (!stats) {
      panel.textContent = "Se măsoară: rotește camera câteva secunde…";
      return;
    }
    panel.textContent = [
      // sub 10 cadre pe secundă, cu o zecimală: „0,3”, nu „0”
      `${num(stats.fps, stats.fps < 10 ? 1 : 0)} cadre/s · ${num(stats.frameMs, 1)} ms pe cadru`,
      `procesorul: ${num(stats.cpuMs, 1)} ms pe cadru`,
      `${num(stats.triangles)} triunghiuri · ${num(stats.calls)} apeluri`,
      `${num(canvas.width)} × ${num(canvas.height)} px · calitate ${view.quality === "low" ? "redusă" : "înaltă"}`,
    ].join("\n");
  });
}
