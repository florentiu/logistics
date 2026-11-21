import { rows, subscribe, summary } from "../app/attention.js";

// „De rezolvat” pe panoul principal (Views/Shared/_Attention.cshtml): aceeași listă ca
// excepțiile din bara de sus, din app/attention.js.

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
