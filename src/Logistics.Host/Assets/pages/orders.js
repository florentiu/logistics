import { refs } from "../app/dom.js";

// Comenzi: tabelul, filtrele, paginarea și transportul vin gata făcute de pe server.
// Aici doar aplicăm filtrele singure când se schimbă (etapa zilei e în bara de status).

export function mount(root) {
  const { filters } = refs(root);

  filters.addEventListener("change", (e) => {
    if (e.target.matches("select, input[type=date]")) filters.requestSubmit();
  });
}
