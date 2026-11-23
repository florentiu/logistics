/**
 * Elementele din `root` marcate cu un atribut (implicit data-ref), după valoarea lui:
 * refs(root).sceneMessage este root.querySelector('[data-ref="scene-message"]'), iar
 * refs(root, "data-action").clearStop butonul cu data-action="clear-stop". Caută la fiecare
 * citire, așa că găsește și ce apare mai târziu (conținutul unei ferestre, un formular
 * redesenat); lipsă → null. Doar citește: o atribuire (els.x = …) ar dispărea la următoarea
 * citire, deci dă eroare.
 */
export function refs(root, attribute = "data-ref") {
  return new Proxy({}, {
    get: (_, name) => (typeof name === "string" ? root.querySelector(`[${attribute}="${kebab(name)}"]`) : undefined),
    set: (_, name) => {
      throw new TypeError(`refs() doar citește elementele; „${String(name)}” nu se poate atribui`);
    },
  });
}

const kebab = (name) => name.replace(/[A-Z]/g, (letter) => `-${letter.toLowerCase()}`);

/**
 * Un singur ascultător pentru mai multe acțiuni, alese după selector:
 *
 *   root.addEventListener("click", delegate({
 *     "[data-zoom]": (button) => zoom(button.dataset.zoom),
 *     '[data-action="confirm"]': () => confirm(),
 *   }));
 *
 * De la ținta evenimentului urcăm până la elementul care ascultă. Primul element care se
 * potrivește unui selector își primește acțiunea, fn(element, event), și doar el: câștigă
 * elementul cel mai apropiat de click (butonul dintr-un rând, nu rândul). Dacă același element
 * se potrivește mai multor selectori, câștigă primul din listă.
 */
export function delegate(actions) {
  const entries = Object.entries(actions);
  return (event) => {
    const boundary = event.currentTarget;
    let el = event.target instanceof Element ? event.target : event.target?.parentElement;
    for (; el; el = el === boundary ? null : el.parentElement) {
      const entry = entries.find(([selector]) => el.matches(selector));
      if (entry) return entry[1](el, event);
    }
  };
}

/** Click simplu: butonul principal, fără Ctrl, ⌘, Shift sau Alt (cu ele, un link se deschide în altă filă). */
export const plainClick = (event) =>
  event.button === 0 && !event.ctrlKey && !event.metaKey && !event.shiftKey && !event.altKey;
