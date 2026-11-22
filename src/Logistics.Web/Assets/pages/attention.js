import { rows, subscribe, summary } from "../app/attention.js";
import { refs } from "../app/dom.js";
import { setHtml } from "../app/html.js";

// „De rezolvat” pe panoul principal (Views/Shared/_Attention.cshtml): aceeași listă ca
// excepțiile din bara de sus, din app/attention.js.

export function mount(root, page) {
  const els = refs(root);

  page.cleanup(
    subscribe(({ items, counts }) => {
      setHtml(els.attentionList, rows(items));
      els.attentionSummary.textContent = summary(counts);
    }),
  );
}
