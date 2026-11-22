/**
 * Elementele marcate cu data-ref din `root`, după nume: refs(root).sceneMessage este
 * root.querySelector('[data-ref="scene-message"]'). Caută la fiecare citire, așa că găsește și
 * ce apare mai târziu (conținutul unei ferestre, un formular redesenat); lipsă → null.
 * Doar citește: o atribuire (els.x = …) ar dispărea la următoarea citire, deci dă eroare.
 */
export function refs(root) {
  return new Proxy({}, {
    get: (_, name) => (typeof name === "string" ? root.querySelector(`[data-ref="${kebab(name)}"]`) : undefined),
    set: (_, name) => {
      throw new TypeError(`refs() doar citește elementele; „${String(name)}” nu se poate atribui`);
    },
  });
}

const kebab = (name) => name.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`);
