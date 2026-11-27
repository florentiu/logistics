// Planul vine de pe server (GET /api/plan): comenzile, propunerea, mutările,
// mașinile, traseele și confirmarea. Acțiunile trimit modificarea la server și
// primesc înapoi planul recalculat.
import { http, setCarriers, url } from "./format.js";
import { toast } from "./toast.js";

const REFRESH_MS = 30_000; // comenzi noi / mutări din alt tab apar singure
const listeners = new Set();

let plan = null;
let signature = "";

export const getPlan = () => plan;

export function subscribe(fn) {
  listeners.add(fn);
  return () => listeners.delete(fn);
}

function apply(data) {
  const next = JSON.stringify(data);
  if (next !== signature) {
    signature = next;
    plan = data;
    setCarriers(data.settings?.carriers ?? []); // coloanele planului: transportatorii firmei
    listeners.forEach((fn) => fn(plan));
  }
  return plan;
}

/**
 * Cerere JSON către API. La eroare aruncă Error cu mesajul de la server (`detail` din
 * ProblemDetails), codul (status), răspunsul (data) și erorile pe câmpuri (fields: câmp → mesaj).
 */
export async function api(method, path, body) {
  const response = await http(path, {
    method,
    headers: { Accept: "application/json", ...(body ? { "Content-Type": "application/json" } : {}) },
    body: body ? JSON.stringify(body) : undefined,
  });
  const data = await response.json().catch(() => ({}));
  if (!response.ok) throw problem(response.status, data);
  return data;
}

/** Eroarea unui răspuns ProblemDetails (RFC 9457), cu mesajul pentru om. */
export function problem(status, data) {
  // erorile pe câmp; cele ale citirii JSON-ului vin cu calea lui („$.carriers[0].perParcel”)
  const fields = Object.fromEntries(Object.entries(data.errors ?? {}).map(([field, messages]) => [field.replace(/^\$\.?/, ""), [].concat(messages)[0]]));
  const message = typeof data.detail === "string" ? data.detail
    : Object.keys(fields).length ? "Verifică valorile trimise: unele nu au forma așteptată."
    : status === 400 ? "Pagina a expirat. Reîncarcă pagina și încearcă din nou."
    : status === 403 ? "Nu ai drepturi pentru asta."
    : `Eroare de la server (${status}).`;
  const error = new Error(message);
  error.status = status;
  error.data = data;
  error.fields = fields;
  return error;
}

// Legătura cu serverul: ok = ultima citire a planului a reușit; at = ultima citire reușită
let sync = { ok: null, at: null };
const syncListeners = new Set();

export const getSync = () => sync;

export function subscribeSync(fn) {
  syncListeners.add(fn);
  return () => syncListeners.delete(fn);
}

function setSync(ok) {
  sync = { ok, at: ok ? new Date() : sync.at };
  syncListeners.forEach((fn) => fn(sync));
}

let failed = false;

export async function refresh() {
  try {
    apply(await api("GET", "api/plan"));
    failed = false;
    setSync(true);
  } catch (error) {
    if (!failed) toast("Nu am putut încărca planul de pe server.", "danger");
    failed = true;
    setSync(false);
    console.error(error);
  }
}

// Paginile așteaptă `ready` înainte de prima afișare
export const ready = refresh();

setInterval(() => {
  if (document.visibilityState === "visible") refresh();
}, REFRESH_MS);

// Pagină întoarsă cu Back/Forward din memoria browserului: recitim planul
window.addEventListener("pageshow", (e) => {
  if (e.persisted) refresh();
});

/**
 * Planul confirmat al altei zile decât azi (Curse și Planificare cu ?date=), doar de citit; null
 * dacă ziua nu e confirmată. Nu intră în planul paginilor: bara de status și restul rămân pe azi.
 */
export async function confirmedPlan(day) {
  try {
    const data = await api("GET", `api/plan?date=${encodeURIComponent(day)}`);
    setCarriers(data.settings?.carriers ?? []);
    return data;
  } catch (error) {
    if (error.status === 404) return null;
    throw error;
  }
}

// ---------- Acțiuni ----------

export const moveOrders = async (orders, target) => apply(await api("POST", "api/plan/moves", { orders, target }));
export const moveOrder = (orderId, target) => moveOrders([orderId], target);
export const clearMoves = async () => apply(await api("DELETE", "api/plan/moves"));
export const confirmPlan = async () => apply(await api("POST", "api/plan/confirm"));
