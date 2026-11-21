import { api } from "../app/store.js";
import { toast } from "../app/toast.js";
import { visit } from "../navigator.js";

// Încărcare: pagina vine gata de pe server. Aici: ziua planului se aplică singură, iar
// „Confirmă încărcarea” trimite încărcătura și ia pagina din nou.

export function mount(root) {
  const filters = root.querySelector('[data-ref="filters"]');
  filters?.addEventListener("change", (e) => {
    if (e.target.matches('input[type="date"]')) filters.requestSubmit();
  });

  root.addEventListener("click", async (e) => {
    const button = e.target.closest('[data-action="load"]');
    if (!button) return;
    const { load, date, title } = button.closest("[data-load]").dataset;
    button.disabled = true;
    try {
      const { load: done } = await api("POST", "api/loads/load", { date, load });
      const orders = done.orders === 1 ? "o comandă a ieșit" : `${done.orders} comenzi au ieșit`;
      toast(`${title}: încărcată, ${orders} din depozit.`, "success");
      visit(window.location.href);
    } catch (error) {
      toast(error.message, "danger");
      button.disabled = false;
    }
  });
}
