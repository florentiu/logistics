// Contorul de cadre al unei scene 3D (viewport.js, cu measure): pe ferestre de câte o secundă, câte
// cadre pe secundă, cât durează în medie un cadru (de la începutul lui la al următorului: ce vede
// omul) și cât din el lucrează procesorul (JavaScript: mișcarea camerei, pregătirea desenului și
// trimiterea lui la placa video). Cu procesorul puțin ocupat și totuși cadre puține, placa video
// nu ține pasul. Alături, apelurile de desenare și triunghiurile ultimului cadru, cu toate
// trecerile lui (umbre, scena, contururi). Timpii îi dă cine desenează (ms), deci contorul nu
// citește singur niciun ceas.

/** Cât ține o fereastră (ms): cifrele se schimbă o dată pe secundă, cât să se poată citi. */
const WINDOW = 1_000;

export function createFrameStats() {
  let start = null; // începutul ferestrei (ms), de la primul cadru după pornire
  let frames = 0;
  let busy = 0;
  let summary = null;

  return {
    /**
     * Un cadru: când a început (ms, ceasul cadrelor), cât a lucrat procesorul la el (ms) și ce s-a
     * desenat ({ calls, triangles }).
     */
    record(time, cpu, { calls, triangles }) {
      if (start === null) {
        start = time;
        return;
      }
      frames += 1;
      busy += cpu;
      const elapsed = time - start;
      if (elapsed < WINDOW) return;
      summary = { fps: (frames * 1_000) / elapsed, frameMs: elapsed / frames, cpuMs: busy / frames, calls, triangles };
      start = time;
      frames = 0;
      busy = 0;
    },
    /**
     * Desenul s-a oprit (pagina ascunsă, scena în repaus): cifrele de dinainte nu mai spun ce se
     * întâmplă acum, iar fereastra următoare începe de la zero.
     */
    reset() {
      start = null;
      frames = 0;
      busy = 0;
      summary = null;
    },
    /** Ultima fereastră încheiată, { fps, frameMs, cpuMs, calls, triangles }; null până la prima. */
    get summary() {
      return summary;
    },
  };
}
