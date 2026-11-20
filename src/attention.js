// Excepțiile din bara de sus (partials/shell.blade.php): triunghiul cu numărul celor
// critice și al celor de azi, și lista lor într-un meniu. Lista o dă src/tms/attention.js;
// se cere din nou la fiecare deschidere a meniului și la fiecare pagină nouă. Bara vine
// de la server la fiecare pagină, de aceea elementele se caută din nou la fiecare randare.

import { getAttention, refresh, rows, subscribe, summary } from "./tms/attention.js";

function render({ items, counts }) {
  const box = document.querySelector("[data-attention]");
  if (!box) return;
  const urgent = counts.critical + counts.warning;

  const badge = box.querySelector('[data-ref="attention-count"]');
  badge.hidden = urgent === 0;
  badge.textContent = String(urgent);
  badge.classList.toggle("is-critical", counts.critical > 0);

  const critical = counts.critical ? `, dintre care ${counts.critical} ${counts.critical === 1 ? "critic" : "critice"}` : "";
  box.querySelector(".shell-attention").setAttribute("aria-label", urgent ? `De rezolvat: ${urgent}${critical}` : "De rezolvat: nimic urgent");
  box.querySelector('[data-ref="attention-summary"]').textContent = summary(counts);
  box.querySelector('[data-ref="attention-list"]').innerHTML = rows(items, "dropdown-item");
}

export function initAttention() {
  if (!document.querySelector("[data-attention]")) return;
  subscribe(render);
  document.addEventListener("tms:navigated", () => {
    const state = getAttention();
    if (state) render(state); // bara nouă primește pe loc lista de acum
    refresh();
  });
  document.addEventListener("show.bs.dropdown", (e) => {
    if (e.target.closest("[data-attention]")) refresh();
  });
}
