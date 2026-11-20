import { esc, http, STOP_COUNT } from "../tms/format.js";
import { toast } from "../tms/toast.js";

// Aspect: tema, accentul, colțurile, fontul și bara de sus (GET/PUT/DELETE /api/appearance).
// Orice schimbare se vede pe loc în toată pagina (variabilele --tms-* pe <html>);
// se păstrează doar după „Salvează aspectul”.

async function request(method, path, body) {
  const response = await http(path, {
    method,
    headers: { Accept: "application/json", ...(body ? { "Content-Type": "application/json" } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });
  const data = await response.json().catch(() => ({}));
  if (!response.ok) throw new Error(typeof data.error === "string" ? data.error : `Eroare de la server (${response.status}).`);
  return data;
}

function applyTokens(tokens, scheme) {
  const root = document.documentElement;
  for (const [name, value] of Object.entries(tokens)) root.style.setProperty(`--tms-${name}`, value);
  if (scheme) root.dataset.scheme = scheme;
}

const radio = (name, value, label, checked) => `
  <input type="radio" class="btn-check" name="${name}" id="a-${name}-${value}" value="${value}"${checked ? " checked" : ""}>
  <label class="btn btn-outline-secondary btn-sm" for="a-${name}-${value}">${esc(label)}</label>`;

export async function mount(form, page) {
  const els = {
    themes: form.querySelector('[data-ref="themes"]'),
    fields: form.querySelector('[data-ref="fields"]'),
    status: form.querySelector('[data-ref="status"]'),
    stops: form.querySelector('[data-ref="stops"]'),
  };
  let data;
  let saved;
  let timer;

  els.stops.innerHTML = Array.from({ length: STOP_COUNT }, (_, i) => `<span style="background:var(--tms-stop-${i + 1})">${i + 1}</span>`).join("");

  function render() {
    const a = data.appearance;
    els.themes.innerHTML = data.themes
      .map(
        (t) => `
        <label class="theme-tile">
          <input type="radio" name="theme" value="${t.id}"${t.id === a.theme ? " checked" : ""}>
          <span class="theme-swatch">${t.swatch.map((c) => `<i style="background:${c}"></i>`).join("")}</span>
          <span class="theme-title">${esc(t.title)}${t.scheme === "dark" ? ' <span class="caps">închisă</span>' : ""}</span>
          <span class="theme-note">${esc(t.note)}</span>
        </label>`,
      )
      .join("");

    els.fields.innerHTML = `
      <div class="appearance-field">
        <div class="form-label">Culoarea de accent</div>
        <div class="accent-row">
          <input type="color" class="form-control form-control-color" name="accent" value="${esc(data.tokens.accent)}"${a.accent ? "" : " disabled"}>
          <div class="form-check">
            <input class="form-check-input" type="checkbox" id="a-theme-accent" name="themeAccent"${a.accent ? "" : " checked"}>
            <label class="form-check-label" for="a-theme-accent">Culoarea temei</label>
          </div>
        </div>
        <div class="form-text">Butoanele principale, secțiunea și tabul curent, selecțiile.</div>
      </div>
      <div class="appearance-field">
        <div class="form-label">Colțuri</div>
        <div class="btn-group" role="group">${Object.entries(data.radii).map(([v, l]) => radio("radius", v, l, v === a.radius)).join("")}</div>
      </div>
      <div class="appearance-field">
        <div class="form-label">Font</div>
        <div class="btn-group" role="group">${Object.entries(data.fonts).map(([v, l]) => radio("font", v, l, v === a.font)).join("")}</div>
      </div>
      <div class="appearance-field">
        <div class="form-label">Bara de sus</div>
        <div class="btn-group" role="group">${Object.entries(data.shells).map(([v, l]) => radio("shell", v, l, v === a.shell)).join("")}</div>
        <div class="form-text">Secțiunile, căutarea și contul. Pe temele închise, bara e mereu închisă.</div>
      </div>`;
  }

  const values = () => {
    const get = (name) => form.querySelector(`[name="${name}"]:checked`)?.value;
    const themeAccent = form.querySelector('[name="themeAccent"]').checked;
    return {
      theme: get("theme"),
      accent: themeAccent ? null : form.querySelector('[name="accent"]').value,
      radius: get("radius"),
      font: get("font"),
      shell: get("shell"),
    };
  };

  const dirty = () => JSON.stringify(values()) !== JSON.stringify(saved);

  function markStatus() {
    els.status.textContent = dirty() ? "Nesalvat · se vede doar aici până salvezi" : "";
  }

  async function preview() {
    try {
      const result = await request("POST", "api/appearance/preview", values());
      if (page.disposed) return; // răspuns venit după plecarea de pe pagină: nu mai schimbăm tema
      applyTokens(result.tokens, result.scheme);
      // accentul temei noi, cât timp e bifat „Culoarea temei”
      if (form.querySelector('[name="themeAccent"]').checked) form.querySelector('[name="accent"]').value = result.tokens.accent;
    } catch (error) {
      toast(error.message, "danger");
    }
    markStatus();
  }

  function load(result) {
    if (page.disposed) return;
    data = result;
    saved = { ...data.appearance };
    render();
    applyTokens(data.tokens, data.themes.find((t) => t.id === data.appearance.theme)?.scheme);
    markStatus();
  }

  // la plecare: previzualizarea nesalvată dispare (tema salvată vine cu pagina următoare)
  page.guard(() => (data && dirty() ? "Aspectul nu e salvat. Pleci fără să-l salvezi?" : null));
  page.cleanup(() => {
    clearTimeout(timer);
    const style = document.documentElement.style;
    for (const name of [...style].filter((n) => n.startsWith("--tms-"))) style.removeProperty(name);
  });

  form.addEventListener("change", (e) => {
    if (e.target.name === "themeAccent") form.querySelector('[name="accent"]').disabled = e.target.checked;
    preview();
  });
  form.addEventListener("input", (e) => {
    if (e.target.name !== "accent") return;
    clearTimeout(timer);
    timer = setTimeout(preview, 120);
  });

  form.addEventListener("submit", async (e) => {
    e.preventDefault();
    try {
      load(await request("PUT", "api/appearance", values()));
      toast("Aspectul a fost salvat.");
    } catch (error) {
      toast(error.message, "danger");
    }
  });

  form.querySelector('[data-action="defaults"]').addEventListener("click", async () => {
    if (!window.confirm("Revii la aspectul implicit (tema Standard)?")) return;
    try {
      load(await request("DELETE", "api/appearance"));
      toast("Ai revenit la aspectul implicit.");
    } catch (error) {
      toast(error.message, "danger");
    }
  });

  try {
    load(await request("GET", "api/appearance"));
  } catch (error) {
    toast(error.message, "danger");
  }
}
