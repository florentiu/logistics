import { api } from "../app/store.js";
import { count, url } from "../app/format.js";
import { delegate, refs } from "../app/dom.js";
import { actionModal, reload, step } from "../app/action-modal.js";
import { html } from "../app/html.js";
import { toast } from "../app/toast.js";
import { visit } from "../navigator.js";

// Containere: listele și drumul vin gata de pe server. Aici: un cod nou se urmărește (și deschide
// pagina lui), un container se întreabă din nou sau se oprește, sursele se salvează, iar harta se
// desenează (Leaflet se încarcă doar pe pagina ei).

export function mount(root, page) {
  const els = refs(root);
  if (els.addForm) adding(els.addForm);
  if (root.dataset.container) actions(root, page, els.modal);
  if (els.sourcesForm) sources(els.sourcesForm);
  if (els.map) showMap(els, page);
}

/** Harta: modulul ei și datele, apoi desenul; la plecarea de pe pagină, harta se închide. */
async function showMap(els, page) {
  let loaded;
  try {
    loaded = await Promise.all([import("../app/containers-map.js"), api("GET", "api/containers/map")]);
  } catch (error) {
    els.mapSummary.textContent = `Harta nu s-a încărcat: ${error.message}`;
    return;
  }
  if (page.disposed) return;
  const [{ createContainersMap }, collection] = loaded;
  const map = createContainersMap(els.map);
  page.cleanup(map.destroy);
  const shown = map.draw(collection);
  els.mapSummary.textContent = shown === 0
    ? "Niciun container pe drum cu locul știut încă."
    : `${count(shown, "container", "containere")} pe hartă`;
}

/** Codul scris: îl urmărește, apoi pagina lui (sursele au fost deja întrebate). */
function adding(form) {
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const button = form.querySelector('[type="submit"]');
    const number = new FormData(form).get("number");
    button.disabled = true;
    try {
      const { container } = await api("POST", "api/containers", { number });
      toast(`${container.number}: urmărit.`, "success");
      visit(url(`containers/${container.number}`));
    } catch (error) {
      toast(error.message, "danger");
      button.disabled = false;
    }
  });
}

/** Pe pagina unui container: întreabă acum, oprește urmărirea, urmărește din nou. */
function actions(root, page, modalEl) {
  const number = root.dataset.container;
  const modal = actionModal(modalEl, page);
  root.addEventListener("click", delegate({
    '[data-action="refresh"]': (button) =>
      step(button, api("POST", `api/containers/${number}/refresh`), `${number}: întrebat acum.`, { busy: "Se întreabă…" }),
    '[data-action="track"]': (button) =>
      step(button, api("POST", "api/containers", { number }), `${number}: urmărit din nou.`, { busy: "Se întreabă…" }),
    '[data-action="stop"]': (button) => modal.open({
      title: `Oprești urmărirea lui ${number}?`,
      body: html`<p class="mb-0">Containerul rămâne în listă, cu ce se știe acum, dar sursa nu mai e întrebată. Îl poți urmări din nou oricând.</p>`,
      submit: "Oprește urmărirea",
      from: button,
      onSubmit: () => modal.send(api("DELETE", `api/containers/${number}`), `${number}: nu se mai urmărește.`),
    }),
  }));
}

/** Sursele bifate, în ordinea scrisă, cu limita lor; cheile doar cele scrise acum. */
function sources(form) {
  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    const button = form.querySelector('[type="submit"]');
    const rows = [...form.querySelectorAll("[data-source]")].map((row) => {
      const field = (name) => row.querySelector(`[name="${name}"]`);
      const limit = field("monthlyLimit").value.trim();
      return {
        source: row.dataset.source,
        used: field("used").checked,
        position: Number(field("position").value || 0),
        monthlyLimit: limit === "" ? null : Number(limit),
        key: field("key")?.value.trim() ?? "",
      };
    });
    const chosen = rows.filter((row) => row.used).sort((a, b) => a.position - b.position);
    const keys = Object.fromEntries(rows.filter((row) => row.key).map((row) => [row.source, row.key]));
    button.disabled = true;
    try {
      await api("PUT", "api/containers/sources", {
        sources: chosen.map(({ source, monthlyLimit }) => ({ source, monthlyLimit })),
        keys,
      });
      toast("Sursele s-au salvat.", "success");
      reload();
    } catch (error) {
      toast(error.message, "danger");
      button.disabled = false;
    }
  });
}
