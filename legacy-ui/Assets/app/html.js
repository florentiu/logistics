// Șabloane HTML care escapează singure:
//
//   setHtml(el, html`<span class="order-id">${order.id}</span> · ${order.client}`);
//
// Orice valoare pusă în html`…` e escapată (& < > " '), deci textul din date (numele unui client,
// o notă, un număr de comandă din ERP) apare ca text, nu ca HTML. Trec neescapate doar alte
// fragmente html`…`, listele lor (items.map(…)) și ce e marcat cu raw(…). null, undefined și
// false nu pun nimic, ca `${cond && html`…`}` să meargă.
//
// Escaparea apără textul și atributele scrise între ghilimele. NU apără: o adresă din date pusă în
// href/src (javascript: trece de escapare; adresele se fac cu url(…)), valori din date în style
// sau în atribute fără ghilimele. Acolo se pun doar valori calculate de aplicație.

const ESCAPES = { "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" };

/** Un fragment de HTML gata escapat; se pune în pagină cu setHtml(el, fragment). */
class Html {
  #text;

  constructor(text) {
    this.#text = text;
  }

  toString() {
    return this.#text;
  }
}

const part = (value) => {
  if (value instanceof Html) return value.toString();
  if (Array.isArray(value)) return value.map(part).join("");
  if (value == null || value === false) return "";
  return String(value).replace(/[&<>"']/g, (c) => ESCAPES[c]);
};

/** Șablonul: html`<p>${text}</p>` (vezi mai sus). */
export function html(strings, ...values) {
  let text = strings[0];
  values.forEach((value, i) => {
    text += part(value) + strings[i + 1];
  });
  return new Html(text);
}

/**
 * HTML de încredere, pus așa cum e: doar HTML deja făcut de aplicație (o bucată din pagina
 * serverului, o iconiță din panou), niciodată text din date.
 */
export const raw = (text) => new Html(String(text));

const checked = (fragment) => {
  if (!(fragment instanceof Html)) throw new TypeError("Se pune în pagină doar html`…`: un text obișnuit n-ar fi escapat.");
  return fragment.toString();
};

/**
 * Pune fragmentul în `el`, în locul a ce era. Primește doar html`…`: un text obișnuit dă eroare.
 * Cu appendHtml, singurele locuri unde aplicația scrie HTML în pagină.
 */
export function setHtml(el, fragment) {
  el.innerHTML = checked(fragment);
}

/** Adaugă fragmentul la sfârșitul lui `el` (ce era rămâne pe loc). */
export function appendHtml(el, fragment) {
  el.insertAdjacentHTML("beforeend", checked(fragment));
}
