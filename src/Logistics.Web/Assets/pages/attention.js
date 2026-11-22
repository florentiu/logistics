import { getAttention, refresh, rows, subscribe, summary } from "../app/attention.js";
import { refs } from "../app/dom.js";
import { html, setHtml } from "../app/html.js";

// „De rezolvat” pe panoul principal (Views/Shared/_Attention.cshtml): aceeași listă ca
// excepțiile din bara de sus, din app/attention.js.

export async function mount(root, page) {
  const els = refs(root);
  const list = els.attentionList;

  page.cleanup(
    subscribe(({ items, counts }) => {
      setHtml(list, rows(items));
      list.removeAttribute("aria-busy");
      els.attentionSummary.textContent = summary(counts);
    }),
  );

  if (getAttention()) return;
  await refresh();
  if (page.disposed || getAttention()) return;

  setHtml(list, html`<p class="attention-empty" role="status">Lista nu s-a putut încărca.</p>`);
  list.removeAttribute("aria-busy");
}
