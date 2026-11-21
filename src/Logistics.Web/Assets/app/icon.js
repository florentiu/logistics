import { esc, url } from "./format.js";

/** Pictogramă decorativă din același sprite Tabler ca în paginile Razor. */
export function icon(name) {
  return `<svg class="icon" viewBox="0 0 24 24" aria-hidden="true" focusable="false"><use href="${esc(url("icons/tabler.svg") + "#" + name)}"></use></svg>`;
}
