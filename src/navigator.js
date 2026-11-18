// Navigarea în aplicație fără reîncărcarea paginii.
//
// La click pe un link intern (sau la un formular GET), cerem pagina de pe server,
// ca la o navigare obișnuită, și înlocuim doar conținutul (#content), titlul,
// meniul și tema. Layout-ul rămâne pe loc, iar datele din store.js (planul)
// rămân încărcate între pagini. Înapoi/Înainte din browser merg normal.
//
// Fiecare pagină are un modul (<div data-module="nume">). mount(el, page) primește
// un obiect `page`: prin el modulul își înregistrează timerele, ascultătorii de pe
// window/document, abonările și ce trebuie oprit (3D, hartă). La plecare, navigatorul
// le oprește pe toate. Orice nu putem naviga așa se deschide normal, cu reîncărcare.

import { url } from "./tms/format.js";

// Modulul paginii: se descarcă doar pe pagina lui (three.js și harta sunt mari)
const MODULES = {
  dashboard: () => import("./pages/dashboard.js"),
  orders: () => import("./pages/orders.js"),
  planning: () => import("./pages/planning.js"),
  settings: () => import("./pages/settings.js"),
  vehicles: () => import("./pages/vehicles.js"),
  trips: () => import("./pages/trips.js"),
  labels: () => import("./pages/labels.js"),
  appearance: () => import("./pages/appearance.js"),
};

// Adrese care nu sunt pagini cu layout: API, foi de print, descărcări, autentificare
const OUTSIDE = /^(api|labels\/(order|trip|parcel)|etransport|company-logo|login|logout)(\/|$)/;

const SHOW_PROGRESS_AFTER_MS = 120;

let pages = [];
let controller = null;
let shown = window.location.href; // adresa paginii afișate acum

/** Ce a pornit o pagină și trebuie oprit când plecăm de pe ea. */
function createPage() {
  const cleanups = [];
  const guards = [];
  let disposed = false;

  return {
    get disposed() {
      return disposed;
    },
    /** Rulează fn la plecare (sau imediat, dacă am plecat deja). Întoarce fn. */
    cleanup(fn) {
      if (disposed) fn();
      else cleanups.push(fn);
      return fn;
    },
    every(ms, fn) {
      if (disposed) return;
      const id = setInterval(fn, ms);
      cleanups.push(() => clearInterval(id));
    },
    on(target, type, fn, options) {
      if (disposed) return;
      target.addEventListener(type, fn, options);
      cleanups.push(() => target.removeEventListener(type, fn, options));
    },
    /** fn() întoarce un mesaj dacă plecarea trebuie confirmată (modificări nesalvate). */
    guard(fn) {
      guards.push(fn);
    },
    blocker() {
      for (const fn of guards) {
        const message = fn();
        if (message) return message;
      }
      return null;
    },
    dispose() {
      disposed = true;
      while (cleanups.length) {
        try {
          cleanups.pop()();
        } catch (error) {
          console.error(error);
        }
      }
    },
  };
}

function mountModules(root) {
  for (const el of root.querySelectorAll("[data-module]")) {
    const load = MODULES[el.dataset.module];
    if (!load) continue;
    const page = createPage();
    pages.push(page);
    load()
      .then((module) => (page.disposed ? null : module.mount(el, page)))
      .catch((error) => console.error(error));
  }
}

function unmountModules() {
  for (const page of pages) page.dispose();
  pages = [];
}

/** Adresa, dacă e o pagină a aplicației pe care o putem deschide fără reîncărcare. */
function inside(href) {
  const target = new URL(href, window.location.href);
  const base = new URL(url("/"), window.location.href);
  if (target.origin !== window.location.origin || !target.pathname.startsWith(base.pathname)) return null;
  if (OUTSIDE.test(target.pathname.slice(base.pathname.length))) return null;
  return target;
}

const sameDocument = (target) =>
  target.pathname === window.location.pathname && target.search === window.location.search && target.hash !== "";

function confirmLeave() {
  const message = pages.map((p) => p.blocker()).find(Boolean);
  return !message || window.confirm(message);
}

function rememberScroll() {
  const content = document.getElementById("content");
  window.history.replaceState({ ...window.history.state, tms: true, scroll: content?.scrollTop ?? 0 }, "");
}

/** Pune în pagină conținutul, titlul, meniul și tema din documentul primit. */
function swap(doc, scroll) {
  const content = document.getElementById("content");
  const next = doc.getElementById("content");

  unmountModules();
  document.title = doc.title;
  content.replaceChildren(...next.childNodes);

  for (const selector of [".header-title", ".sidebar-nav", ".sidebar-brand", "#tms-theme"]) {
    const here = document.querySelector(selector);
    const there = doc.querySelector(selector);
    if (here && there) here.innerHTML = there.innerHTML;
  }
  document.documentElement.dataset.scheme = doc.documentElement.dataset.scheme ?? "light";
  const token = doc.querySelector('meta[name="csrf-token"]')?.content;
  if (token) document.querySelector('meta[name="csrf-token"]')?.setAttribute("content", token);

  // meniul de pe telefon se închide după alegere
  document.getElementById("sidebar")?.classList.remove("open");
  document.getElementById("backdrop")?.classList.remove("show");

  content.scrollTop = scroll;
  content.focus({ preventScroll: true });
  mountModules(content);
}

/**
 * Deschide adresa fără reîncărcare. Dacă răspunsul nu e o pagină cu layout
 * (eroare, login după expirarea sesiunii, fișier), o deschidem normal.
 */
async function navigate(target, { push = true, scroll = 0 } = {}) {
  controller?.abort();
  const current = (controller = new AbortController());
  const progress = setTimeout(() => document.documentElement.classList.add("is-navigating"), SHOW_PROGRESS_AFTER_MS);

  try {
    const response = await fetch(target, { headers: { Accept: "text/html" }, credentials: "same-origin", signal: current.signal });
    const html = (response.headers.get("Content-Type") ?? "").includes("text/html") ? await response.text() : null;
    const doc = html ? new DOMParser().parseFromString(html, "text/html") : null;
    if (!response.ok || !doc?.getElementById("content") || !inside(response.url)) {
      window.location.assign(response.url || target);
      return;
    }
    if (current !== controller) return; // a pornit între timp altă navigare

    if (push) window.history.pushState({ tms: true, scroll: 0 }, "", response.url);
    shown = window.location.href;
    swap(doc, scroll);
  } catch (error) {
    if (error.name !== "AbortError") window.location.assign(target);
  } finally {
    clearTimeout(progress);
    if (current === controller) document.documentElement.classList.remove("is-navigating");
  }
}

function onClick(e) {
  if (e.defaultPrevented || e.button !== 0 || e.metaKey || e.ctrlKey || e.shiftKey || e.altKey) return;
  const link = e.target.closest("a[href]");
  if (!link || (link.target && link.target !== "_self") || link.hasAttribute("download") || "reload" in link.dataset) return;
  const target = inside(link.href);
  if (!target || sameDocument(target)) return;

  e.preventDefault();
  if (!confirmLeave()) return;
  rememberScroll();
  navigate(target.href);
}

function onSubmit(e) {
  const form = e.target;
  if (e.defaultPrevented || form.getAttribute("method")?.toLowerCase() !== "get" || "reload" in form.dataset) return;
  const target = inside(form.action);
  if (!target) return;

  e.preventDefault();
  if (!confirmLeave()) return;
  target.search = new URLSearchParams(new FormData(form, e.submitter)).toString();
  rememberScroll();
  navigate(target.href);
}

function onPopState(e) {
  if (!e.state?.tms) return;
  // Înapoi/Înainte cu modificări nesalvate: dacă rămâi, punem adresa la loc
  if (!confirmLeave()) {
    window.history.pushState({ tms: true, scroll: 0 }, "", shown);
    return;
  }
  navigate(window.location.href, { push: false, scroll: e.state.scroll ?? 0 });
}

export function startNavigator() {
  mountModules(document);
  if (!document.getElementById("content")) return; // pagină fără layout (login)

  window.history.scrollRestoration = "manual";
  window.history.replaceState({ ...window.history.state, tms: true, scroll: 0 }, "");
  document.addEventListener("click", onClick);
  document.addEventListener("submit", onSubmit);
  window.addEventListener("popstate", onPopState);
  // la reîncărcare sau la plecarea din aplicație: aceleași confirmări ca la navigare
  window.addEventListener("beforeunload", (e) => {
    if (pages.some((p) => p.blocker())) e.preventDefault();
  });
}
