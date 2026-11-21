// Formatare, etichete și mici bucăți de HTML folosite pe toate paginile.

// Un token de design al temei (--tms-*, din styles/_tokens.scss), citit din CSS
export function token(name, fallback = "") {
  return getComputedStyle(document.documentElement).getPropertyValue(`--tms-${name}`).trim() || fallback;
}

// Coloanele planului: neplanificat, flota, apoi transportatorii firmei (din Setări; vin
// odată cu planul, prin setCarriers). Culoarea e a temei (--tms-flota, --tms-carrier-1 …);
// clasa lane-* o pune pe elemente (method-dot, method-badge, coloanele din Planificare).
const lane = (id, label, one, colorToken, carrier = false) => ({
  id,
  label,
  one,
  carrier,
  cls: `lane-${colorToken}`,
  get color() {
    return token(colorToken, "#5a5952");
  },
});

export const METHODS = {};

/** Transportatorii firmei ({ id, name, color }), în ordinea din Setări. */
export function setCarriers(carriers = []) {
  for (const key of Object.keys(METHODS)) delete METHODS[key];
  METHODS.neplanificat = lane("neplanificat", "Neplanificate", "Neplanificat", "neplanificat");
  METHODS.flota = lane("flota", "Flota proprie", "Mașina proprie", "flota");
  for (const c of carriers) METHODS[c.id] = lane(c.id, c.name, c.name, `carrier-${c.color}`, true);
}
setCarriers();

/** Cheile transportatorilor, în ordinea din Setări. */
export const carrierIds = () => Object.values(METHODS).filter((m) => m.carrier).map((m) => m.id);

/** O coloană; una necunoscută (de exemplu un transportator șters) se arată după cheie. */
export const methodOf = (key) => METHODS[key] ?? lane(key, key, key, "neplanificat");

// Culoarea unei opriri / curse (1, 2, 3 ...): --tms-stop-1 … --tms-stop-10, apoi se reiau
export const STOP_COUNT = 10;
export const stopColor = (n) => token(`stop-${((Math.max(1, n) - 1) % STOP_COUNT) + 1}`, "#5a5952");

export const num = (n, digits = 0) =>
  new Intl.NumberFormat("ro-RO", { minimumFractionDigits: digits, maximumFractionDigits: digits }).format(n);
export const kg = (n) => `${num(n)} kg`;
export const m3 = (n) => `${num(n, 1)} m³`;
export const lei = (n) => `${num(n)} lei`;
export const km = (n) => `${num(n)} km`;

// „1 colet”, „5 colete”, „20 de colete”
export function count(n, one, many) {
  const de = n >= 20 && (n % 100 === 0 || n % 100 >= 20) ? "de " : "";
  return `${num(n)} ${n === 1 ? one : de + many}`;
}

export const esc = (s) =>
  String(s).replace(/[&<>"']/g, (c) => ({ "&": "&amp;", "<": "&lt;", ">": "&gt;", '"': "&quot;", "'": "&#39;" })[c]);

export const hhmm = (minutes) =>
  `${String(Math.floor(minutes / 60)).padStart(2, "0")}:${String(minutes % 60).padStart(2, "0")}`;

export const toMinutes = (time) => {
  const [h, m] = time.split(":").map(Number);
  return h * 60 + m;
};

const nowMinutes = (now = new Date()) => now.getHours() * 60 + now.getMinutes();

const duration = (minutes) => {
  const h = Math.floor(minutes / 60);
  const m = minutes % 60;
  return h ? `${h} h ${m} min` : `${m} min`;
};

/**
 * Etapa zilei:
 *  - "comenzi"     până la ora limită (16:00) se primesc comenzi
 *  - "planificare" între ora limită și sfârșitul planificării (19:00)
 *  - "incheiat"    după sfârșitul planificării
 */
export function dayPhase(settings, now = new Date()) {
  const t = nowMinutes(now);
  const cutoff = toMinutes(settings.cutoff);
  const end = toMinutes(settings.planningEnd);

  if (t < cutoff) {
    return { id: "comenzi", title: "Se primesc comenzi", left: duration(cutoff - t), until: settings.cutoff, urgent: false };
  }
  if (t < end) {
    return { id: "planificare", title: "Planificare", left: duration(end - t), until: settings.planningEnd, urgent: end - t <= 30 };
  }
  return { id: "incheiat", title: "Planificarea s-a încheiat", left: null, until: settings.planningEnd, urgent: false };
}


// Bară de progres Bootstrap: galbenă de la 90%, roșie peste 100%
export const tone = (ratio) => (ratio > 1 ? "bg-danger" : ratio >= 0.9 ? "bg-warning" : "");

export function progress(ratio, label = "") {
  const pct = Math.max(0, Math.min(100, ratio * 100));
  return `<div class="progress" role="progressbar" aria-label="${esc(label)}" aria-valuenow="${Math.round(pct)}" aria-valuemin="0" aria-valuemax="100"><div class="progress-bar ${tone(ratio)}" style="width:${pct}%"></div></div>`;
}

export const methodDot = (method) => `<span class="method-dot ${methodOf(method).cls}"></span>`;

export const methodBadge = (method) =>
  `<span class="badge method-badge ${methodOf(method).cls}">${esc(methodOf(method).one)}</span>`;

// Adresa unei pagini, relativ la baza aplicației (<meta name="base-url">)
export function url(path = "") {
  const base = document.querySelector('meta[name="base-url"]')?.content ?? "/";
  return base.replace(/\/$/, "") + "/" + path.replace(/^\//, "");
}

/**
 * E pornit modulul pentru firmă? (<meta name="modules">, din layout.) O pagină pune
 * un link sau un buton spre alt modul doar dacă acela e pornit.
 */
export function hasModule(id) {
  return (document.querySelector('meta[name="modules"]')?.content ?? "").split(" ").includes(id);
}

/**
 * fetch către aplicație: trimite tokenul antiforgery (<meta name="request-verification-token">,
 * în antetul RequestVerificationToken) și, dacă sesiunea a expirat (401 sau redirecționare spre
 * login), duce la autentificare.
 */
export async function http(path, options = {}) {
  const token = document.querySelector('meta[name="request-verification-token"]')?.content;
  const response = await fetch(url(path), {
    ...options,
    headers: { ...(token ? { RequestVerificationToken: token } : {}), ...options.headers },
  });
  const toLogin = response.status === 401 || (response.redirected && new URL(response.url).pathname.replace(/\/$/, "").endsWith("/login"));
  if (toLogin) {
    window.location.href = url("login");
    throw new Error("Sesiunea a expirat. Autentifică-te din nou.");
  }
  return response;
}
