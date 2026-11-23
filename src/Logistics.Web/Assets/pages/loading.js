import { delegate, refs } from "../app/dom.js";
import { confirmLoad } from "../app/loads.js";

// Încărcare: pagina vine gata de pe server. Aici: ziua planului se aplică singură, iar
// „Confirmă încărcarea” trimite încărcătura și ia pagina din nou.

export function mount(root) {
  const { filters, loadPicker: picker } = refs(root);
  if (picker) {
    const cards = [...root.querySelectorAll("[data-load]")];
    const address = new URL(window.location.href);
    const selected = address.searchParams.get("load");
    if (cards.some((card) => card.dataset.load === selected)) picker.value = selected;

    function selectLoad() {
      for (const card of cards) card.classList.toggle("is-selected", card.dataset.load === picker.value);
    }

    selectLoad();
    root.classList.add("has-load-picker");
    picker.addEventListener("change", () => {
      selectLoad();
      const next = new URL(window.location.href);
      next.searchParams.set("load", picker.value);
      history.replaceState(history.state, "", next);
    });
  }


  filters?.addEventListener("change", (e) => {
    if (e.target.matches('input[type="date"]')) filters.requestSubmit();
  });

  root.addEventListener("click", delegate({
    '[data-load] [data-action="load"]': confirmLoad,
  }));
}
