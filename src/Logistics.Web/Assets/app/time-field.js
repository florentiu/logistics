// Câmpul de oră al aplicației: <time-field> în jurul unui <input type="time"> (Setări: ora limită,
// sfârșitul planificării). Merge ca <date-field> (Assets/app/date-field.js):
//
//   <time-field>
//     <input type="time" id="f-cutoff" name="cutoff" value="16:00" class="form-control" required>
//   </time-field>
//
// Fără JavaScript rămâne câmpul nativ. Cu el, câmpul nativ se ascunde, dar rămâne în formular cu
// numele și valoarea lui (HH:mm). În locul lui apare un buton cu ora, care deschide lista orelor din
// `step` în `step` minute (implicit 15; ora din câmp apare și când e între ele). Lista merge din
// tastatură: săgeți, PageUp / PageDown câte o oră, Home / End, Enter alege, Esc închide, iar
// cifrele tastate („17”, „1730”) sar la ora potrivită. Ora aleasă se scrie în câmpul nativ, care
// anunță `input` și `change`. Codul paginii poate scrie `input.value`, `disabled`, clasele
// is-invalid / is-edited, aria-invalid și `focus()` pe câmpul nativ: butonul le urmează.

import { html, setHtml } from "./html.js";
import { icon } from "./icon.js";

const DAY = 24 * 60;
const TYPING_MS = 900;
const MIRRORED = ["class", "disabled", "aria-invalid", "aria-describedby"];
const nativeValue = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value");

let count = 0;

const pad = (n) => String(n).padStart(2, "0");
const text = (minutes) => `${pad(Math.floor(minutes / 60))}:${pad(minutes % 60)}`;

/** Minutele din „HH:mm”, sau null. */
function minutes(value) {
  const match = /^([01]\d|2[0-3]):([0-5]\d)/.exec(value ?? "");
  return match ? Number(match[1]) * 60 + Number(match[2]) : null;
}

class TimeField extends HTMLElement {
  #input;
  #toggle;
  #value;
  #popover;
  #list;
  #id;
  #active = null;
  #typed = "";
  #typedAt = 0;
  #observer;
  #listResize;
  #reposition = () => this.#place();

  connectedCallback() {
    if (!this.#input) {
      const input = this.querySelector(':scope > input[type="time"]');
      if (!input || typeof HTMLElement.prototype.showPopover !== "function") return;
      this.#input = input;
      this.#build();
      this.#bind();
    }
    this.#observer.observe(this.#input, { attributes: true, attributeFilter: MIRRORED });
    this.#render();
  }

  disconnectedCallback() {
    this.#observer?.disconnect();
    this.#stopFollowing();
  }

  get #step() {
    const step = Number(this.getAttribute("step"));
    return step > 0 && step <= 60 ? step : 15;
  }

  #build() {
    const input = this.#input;
    const n = ++count;
    const id = input.id || `time-field-${n}`;
    const label = input.id ? document.querySelector(`label[for="${CSS.escape(input.id)}"]`) : null;
    if (label && !label.id) label.id = `${id}-label`;
    input.removeAttribute("id");
    input.hidden = true;
    input.tabIndex = -1;
    this.#id = `time-field-${n}`;

    const toggle = document.createElement("button");
    toggle.type = "button";
    toggle.className = `${input.className} time-field-toggle`;
    toggle.id = id;
    toggle.setAttribute("popovertarget", `${this.#id}-list`);
    toggle.setAttribute("aria-controls", `${this.#id}-list`);
    toggle.setAttribute("aria-haspopup", "listbox");
    toggle.setAttribute("aria-expanded", "false");
    toggle.setAttribute("aria-labelledby", label ? `${label.id} ${id}-value` : `${id}-value`);
    setHtml(toggle, html`<span class="time-field-value" id="${id}-value"></span>${icon("clock")}`);

    const popover = document.createElement("div");
    popover.className = "time-field-popover";
    popover.id = `${this.#id}-list`;
    popover.popover = "auto";
    setHtml(popover, html`<ul class="time-field-list" role="listbox" tabindex="-1"
      aria-label="${label ? `Alege: ${label.textContent.trim().toLowerCase()}` : "Alege ora"}"></ul>`);

    this.append(toggle, popover);
    this.#toggle = toggle;
    this.#value = toggle.querySelector(".time-field-value");
    this.#popover = popover;
    this.#list = popover.querySelector("ul");
  }

  #bind() {
    const input = this.#input;
    const field = this;

    // codul paginii scrie câmpul nativ (input.value = …, input.focus()): butonul urmează
    Object.defineProperty(input, "value", {
      configurable: true,
      get() {
        return nativeValue.get.call(this);
      },
      set(value) {
        nativeValue.set.call(this, value);
        field.#render();
      },
    });
    input.focus = (options) => this.#toggle.focus(options);
    this.#observer = new MutationObserver(() => this.#mirror());
    this.#listResize = new ResizeObserver(this.#reposition);

    this.#list.addEventListener("click", (event) => {
      const option = event.target.closest("[data-value]");
      if (option) this.#pick(option.dataset.value);
    });
    this.#list.addEventListener("mousemove", (event) => {
      const option = event.target.closest("[data-minutes]");
      if (option) this.#activate(Number(option.dataset.minutes), { scroll: false });
    });
    this.#list.addEventListener("keydown", (event) => this.#key(event));
    this.#popover.addEventListener("beforetoggle", (event) => {
      if (event.newState === "open") this.#options();
      else delete this.#popover.dataset.positioned;
    });
    this.#popover.addEventListener("toggle", (event) => {
      const open = event.newState === "open";
      this.#toggle.setAttribute("aria-expanded", open);
      if (open) {
        this.#place();
        this.#activate(minutes(input.value) ?? this.#nearest(), { center: true });
        this.#listResize.observe(this.#popover);
        window.addEventListener("resize", this.#reposition);
        window.addEventListener("scroll", this.#reposition, { capture: true, passive: true });
        window.visualViewport?.addEventListener("resize", this.#reposition);
        window.visualViewport?.addEventListener("scroll", this.#reposition);
        requestAnimationFrame(() => {
          if (!this.#popover.matches(":popover-open")) return;
          this.#place();
          this.#list.focus({ preventScroll: true });
        });
      } else {
        this.#stopFollowing();
      }
    });
  }

  /** Orele din listă: din `step` în `step` minute, plus ora din câmp dacă e între ele. */
  #options() {
    const current = minutes(this.#input.value);
    const values = new Set(Array.from({ length: Math.ceil(DAY / this.#step) }, (_, i) => i * this.#step));
    if (current !== null) values.add(current);
    setHtml(this.#list, html`${[...values].sort((a, b) => a - b).map((value) => html`
      <li role="option" id="${this.#id}-${value}" data-minutes="${value}" data-value="${text(value)}"
        aria-selected="${value === current}">${text(value)}</li>`)}`);
  }

  /** Ora de acum, rotunjită la pas: lista se deschide acolo când câmpul e gol. */
  #nearest() {
    const now = new Date();
    return (Math.round((now.getHours() * 60 + now.getMinutes()) / this.#step) * this.#step) % DAY;
  }

  #activate(value, { scroll = true, center = false } = {}) {
    const option = this.#list.querySelector(`[data-minutes="${value}"]`) ?? this.#list.firstElementChild;
    if (!option) return;
    this.#list.querySelector(".is-active")?.classList.remove("is-active");
    option.classList.add("is-active");
    this.#active = Number(option.dataset.minutes);
    this.#list.setAttribute("aria-activedescendant", option.id);
    if (scroll) this.#scrollTo(option, center);
  }

  /** Derulează doar lista (nu și pagina) până la opțiune: la mijloc sau cât să se vadă. */
  #scrollTo(option, center) {
    const list = this.#list;
    const { offsetTop: top, offsetHeight: height } = option;
    if (center) list.scrollTop = top - (list.clientHeight - height) / 2;
    else if (top < list.scrollTop) list.scrollTop = top;
    else if (top + height > list.scrollTop + list.clientHeight) list.scrollTop = top + height - list.clientHeight;
  }

  /** Opțiunea la `delta` poziții de cea activă (în capetele listei rămâne acolo). */
  #move(delta) {
    const options = [...this.#list.children];
    const index = options.findIndex((option) => Number(option.dataset.minutes) === this.#active);
    const next = options[Math.min(options.length - 1, Math.max(0, index + delta))];
    if (next) this.#activate(Number(next.dataset.minutes));
  }

  #key(event) {
    const hour = Math.max(1, Math.round(60 / this.#step));
    const keys = {
      ArrowDown: () => this.#move(1),
      ArrowUp: () => this.#move(-1),
      PageDown: () => this.#move(hour),
      PageUp: () => this.#move(-hour),
      Home: () => this.#move(-Infinity),
      End: () => this.#move(Infinity),
      Enter: () => this.#pick(text(this.#active)),
      " ": () => this.#pick(text(this.#active)),
    };
    if (keys[event.key]) {
      event.preventDefault();
      keys[event.key]();
    } else if (event.key === "Tab") {
      this.#popover.hidePopover(); // focusul revine pe buton, apoi Tab merge mai departe
    } else if (/^\d$/.test(event.key)) {
      this.#type(event.key);
    }
  }

  /** Cifrele tastate una după alta („1”, „17”, „173”) sar la prima oră care începe cu ele. */
  #type(digit) {
    const now = Date.now();
    this.#typed = now - this.#typedAt > TYPING_MS ? digit : this.#typed + digit;
    this.#typedAt = now;
    const option = [...this.#list.children].find((li) => li.dataset.value.replace(":", "").startsWith(this.#typed));
    if (option) this.#activate(Number(option.dataset.minutes), { center: true });
  }

  /** Alege ora: o scrie în câmpul nativ și anunță pagina (input, apoi change). */
  #pick(value) {
    const input = this.#input;
    if (input.disabled || minutes(value) === null) return;
    if (this.#popover.matches(":popover-open")) {
      this.#popover.hidePopover();
      this.#toggle.focus();
    }
    if (value === input.value) return;
    input.value = value;
    input.dispatchEvent(new Event("input", { bubbles: true }));
    input.dispatchEvent(new Event("change", { bubbles: true }));
  }

  #render() {
    const value = minutes(this.#input.value);
    this.#value.textContent = value === null ? this.getAttribute("placeholder") ?? "Alege ora" : text(value);
    this.#value.classList.toggle("is-empty", value === null);
    this.#mirror();
  }

  /** Butonul arată ce s-a scris pe câmpul nativ: dezactivat, invalid, corectat. */
  #mirror() {
    const input = this.#input;
    const toggle = this.#toggle;
    for (const name of ["is-invalid", "is-edited"]) toggle.classList.toggle(name, input.classList.contains(name));
    for (const name of ["aria-invalid", "aria-describedby"]) {
      if (input.hasAttribute(name)) toggle.setAttribute(name, input.getAttribute(name));
      else toggle.removeAttribute(name);
    }
    toggle.disabled = input.disabled;
  }

  /** Lista stă sub câmp (sau deasupra, unde e mai mult loc), cel puțin cât el, în ecranul vizibil. */
  #place() {
    const popover = this.#popover;
    if (!popover.matches(":popover-open")) return;
    const viewport = window.visualViewport;
    const width = viewport?.width ?? document.documentElement.clientWidth;
    const height = viewport?.height ?? window.innerHeight;
    const x = viewport?.offsetLeft ?? 0;
    const y = viewport?.offsetTop ?? 0;
    const anchor = this.#toggle.getBoundingClientRect();
    const gap = 6;
    const margin = 8;
    popover.style.minInlineSize = `${Math.round(anchor.width)}px`;
    popover.style.setProperty("--time-field-viewport-height", `${Math.max(0, height - 2 * margin)}px`);
    const { offsetWidth: panelWidth, offsetHeight: panelHeight } = popover;
    const above = anchor.top - y - margin - gap;
    const below = y + height - margin - anchor.bottom - gap;
    const top = panelHeight <= below || below >= above ? anchor.bottom + gap : anchor.top - gap - panelHeight;
    popover.style.top = `${Math.max(y + margin, Math.min(top, y + height - panelHeight - margin))}px`;
    popover.style.left = `${Math.max(x + margin, Math.min(anchor.left, x + width - panelWidth - margin))}px`;
    popover.dataset.positioned = "";
  }

  #stopFollowing() {
    this.#listResize?.disconnect();
    window.removeEventListener("resize", this.#reposition);
    window.removeEventListener("scroll", this.#reposition, { capture: true });
    window.visualViewport?.removeEventListener("resize", this.#reposition);
    window.visualViewport?.removeEventListener("scroll", this.#reposition);
  }
}

if (!customElements.get("time-field")) customElements.define("time-field", TimeField);
