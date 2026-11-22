// Bara de status (jos, pe toată lățimea ferestrei, ca în editoare). Ce scrie în ea
// pun modulele pornite pentru firmă: serverul trece numele lor în data-providers,
// iar fiecare e un fișier Assets/status/<nume>.js cu două funcții:
//
//   start(update)  pornește ascultarea datelor lui și cheamă update() când se schimbă
//   items()        elementele de acum: { key, tone, text, title?, href? }
//                  (tone: "", "accent", "success", "warning", "danger"; text poate avea <strong>)
//
// Bara rămâne pe loc la navigarea fără reîncărcare.

import { esc } from "./app/format.js";
import { refs } from "./app/dom.js";

const PROVIDERS = import.meta.glob("./status/*.js");
const TICK_MS = 15_000; // numărătorile („2 h 10 min până la …”) se reîmprospătează singure

function render(el, items) {
  el.innerHTML = items
    .map(({ key, tone, text, title = "", href = "" }) => {
      const cls = `statusbar-item${tone ? ` is-${tone}` : ""}`;
      const body = `<span class="statusbar-dot" aria-hidden="true"></span><span>${text}</span>`;
      const attrs = `class="${cls}" data-item="${key}"${title ? ` title="${esc(title)}"` : ""}`;
      return href ? `<a ${attrs} href="${href}">${body}</a>` : `<span ${attrs}>${body}</span>`;
    })
    .join("");
}

export async function startStatusBar() {
  const bar = document.getElementById("statusbar");
  const el = bar && refs(bar).live;
  if (!el) return;

  const names = (bar.dataset.providers ?? "").split(/\s+/).filter(Boolean);
  const loaded = await Promise.all(names.map((name) => PROVIDERS[`./status/${name}.js`]?.()));
  const providers = loaded.filter(Boolean);

  const update = () => render(el, providers.flatMap((p) => p.items()));
  providers.forEach((p) => p.start(update));
  setInterval(update, TICK_MS);
  update();
}
