// Bara de sus (Views/Shared/_Shell.cshtml): panoul cu toate paginile, căutarea și
// scurtăturile de tastatură. Bara vine de la server la fiecare pagină (navigatorul o
// înlocuiește), de aceea ascultăm pe document, nu pe butoane.
//
//   Ctrl K / ⌘ K, /   căutarea (Assets/palette.js)
//   G apoi o literă   pagina cu scurtătura aceea (data-key pe linkurile din panou)
//   Esc               închide panoul

import { visit } from "./navigator.js";
import { refs } from "./app/dom.js";

const SEQUENCE_MS = 1200; // cât așteptăm litera de după G

const panel = () => document.getElementById("switcher");
const isOpen = () => panel()?.hidden === false;
const isApple = () => /Mac|iPhone|iPad/.test(navigator.userAgentData?.platform ?? navigator.platform ?? "");

function setPanel(open, { focus = false } = {}) {
  const el = panel();
  if (!el) return;
  el.hidden = !open;
  for (const toggle of document.querySelectorAll('[data-shell-toggle="switcher"]')) toggle.setAttribute("aria-expanded", String(open));
  if (open && focus) (el.querySelector('[aria-current="page"]') ?? el.querySelector("a"))?.focus();
}

/** Tabul paginii curente, adus în vedere când taburile se derulează (ecrane înguste). */
function revealCurrentTab() {
  document.querySelector('#tabbar .tab[aria-current="page"]')?.scrollIntoView({ block: "nearest", inline: "nearest" });
}

/** Pe Mac, scurtătura căutării se scrie ⌘ K. */
function labelSearchKey() {
  const key = refs(document).paletteKey;
  if (key && isApple()) key.textContent = "⌘ K";
}

const openPalette = () => import("./palette.js").then((m) => m.openPalette());

const typing = (target) => target instanceof Element && target.closest('input, textarea, select, [contenteditable]:not([contenteditable="false"])');

export function initShell() {
  if (!document.getElementById("shell")) return;
  revealCurrentTab();
  labelSearchKey();

  const tabbar = document.getElementById("tabbar");
  if (tabbar) {
    let width = tabbar.clientWidth;
    new ResizeObserver(() => {
      const nextWidth = tabbar.clientWidth;
      if (nextWidth === width) return;
      width = nextWidth;
      revealCurrentTab();
    }).observe(tabbar);
  }

  document.addEventListener("app:navigated", () => {
    revealCurrentTab();
    labelSearchKey();
  });

  document.addEventListener("click", (e) => {
    const toggle = e.target.closest('[data-shell-toggle="switcher"]');
    if (toggle) {
      setPanel(!isOpen(), { focus: e.detail === 0 }); // de la tastatură: focusul intră în panou
      return;
    }
    if (e.target.closest("[data-palette]")) {
      setPanel(false);
      openPalette();
      return;
    }
    // un click în afara panoului îl închide; unul pe un link din el, la fel (pleci spre pagină)
    if (isOpen() && (!e.target.closest("#switcher") || e.target.closest("#switcher a"))) setPanel(false);
  });

  let pending = null; // după G: așteptăm litera
  document.addEventListener("keydown", (e) => {
    if (e.defaultPrevented || e.isComposing) return;
    const modified = e.ctrlKey || e.metaKey || e.altKey;

    if ((e.ctrlKey || e.metaKey) && !e.altKey && !e.shiftKey && e.key.toLowerCase() === "k") {
      e.preventDefault();
      setPanel(false);
      openPalette();
      return;
    }
    if (e.key === "Escape" && isOpen()) {
      setPanel(false);
      document.querySelector('[data-shell-toggle="switcher"]')?.focus();
      return;
    }
    if (modified || typing(e.target) || document.querySelector(".modal.show")) return;

    if (pending) {
      clearTimeout(pending);
      pending = null;
      const key = e.key.toLowerCase();
      const link = /^[a-z]$/.test(key) ? panel()?.querySelector(`a[data-key="${key}"]`) : null;
      if (link) {
        e.preventDefault();
        setPanel(false);
        visit(link.href);
      }
      return;
    }
    if (e.key === "/") {
      e.preventDefault();
      openPalette();
    } else if (e.key.toLowerCase() === "g" && !e.shiftKey) {
      pending = setTimeout(() => (pending = null), SEQUENCE_MS);
    }
  });
}
