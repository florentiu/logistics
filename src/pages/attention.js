import { rows, subscribe, summary } from "../tms/attention.js";

// „De rezolvat” pe panoul principal (partials/attention.blade.php): aceeași listă ca
// excepțiile din bara de sus, din src/tms/attention.js.

export function mount(root, page) {
  const list = root.querySelector('[data-ref="attention-list"]');
  const head = root.querySelector('[data-ref="attention-summary"]');

  page.cleanup(
    subscribe(({ items, counts }) => {
      list.innerHTML = rows(items);
      head.textContent = summary(counts);
    }),
  );
}
