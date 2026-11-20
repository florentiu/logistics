// Ce e de rezolvat acum (GET /api/attention): o singură listă pentru toată aplicația,
// citită de excepțiile din bara de sus și de panoul principal. Se reîncarcă la un
// minut (doar cu fereastra vizibilă), la fiecare pagină nouă și când cineva o cere
// (de pildă când se deschid excepțiile).

import { esc, http, url } from "./format.js";

const REFRESH_MS = 60_000;
const listeners = new Set();

let state = null; // { items, counts }
let loading = null;
let timer = null;

export const getAttention = () => state;

/** fn(state) la fiecare listă nouă (și imediat, dacă e deja încărcată). Întoarce dezabonarea. */
export function subscribe(fn) {
  listeners.add(fn);
  if (state) fn(state);
  start();
  return () => listeners.delete(fn);
}

export function refresh() {
  loading ??= http("api/attention", { headers: { Accept: "application/json" } })
    .then((response) => (response.ok ? response.json() : Promise.reject(new Error(`api/attention: ${response.status}`))))
    .then((data) => {
      state = data;
      listeners.forEach((fn) => fn(state));
    })
    .catch((error) => console.error(error))
    .finally(() => (loading = null));
  return loading;
}

function start() {
  if (timer) return;
  refresh();
  timer = setInterval(() => document.visibilityState === "visible" && refresh(), REFRESH_MS);
}

/** „1 critic · 2 de azi”, pentru capul listei. */
export function summary(counts) {
  const parts = [];
  if (counts.critical) parts.push(`${counts.critical} ${counts.critical === 1 ? "critic" : "critice"}`);
  if (counts.warning) parts.push(`${counts.warning} de azi`);
  if (counts.info) parts.push(`${counts.info} de urmărit`);
  return parts.join(" · ");
}

/** Rândurile listei (linkuri spre pagina unde se rezolvă fiecare); cls = clasa fiecărui rând. */
export function rows(items, cls = "") {
  if (!items.length) return '<p class="attention-empty is-clear">Nimic de rezolvat acum.</p>';
  return items
    .map(
      (item) => `
      <a class="attention-item is-${item.severity} ${cls}" href="${esc(url(item.url))}">
        <span class="attention-severity">${esc(item.severityTitle)}</span>
        <span class="attention-text"><strong>${esc(item.title)}</strong><span>${esc(item.detail)}</span></span>
      </a>`,
    )
    .join("");
}
