// Ce au în comun câmpurile de dată și de oră (<date-field>, <time-field>): câmpul nativ rămâne în
// formular, ascuns, cu numele și valoarea lui; un buton îi ține locul pe ecran, iar alegerile se
// deschid într-o fereastră (popover) lângă câmp, în ecranul vizibil.

const MIRRORED = ["class", "disabled", "aria-invalid", "aria-describedby"];
const nativeValue = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value");

let count = 0;

/** Se poate face câmpul (browserul are popover)? Altfel rămâne câmpul nativ. */
export const supported = () => typeof HTMLElement.prototype.showPopover === "function";

/**
 * Ascunde câmpul nativ și îi ia id-ul: îl primește butonul, ca <label for> să-l numească.
 * @param {HTMLInputElement} input
 * @param {string} prefix „date-field”, „time-field”: pentru id-urile făcute aici
 * @returns {{ n: number, id: string, label: HTMLLabelElement | null }} un număr unic (pentru
 *   id-urile ferestrei), id-ul butonului și eticheta câmpului (cu id, pentru aria-labelledby)
 */
export function adopt(input, prefix) {
  const n = ++count;
  const id = input.id || `${prefix}-${n}`;
  const label = input.id ? document.querySelector(`label[for="${CSS.escape(input.id)}"]`) : null;
  if (label && !label.id) label.id = `${id}-label`;
  input.removeAttribute("id");
  input.hidden = true;
  input.tabIndex = -1;
  return { n, id, label };
}

/**
 * Butonul urmează câmpul nativ: valoarea scrisă de pagină (input.value = …), focus(), disabled,
 * clasele is-invalid / is-edited, aria-invalid și aria-describedby, plus `attributes` (ce mai
 * contează pentru câmp, de exemplu min și max). `changed` rulează după fiecare schimbare.
 * @returns {{ connect(): void, disconnect(): void }} urmărirea atributelor: pornită (și adusă la
 *   zi) când câmpul intră în pagină, oprită când iese
 */
export function mirror(input, toggle, changed, attributes = []) {
  const sync = () => {
    for (const name of ["is-invalid", "is-edited"]) toggle.classList.toggle(name, input.classList.contains(name));
    for (const name of ["aria-invalid", "aria-describedby"]) {
      if (input.hasAttribute(name)) toggle.setAttribute(name, input.getAttribute(name));
      else toggle.removeAttribute(name);
    }
    toggle.disabled = input.disabled;
    changed();
  };
  Object.defineProperty(input, "value", {
    configurable: true,
    get() {
      return nativeValue.get.call(this);
    },
    set(value) {
      nativeValue.set.call(this, value);
      sync();
    },
  });
  input.focus = (options) => toggle.focus(options);
  const observer = new MutationObserver(sync);

  return {
    connect() {
      observer.observe(input, { attributes: true, attributeFilter: [...MIRRORED, ...attributes] });
      sync();
    },
    disconnect() {
      observer.disconnect();
    },
  };
}

/** Scrie valoarea aleasă în câmpul nativ și anunță pagina (input, apoi change), dacă e alta. */
export function choose(input, value) {
  if (value === input.value) return;
  input.value = value;
  input.dispatchEvent(new Event("input", { bubbles: true }));
  input.dispatchEvent(new Event("change", { bubbles: true }));
}

/** Închide fereastra (dacă e deschisă) și pune focusul înapoi pe buton. */
export function close(popover, toggle) {
  if (!popover.matches(":popover-open")) return;
  popover.hidePopover();
  toggle.focus();
}

/**
 * Fereastra stă lângă câmp: sub `anchor` (sau deasupra, unde e mai mult loc), în ecranul vizibil
 * (visualViewport: și cu tastatura telefonului deschisă), și îl urmează la derulare și când își
 * schimbă mărimea. Se vede abia după ce e așezată (data-positioned, din CSS). La deschidere:
 * `opened` (după prima așezare), apoi, în cadrul următor, `focus`. Cu `matchWidth`, fereastra e
 * cel puțin cât câmpul. Fereastra primește --picker-viewport-width și --picker-viewport-height
 * (cât loc are), pentru CSS.
 * @returns {() => void} oprirea urmăririi (când câmpul iese din pagină)
 */
export function anchored(popover, anchor, toggle, { opened, focus, matchWidth = false } = {}) {
  const place = () => {
    if (!popover.matches(":popover-open")) return;
    const viewport = window.visualViewport;
    const width = viewport?.width ?? document.documentElement.clientWidth;
    const height = viewport?.height ?? window.innerHeight;
    const x = viewport?.offsetLeft ?? 0;
    const y = viewport?.offsetTop ?? 0;
    const box = anchor.getBoundingClientRect();
    const gap = 6;
    const margin = 8;
    popover.style.setProperty("--picker-viewport-width", `${Math.max(0, width - 2 * margin)}px`);
    popover.style.setProperty("--picker-viewport-height", `${Math.max(0, height - 2 * margin)}px`);
    if (matchWidth) popover.style.minInlineSize = `${Math.round(box.width)}px`;
    const { offsetWidth: panelWidth, offsetHeight: panelHeight } = popover;
    const above = box.top - y - margin - gap;
    const below = y + height - margin - box.bottom - gap;
    const top = panelHeight <= below || below >= above ? box.bottom + gap : box.top - gap - panelHeight;
    popover.style.top = `${Math.max(y + margin, Math.min(top, y + height - panelHeight - margin))}px`;
    popover.style.left = `${Math.max(x + margin, Math.min(box.left, x + width - panelWidth - margin))}px`;
    popover.dataset.positioned = "";
  };
  const resize = new ResizeObserver(place);
  const reposition = () => place();
  const stop = () => {
    resize.disconnect();
    window.removeEventListener("resize", reposition);
    window.removeEventListener("scroll", reposition, { capture: true });
    window.visualViewport?.removeEventListener("resize", reposition);
    window.visualViewport?.removeEventListener("scroll", reposition);
  };

  popover.addEventListener("beforetoggle", (event) => {
    if (event.newState !== "open") delete popover.dataset.positioned;
  });
  popover.addEventListener("toggle", (event) => {
    const open = event.newState === "open";
    toggle.setAttribute("aria-expanded", open);
    if (!open) {
      stop();
      return;
    }
    place();
    opened?.();
    resize.observe(popover);
    window.addEventListener("resize", reposition);
    window.addEventListener("scroll", reposition, { capture: true, passive: true });
    window.visualViewport?.addEventListener("resize", reposition);
    window.visualViewport?.addEventListener("scroll", reposition);
    requestAnimationFrame(() => {
      if (!popover.matches(":popover-open")) return;
      place();
      focus?.();
    });
  });

  return stop;
}
