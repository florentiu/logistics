// Câmpul de dată al aplicației, pe toate paginile: <date-field> în jurul unui <input type="date">.
//
//   <date-field steps>
//     <input type="date" id="orders-date" name="date" value="2026-11-18" class="form-control form-control-sm">
//   </date-field>
//
// Fără JavaScript rămâne câmpul nativ. Cu el, câmpul nativ se ascunde, dar rămâne în formular cu
// numele și valoarea lui (yyyy-MM-dd, ce primește serverul). În locul lui apare un buton cu ziua
// scrisă pe românește („Azi, 23.11.2026”, „Mi, 18.11.2026”), care deschide calendarul (cally:
// tastatura și cititoarele de ecran merg, lunile și zilele vin în română din Intl). Cu `steps`,
// săgețile de lângă buton trec la ziua de dinainte sau de după.
//
// Ziua aleasă se scrie în câmpul nativ, care anunță `input` și `change`: paginile ascultă câmpul
// nativ ca până acum (filtrele se trimit singure la `change`). Codul paginii poate scrie
// `input.value`, `disabled`, clasele is-invalid / is-edited, aria-invalid și `focus()` pe câmpul
// nativ: butonul le urmează. Id-ul câmpului trece pe buton, ca <label for> să rămână legat.

import "cally";
import { html, setHtml } from "./html.js";
import { icon } from "./icon.js";

const DAY_MS = 86_400_000;
const WEEKDAYS = ["Du", "Lu", "Ma", "Mi", "Jo", "Vi", "Sâ"];
const NEAR = new Map([[-1, "Ieri"], [0, "Azi"], [1, "Mâine"]]);
const MIRRORED = ["class", "disabled", "aria-invalid", "aria-describedby"];
const nativeValue = Object.getOwnPropertyDescriptor(HTMLInputElement.prototype, "value");
// cally dă zilele ca Date la miezul nopții UTC
const MONTH = new Intl.DateTimeFormat("ro-RO", { month: "long", year: "numeric", timeZone: "UTC" });

let count = 0;

const pad = (n) => String(n).padStart(2, "0");
const iso = (date) => `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`;

/** Ziua din „yyyy-MM-dd” (ora locală, la miezul nopții), sau null. */
function parse(value) {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value ?? "");
  return match ? new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3])) : null;
}

const today = () => iso(new Date());

function addDays(value, days) {
  const date = parse(value) ?? parse(today());
  date.setDate(date.getDate() + days);
  return iso(date);
}

/** „Azi, 23.11.2026”, „Mi, 18.11.2026”; null pentru un câmp gol. */
export function dayLabel(value) {
  const date = parse(value);
  if (!date) return null;
  const distance = Math.round((date - parse(today())) / DAY_MS);
  return `${NEAR.get(distance) ?? WEEKDAYS[date.getDay()]}, ${pad(date.getDate())}.${pad(date.getMonth() + 1)}.${date.getFullYear()}`;
}

class DateField extends HTMLElement {
  #input;
  #toggle;
  #value;
  #steps = [];
  #popover;
  #calendar;
  #observer;
  #reposition = () => this.#place();

  connectedCallback() {
    if (this.#input) return; // mutat în pagină: e gata
    const input = this.querySelector(':scope > input[type="date"]');
    if (!input) return;
    this.#input = input;
    this.#build();
    this.#bind();
    this.#mirror();
    this.#render();
  }

  disconnectedCallback() {
    this.#stopFollowing();
  }

  #build() {
    const input = this.#input;
    const id = input.id || `date-field-${++count}`;
    const n = ++count;
    const label = input.id ? document.querySelector(`label[for="${CSS.escape(input.id)}"]`) : null;
    if (label && !label.id) label.id = `${id}-label`;
    input.removeAttribute("id");
    input.hidden = true;
    input.tabIndex = -1;

    const steps = this.hasAttribute("steps");
    const group = document.createElement("div");
    group.className = "input-group input-group-sm date-field-group";
    setHtml(group, html`
      ${steps ? html`<button type="button" class="btn btn-outline-secondary date-field-step is-previous" data-step="-1" aria-label="Ziua de dinainte">${icon("chevron-right")}</button>` : ""}
      <button type="button" class="${`${input.className} date-field-toggle`}" id="${id}" popovertarget="date-field-${n}-calendar"
        aria-haspopup="dialog" aria-expanded="false" aria-labelledby="${label ? `${label.id} ${id}-value` : `${id}-value`}">
        <span class="date-field-value" id="${id}-value"></span>${icon("calendar-event")}
      </button>
      ${steps ? html`<button type="button" class="btn btn-outline-secondary date-field-step" data-step="1" aria-label="Ziua următoare">${icon("chevron-right")}</button>` : ""}`);

    const popover = document.createElement("div");
    popover.className = "date-field-popover";
    popover.id = `date-field-${n}-calendar`;
    popover.popover = "auto";
    popover.setAttribute("role", "dialog");
    popover.setAttribute("aria-label", label ? `Alege: ${label.textContent.trim().toLowerCase()}` : "Alege ziua");
    setHtml(popover, html`
      <calendar-date class="date-field-calendar" locale="ro-RO" first-day-of-week="1" format-weekday="short">
        <span slot="heading" class="date-field-heading" aria-hidden="true"></span>
        <span slot="previous">${icon("chevron-right")}<span class="visually-hidden">Luna dinainte</span></span>
        <span slot="next">${icon("chevron-right")}<span class="visually-hidden">Luna următoare</span></span>
        <calendar-month></calendar-month>
      </calendar-date>
      <div class="date-field-actions">
        <button type="button" class="btn btn-sm btn-outline-secondary" data-pick="today">Azi</button>
      </div>`);

    this.append(group, popover);
    this.#toggle = group.querySelector(".date-field-toggle");
    this.#value = group.querySelector(".date-field-value");
    this.#steps = [...group.querySelectorAll("[data-step]")];
    this.#popover = popover;
    this.#calendar = popover.querySelector("calendar-date");
    for (const name of ["min", "max"]) {
      if (input.hasAttribute(name)) this.#calendar.setAttribute(name, input.getAttribute(name));
    }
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
    this.#observer.observe(input, { attributes: true, attributeFilter: MIRRORED });

    for (const step of this.#steps) {
      step.addEventListener("click", () => this.#pick(addDays(input.value, Number(step.dataset.step))));
    }
    // titlul calendarului: luna și anul pe un rând („Noiembrie 2026”), și după ce se schimbă luna
    this.#calendar.addEventListener("focusday", (event) => this.#heading(event.detail));
    this.#calendar.addEventListener("change", (event) => {
      event.stopPropagation(); // pagina ascultă câmpul nativ, nu calendarul
      this.#pick(this.#calendar.value, { close: true });
    });
    this.#popover.querySelector('[data-pick="today"]').addEventListener("click", () => this.#pick(today(), { close: true }));
    this.#popover.addEventListener("toggle", (event) => {
      const open = event.newState === "open";
      this.#toggle.setAttribute("aria-expanded", open);
      if (open) {
        this.#calendar.value = input.value;
        this.#calendar.focusedDate = input.value || today();
        this.#heading(new Date(input.value || today()));
        this.#place();
        window.addEventListener("resize", this.#reposition);
        window.addEventListener("scroll", this.#reposition, { capture: true, passive: true });
        requestAnimationFrame(() => this.#calendar.focus());
      } else {
        this.#stopFollowing();
      }
    });
  }

  /** Alege ziua: o scrie în câmpul nativ și anunță pagina (input, apoi change). */
  #pick(value, { close = false } = {}) {
    const input = this.#input;
    if (close && this.#popover.matches(":popover-open")) {
      this.#popover.hidePopover();
      this.#toggle.focus();
    }
    if (!value || value === input.value || !this.#allowed(value)) return;
    input.value = value;
    input.dispatchEvent(new Event("input", { bubbles: true }));
    input.dispatchEvent(new Event("change", { bubbles: true }));
  }

  #heading(date) {
    if (!(date instanceof Date) || Number.isNaN(date.getTime())) return;
    const text = MONTH.format(date);
    this.#popover.querySelector(".date-field-heading").textContent = text[0].toUpperCase() + text.slice(1);
  }

  #allowed(value) {
    const { min, max } = this.#input;
    return (!min || value >= min) && (!max || value <= max);
  }

  #render() {
    const value = this.#input.value;
    const label = dayLabel(value);
    this.#value.textContent = label ?? this.getAttribute("placeholder") ?? "Alege ziua";
    this.#value.classList.toggle("is-empty", !label);
    if (this.#calendar) this.#calendar.value = value;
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
    for (const step of this.#steps) {
      const target = addDays(input.value, Number(step.dataset.step));
      step.disabled = input.disabled || !this.#allowed(target);
    }
  }

  /** Calendarul stă sub câmp (sau deasupra, dacă jos nu e loc), în fereastră. */
  #place() {
    const popover = this.#popover;
    if (!popover.matches(":popover-open")) return;
    const anchor = this.querySelector(".date-field-group").getBoundingClientRect();
    const { offsetWidth: width, offsetHeight: height } = popover;
    const gap = 4;
    const margin = 8;
    const below = anchor.bottom + gap + height <= window.innerHeight - margin || anchor.top - gap - height < margin;
    const top = below ? anchor.bottom + gap : anchor.top - gap - height;
    const left = Math.min(Math.max(margin, anchor.left), window.innerWidth - width - margin);
    popover.style.top = `${Math.max(margin, top)}px`;
    popover.style.left = `${Math.max(margin, left)}px`;
  }

  #stopFollowing() {
    window.removeEventListener("resize", this.#reposition);
    window.removeEventListener("scroll", this.#reposition, { capture: true });
  }
}

if (!customElements.get("date-field")) customElements.define("date-field", DateField);
