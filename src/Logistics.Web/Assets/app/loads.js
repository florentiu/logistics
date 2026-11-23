// „Confirmă încărcarea”, din lista Încărcare și din încărcarea 3D a unei mașini.
import { api } from "./store.js";
import { step } from "./action-modal.js";

/**
 * Trimite încărcătura din elementul [data-load] al butonului (ziua planului, cheia, numele) și
 * ia pagina din nou: marfa comenzilor iese din depozit (Views/Loading/_LoadState.cshtml).
 */
export function confirmLoad(button) {
  const { load, date, title } = button.closest("[data-load]").dataset;
  step(button, api("POST", "api/loads/load", { date, load }), ({ load: done }) =>
    `${title}: încărcată, ${done.orders === 1 ? "o comandă a ieșit" : `${done.orders} comenzi au ieșit`} din depozit.`);
}
