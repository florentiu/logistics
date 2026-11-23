// Ce pune modulul Planificare în bara de status: etapa zilei, starea planului,
// rutarea (doar când e o problemă) și legătura cu serverul. Datele vin din planul
// din store.js, același pe care îl folosesc paginile.

import { dayPhase, url } from "../app/format.js";
import { html } from "../app/html.js";
import { getPlan, getSync, subscribe, subscribeSync } from "../app/store.js";

const time = (date, seconds = false) =>
  date.toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit", ...(seconds ? { second: "2-digit" } : {}) });

/** Etapa zilei: până când se primesc comenzi, până când se planifică. */
function phase(settings) {
  const p = dayPhase(settings);
  if (p.id === "comenzi") {
    return { key: "phase", tone: "accent", text: html`Se primesc comenzi · <strong>${p.left}</strong> până la ${p.until}`, title: "Comenzile de până la ora limită intră în planul de azi." };
  }
  if (p.id === "planificare") {
    return { key: "phase", tone: p.urgent ? "danger" : "warning", text: html`Planificare · <strong>${p.left}</strong> până la ${p.until}`, title: "Planul de azi trebuie confirmat până la această oră." };
  }
  return { key: "phase", tone: "", text: `Planificarea s-a încheiat la ${p.until}`, title: "" };
}

/** Planul de azi: confirmat sau ce mai e de rezolvat. */
function planState(plan) {
  const href = url("planning");
  if (plan.confirmedAt) {
    return { key: "plan", tone: "success", text: `Plan confirmat la ${time(new Date(plan.confirmedAt))}`, title: "Deschide Planificarea", href };
  }
  const open = plan.totals.neplanificat.count;
  return open > 0
    ? { key: "plan", tone: "danger", text: html`Plan neconfirmat · <strong>${open}</strong> ${open === 1 ? "neplanificată" : "neplanificate"}`, title: "Rezolvă comenzile neplanificate în Planificare", href }
    : { key: "plan", tone: "warning", text: "Plan neconfirmat · gata de confirmat", title: "Confirmă planul în Planificare", href };
}

/** Rutarea apare doar când e o problemă: atunci kilometrii și costurile din plan sunt aproximative. */
function routing(plan) {
  return plan.distances === "estimate"
    ? { key: "routing", tone: "warning", text: "Distanțe aproximative · rutarea nu răspunde", title: "Serverul de rutare nu răspunde. Kilometrii, ocolurile și costurile din plan sunt estimate (linie dreaptă × 1,2), iar pe hartă traseele sunt linii drepte." }
    : null;
}

function connection(sync) {
  if (sync.ok === false) {
    const last = sync.at ? ` Ultima actualizare reușită: ${time(sync.at)}.` : "";
    return { key: "sync", tone: "danger", text: "Fără legătură cu serverul", title: `Planul nu s-a putut citi.${last} Se reîncearcă singur.` };
  }
  return sync.at ? { key: "sync", tone: "", text: `Actualizat la ${time(sync.at, true)}`, title: "Planul se citește din nou la fiecare 30 de secunde." } : null;
}

export function start(update) {
  subscribe(update);
  subscribeSync(update);
}

export function items() {
  const plan = getPlan();
  if (!plan) return [connection(getSync()) ?? { key: "loading", tone: "", text: "Se încarcă planul…" }];
  return [phase(plan.settings), planState(plan), routing(plan), connection(getSync())].filter(Boolean);
}
