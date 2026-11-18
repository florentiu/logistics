import { phasePill } from "../tms/format.js";

// Comenzi: tabelul, filtrele, paginarea și transportul vin gata făcute de pe server.
// Aici doar aplicăm filtrele singure când se schimbă și ținem la zi ceasul etapei.

export function mount(root, page) {
  const schedule = JSON.parse(root.dataset.schedule);
  const phase = root.querySelector('[data-ref="phase"]');
  const filters = root.querySelector('[data-ref="filters"]');

  filters.addEventListener("change", (e) => {
    if (e.target.matches("select, input[type=date]")) filters.requestSubmit();
  });

  const tick = () => {
    phase.innerHTML = phasePill(schedule);
  };
  tick();
  page.every(30_000, tick);
}
