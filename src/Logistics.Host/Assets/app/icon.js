import { url } from "./format.js";
import { html } from "./html.js";

/** Pictogramă decorativă din același sprite Tabler ca în paginile Razor. */
export function icon(name) {
  return html`<svg class="icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><use href="${url("icons/tabler.svg") + "#" + name}"></use></svg>`;
}
