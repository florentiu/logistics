// Căutarea aplicației (Ctrl K, ⌘ K sau /): o fereastră cu un câmp.
//
// Caută în paginile din panoul cu toate paginile (#switcher: doar ale modulelor pornite)
// și, de la două caractere, pe server (GET api/search: comenzile, expedierile, vehiculele
// … după modulele pornite). Săgețile aleg, Enter deschide, Esc închide.
//
// Enter dat înainte să vină răspunsul serverului (un cod scris repede sau citit cu
// scanerul) deschide primul rezultat de îndată ce vine, dacă nu ai ales între timp altul.

import { Modal } from "bootstrap";
import { esc, http, url } from "./tms/format.js";
import { visit } from "./navigator.js";

const MIN_LENGTH = 2; // ca App\Search\Search::MIN_LENGTH
const DEBOUNCE_MS = 150;

let ui = null; // { el, modal, input, results, busy }
let options = []; // rezultatele afișate, în ordine: { title, detail, hint, kbd, icon, code, href }
let selected = 0;
let moved = false; // a ales cineva cu săgețile de la ultima tastare?
let openWhenReady = false; // Enter dat cât timp se caută pe server
let timer = null;
let request = null; // AbortController-ul căutării pe server
let returnFocus = null;

// ca App\Search\Search::normalize: litere mici, fără diacritice, fără spații și cratime
const normalize = (text) =>
  text
    .normalize("NFD")
    .replace(/[̀-ͯ]/g, "")
    .toLowerCase()
    .replace(/[\s-]+/g, "");

/** Paginile din panoul cu toate paginile (le randează serverul, doar pe cele pornite). */
function pages() {
  return [...document.querySelectorAll("#switcher a[data-page]")].map((a) => ({
    title: a.dataset.page,
    detail: a.dataset.section ?? "",
    kbd: a.querySelector(".kbd")?.textContent.trim() ?? "",
    icon: a.querySelector("svg")?.outerHTML ?? "",
    code: false,
    href: a.href,
  }));
}

function matchPages(query) {
  const all = pages();
  if (query === "") return all;
  const needle = normalize(query);
  const found = all.filter((p) => normalize(p.title + p.detail).includes(needle));
  const starts = (p) => normalize(p.title).startsWith(needle);
  return [...found.filter(starts), ...found.filter((p) => !starts(p))];
}

/** Grupurile: paginile, apoi ce a găsit serverul; un grup care începe cu textul căutat trece primul. */
function arrange(query, local, remote = []) {
  const groups = [...(local.length ? [{ title: "Pagini", items: local }] : []), ...remote];
  if (query === "") return groups;
  const needle = normalize(query);
  const starts = (g) => g.items.some((item) => normalize(item.title).startsWith(needle));
  return [...groups.filter(starts), ...groups.filter((g) => !starts(g))];
}

const option = (item, index) => `
  <div class="palette-item" role="option" id="palette-option-${index}" data-index="${index}" aria-selected="false">
    <span aria-hidden="true">${item.icon}</span>
    <span class="palette-title${item.code ? " mono" : ""}">${esc(item.title)}</span>
    <span class="palette-detail">${esc(item.detail)}</span>
    <span class="palette-hint">${item.kbd ? `<kbd class="kbd">${esc(item.kbd)}</kbd>` : esc(item.hint ?? "")}</span>
  </div>`;

function render(groups, message = "") {
  const keep = options[selected]?.href;
  options = groups.flatMap((g) => g.items);
  selected = moved ? Math.max(0, options.findIndex((o) => o.href === keep)) : 0;

  let index = 0;
  const html = groups
    .map((g, n) => {
      const items = g.items.map((item) => option(item, index++)).join("");
      return `<div role="group" aria-labelledby="palette-group-${n}"><div class="palette-group" id="palette-group-${n}">${esc(g.title)}</div>${items}</div>`;
    })
    .join("");
  ui.results.innerHTML = html + (message ? `<div class="palette-empty">${esc(message)}</div>` : "");
  mark();
}

function mark() {
  for (const el of ui.results.querySelectorAll(".palette-item")) el.setAttribute("aria-selected", String(Number(el.dataset.index) === selected));
  const current = options.length ? document.getElementById(`palette-option-${selected}`) : null;
  if (current) {
    ui.input.setAttribute("aria-activedescendant", current.id);
    current.scrollIntoView({ block: "nearest" });
  } else {
    ui.input.removeAttribute("aria-activedescendant");
  }
}

function setBusy(busy) {
  ui.busy.hidden = !busy;
}

function stopSearch() {
  clearTimeout(timer);
  timer = null;
  request?.abort();
  request = null;
  setBusy(false);
}

function onInput() {
  const query = ui.input.value.trim();
  stopSearch();
  moved = false;
  openWhenReady = false;

  const local = matchPages(query);
  if (query.length < MIN_LENGTH) {
    render(arrange(query, local), local.length ? "" : "Scrie cel puțin două caractere.");
    return;
  }
  render(arrange(query, local));
  setBusy(true);
  timer = setTimeout(() => searchServer(query, local), DEBOUNCE_MS);
}

async function searchServer(query, local) {
  timer = null;
  const controller = (request = new AbortController());
  try {
    const response = await http(`api/search?q=${encodeURIComponent(query)}`, { headers: { Accept: "application/json" }, signal: controller.signal });
    if (!response.ok) throw new Error(`Eroare de la server (${response.status}).`);
    const { groups } = await response.json();
    if (controller !== request) return;

    const remote = groups.map((g) => ({ title: g.title, items: g.hits.map((hit) => ({ ...hit, icon: "", code: true, href: url(hit.url) })) }));
    const all = arrange(query, local, remote);
    render(all, all.length ? "" : `Nimic pentru „${query}”.`);
    if (openWhenReady && options.length) choose(moved ? selected : 0);
  } catch (error) {
    if (error.name === "AbortError" || controller !== request) return;
    render(arrange(query, local), "Căutarea în date nu a răspuns. Încearcă din nou.");
  } finally {
    if (controller === request) {
      request = null;
      setBusy(false);
      openWhenReady = false;
    }
  }
}

function move(step) {
  if (!options.length) return;
  selected = (selected + step + options.length) % options.length;
  moved = true;
  mark();
}

function choose(index) {
  const item = options[index];
  if (!item) return;
  returnFocus = null; // pleci spre pagină: focusul îl ia pagina nouă
  ui.modal.hide();
  visit(item.href);
}

function onKeydown(e) {
  if (e.key === "ArrowDown" || e.key === "ArrowUp") {
    e.preventDefault();
    move(e.key === "ArrowDown" ? 1 : -1);
  } else if (e.key === "Enter" && !e.isComposing) {
    e.preventDefault();
    const searching = timer !== null || request !== null;
    if (searching && !moved) openWhenReady = true; // deschidem primul rezultat când vine răspunsul
    else choose(selected);
  }
}

function build() {
  const el = document.createElement("div");
  el.className = "modal palette";
  el.id = "palette";
  el.tabIndex = -1;
  el.setAttribute("aria-label", "Caută");
  el.innerHTML = `
    <div class="modal-dialog palette-dialog">
      <div class="modal-content">
        <div class="palette-field">
          <svg class="icon" viewBox="0 0 24 24" aria-hidden="true"><circle cx="11" cy="11" r="6.5"/><path d="m16 16 4.5 4.5"/></svg>
          <input type="text" class="palette-input" role="combobox" aria-expanded="true" aria-controls="palette-results" aria-autocomplete="list"
            aria-label="Caută o pagină sau un cod" placeholder="Caută o pagină, o comandă, un AWB, un număr auto…" autocomplete="off" spellcheck="false">
          <span class="palette-busy" hidden>Se caută…</span>
        </div>
        <div class="palette-results" id="palette-results" role="listbox" aria-label="Rezultate"></div>
        <div class="palette-foot">
          <span><kbd class="kbd">↑</kbd> <kbd class="kbd">↓</kbd> alegi</span>
          <span><kbd class="kbd">Enter</kbd> deschizi</span>
          <span><kbd class="kbd">Esc</kbd> închizi</span>
          <span><kbd class="kbd">G</kbd> apoi litera: o pagină direct, de oriunde</span>
        </div>
      </div>
    </div>`;
  document.body.append(el);

  const parts = {
    el,
    modal: new Modal(el),
    input: el.querySelector(".palette-input"),
    results: el.querySelector(".palette-results"),
    busy: el.querySelector(".palette-busy"),
  };
  parts.input.addEventListener("input", onInput);
  parts.input.addEventListener("keydown", onKeydown);
  parts.results.addEventListener("mousemove", (e) => {
    const item = e.target.closest(".palette-item");
    if (!item || Number(item.dataset.index) === selected) return;
    selected = Number(item.dataset.index);
    moved = true;
    for (const opt of parts.results.querySelectorAll(".palette-item")) opt.setAttribute("aria-selected", String(opt === item));
    parts.input.setAttribute("aria-activedescendant", item.id);
  });
  parts.results.addEventListener("click", (e) => {
    const item = e.target.closest(".palette-item");
    if (item) choose(Number(item.dataset.index));
  });
  el.addEventListener("shown.bs.modal", () => parts.input.focus());
  el.addEventListener("hidden.bs.modal", () => {
    stopSearch();
    if (returnFocus?.isConnected) returnFocus.focus();
    returnFocus = null;
  });
  // Înapoi/Înainte cu fereastra deschisă: pagina se schimbă, fereastra se închide
  document.addEventListener("tms:navigated", () => parts.modal.hide());
  return parts;
}

export function openPalette() {
  ui ??= build();
  if (ui.el.classList.contains("show")) {
    ui.input.select();
    return;
  }
  returnFocus = document.activeElement;
  ui.input.value = "";
  onInput();
  ui.modal.show();
}
