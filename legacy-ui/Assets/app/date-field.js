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
// nativ: butonul le urmează. Id-ul câmpului trece pe buton, ca <label for> să rămână legat. Ce are
// comun cu <time-field> (câmpul nativ, fereastra lângă câmp) e în Assets/app/picker.js.

import "cally";
import { html, setHtml } from "./html.js";
import { icon } from "./icon.js";
import { adopt, anchored, choose, close, mirror, supported } from "./picker.js";

const DAY_MS = 86_400_000;
const WEEKDAYS = ["Du", "Lu", "Ma", "Mi", "Jo", "Vi", "Sâ"];
const NEAR = new Map([[-1, "Ieri"], [0, "Azi"], [1, "Mâine"]]);
const MONTH = new Intl.DateTimeFormat("ro-RO", { month: "long", year: "numeric", timeZone: "UTC" });
const BUCHAREST_DAY = new Intl.DateTimeFormat("ro-RO", {
  year: "numeric", month: "2-digit", day: "2-digit", timeZone: "Europe/Bucharest",
});

const pad = (n) => String(n).padStart(2, "0");

/** Dată calendaristică la miezul nopții UTC, fără variații la trecerea orei de vară. */
function parse(value) {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value ?? "")) return null;
  const date = new Date(`${value}T00:00:00Z`);
  return date.getUTCFullYear() > 0 && date.toISOString().slice(0, 10) === value ? date : null;
}

function today() {
  const { year, month, day } = Object.fromEntries(BUCHAREST_DAY.formatToParts(new Date()).map(({ type, value }) => [type, value]));
  return `${year}-${month}-${day}`;
}

function addDays(value, days) {
  const date = parse(value) ?? parse(today());
  date.setUTCDate(date.getUTCDate() + days);
  return date.toISOString().slice(0, 10);
}

/** „Azi, 23.11.2026”, „Mi, 18.11.2026”; null pentru un câmp gol. */
export function dayLabel(value) {
  const date = parse(value);
  if (!date) return null;
  const distance = (date - parse(today())) / DAY_MS;
  return `${NEAR.get(distance) ?? WEEKDAYS[date.getUTCDay()]}, ${pad(date.getUTCDate())}.${pad(date.getUTCMonth() + 1)}.${date.getUTCFullYear()}`;
}

class DateField extends HTMLElement {
  #input;
  #group;
  #toggle;
  #value;
  #steps = [];
  #popover;
  #calendar;
  #todayButton;
  #mirror;
  #stop;

  connectedCallback() {
    if (!this.#input) {
      const input = this.querySelector(':scope > input[type="date"]');
      if (!input || !supported()) return;
      this.#input = input;
      this.#build();
      this.#bind();
    }
    this.#mirror.connect();
  }

  disconnectedCallback() {
    this.#mirror?.disconnect();
    this.#stop?.();
  }

  #build() {
    const input = this.#input;
    const { n, id, label } = adopt(input, "date-field");

    const steps = this.hasAttribute("steps");
    const group = document.createElement("div");
    group.className = "input-group input-group-sm date-field-group";
    setHtml(group, html`
      ${steps ? html`<button type="button" class="btn btn-outline-secondary date-field-step is-previous" data-step="-1" aria-label="Ziua de dinainte">${icon("chevron-right")}</button>` : ""}
      <button type="button" class="${`${input.className} date-field-toggle`}" id="${id}" popovertarget="date-field-${n}-calendar"
        aria-controls="date-field-${n}-calendar" aria-haspopup="dialog" aria-expanded="false" aria-labelledby="${label ? `${label.id} ${id}-value` : `${id}-value`}">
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
      <calendar-date class="date-field-calendar" locale="ro-RO" first-day-of-week="1" format-weekday="short" show-outside-days>
        <span slot="heading" class="date-field-heading" aria-hidden="true"></span>
        <span slot="previous">${icon("chevron-right")}<span class="visually-hidden">Luna dinainte</span></span>
        <span slot="next">${icon("chevron-right")}<span class="visually-hidden">Luna următoare</span></span>
        <calendar-month></calendar-month>
      </calendar-date>
      <div class="date-field-actions">
        <button type="button" class="btn btn-sm btn-outline-secondary" data-pick="today">Azi</button>
      </div>`);

    this.append(group, popover);
    this.#group = group;
    this.#toggle = group.querySelector(".date-field-toggle");
    this.#value = group.querySelector(".date-field-value");
    this.#steps = [...group.querySelectorAll("[data-step]")];
    this.#popover = popover;
    this.#calendar = popover.querySelector("calendar-date");
    this.#todayButton = popover.querySelector('[data-pick="today"]');
  }

  #bind() {
    const input = this.#input;
    // codul paginii scrie câmpul nativ (input.value = …, input.focus(), min, max): butonul urmează
    this.#mirror = mirror(input, this.#toggle, () => this.#render(), ["min", "max"]);

    for (const step of this.#steps) {
      step.addEventListener("click", () => this.#pick(addDays(input.value, Number(step.dataset.step))));
    }
    // titlul calendarului: luna și anul pe un rând („Noiembrie 2026”), și după ce se schimbă luna
    this.#calendar.addEventListener("focusday", (event) => this.#heading(event.detail));
    this.#calendar.addEventListener("change", (event) => {
      event.stopPropagation(); // pagina ascultă câmpul nativ, nu calendarul
      this.#pick(this.#calendar.value, { close: true });
    });
    this.#todayButton.addEventListener("click", () => this.#pick(today(), { close: true }));
    this.#popover.addEventListener("beforetoggle", (event) => {
      if (event.newState !== "open") return;
      const current = today();
      const { value, min, max } = input;
      let focused = value || current;
      if (min && focused < min) focused = min;
      if (max && focused > max) focused = max;
      this.#calendar.today = current;
      this.#calendar.value = value;
      this.#calendar.focusedDate = focused;
      this.#todayButton.disabled = !this.#allowed(current);
      this.#heading(parse(focused));
    });
    this.#stop = anchored(this.#popover, this.#group, this.#toggle, {
      focus: () => this.#calendar.focus({ preventScroll: true }),
    });
  }

  /** Alege ziua: o scrie în câmpul nativ și anunță pagina (input, apoi change). */
  #pick(value, { close: done = false } = {}) {
    const input = this.#input;
    if (input.disabled || !this.#allowed(value)) return;
    if (done) close(this.#popover, this.#toggle);
    choose(input, value);
  }

  #heading(date) {
    if (!(date instanceof Date) || Number.isNaN(date.getTime())) return;
    const text = MONTH.format(date);
    this.#popover.querySelector(".date-field-heading").textContent = text[0].toUpperCase() + text.slice(1);
  }

  #allowed(value) {
    const { min, max } = this.#input;
    return Boolean(parse(value)) && (!min || value >= min) && (!max || value <= max);
  }

  /** Textul butonului și ce ține de zi: calendarul, „Azi” și săgețile (după min și max). */
  #render() {
    const input = this.#input;
    const label = dayLabel(input.value);
    this.#value.textContent = label ?? this.getAttribute("placeholder") ?? "Alege ziua";
    this.#value.classList.toggle("is-empty", !label);
    this.#calendar.value = input.value;
    this.#calendar.min = input.min;
    this.#calendar.max = input.max;
    this.#todayButton.disabled = input.disabled || !this.#allowed(today());
    for (const step of this.#steps) {
      const target = addDays(input.value, Number(step.dataset.step));
      step.disabled = input.disabled || !this.#allowed(target);
    }
  }
}

if (!customElements.get("date-field")) customElements.define("date-field", DateField);
