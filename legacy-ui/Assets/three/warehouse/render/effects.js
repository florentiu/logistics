import { GTAOPass } from "three/addons/postprocessing/GTAOPass.js";
import { COLORS } from "../core/palette.js";
import { Edges } from "./edges.js";

// Efectele pe tot ecranul, după ce s-a desenat scena depozitului. Le primește viewport.js (effects)
// și le dă renderer-ului (setEffects), care le rulează în ordine și pune la sfârșit tone mapping-ul
// și culorile pentru ecran.

/**
 * Ocluzia ambientală (GTAO din three.js): umbra de contact din colțuri, dintre cutii, de sub paleți
 * și de la piciorul rafturilor. Lucrează pe adâncimea scenei deja desenate (needsDepthTexture: o
 * primește de la renderer), deci scena nu se mai desenează o dată pentru ea. Ce e transparent
 * (rafturile estompate, harta de căldură) nu scrie adâncime, deci nu face nici umbră.
 */
class AmbientOcclusion extends GTAOPass {
  needsDepthTexture = true;

  setDepthTexture(texture) {
    this.setGBuffer(texture);
  }
}

/**
 * Efectele, în ordinea în care se aplică (passes); fără ocluzia ambientală la calitatea redusă
 * (quality.js). edges: contururile CAD, pe care scena le oprește cu texturile (edges.enabled).
 */
export function createEffects(scene, camera, { ambientOcclusion = true } = {}) {
  // contururile la sfârșit, peste umbre
  const edges = new Edges(scene, camera, { color: COLORS.line, strength: 0.9 });
  return { passes: ambientOcclusion ? [createAmbientOcclusion(scene, camera), edges] : [edges], edges };
}

function createAmbientOcclusion(scene, camera) {
  const ao = new AmbientOcclusion(scene, camera, 1, 1, undefined, {
    radius: 0.5, // m: cât de departe caută umbra (colțurile dintre cutii, piciorul raftului)
    samples: 16,
  });
  // pe jumătate: umbra de contact se vede, dar golurile adânci (sub paleți) nu ies negre și nici
  // granulația de pe suprafețele văzute foarte din unghi (podeaua de sub grinzi, în plimbare)
  ao.blendIntensity = 0.5;
  return ao;
}
