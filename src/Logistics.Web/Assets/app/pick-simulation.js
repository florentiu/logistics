import { FORKLIFT, planRoute } from "../three/warehouse/route.js";
import { createPickSimulation } from "../three/warehouse/pick-sim.js";
import { api } from "./store.js";
import { step } from "./action-modal.js";
import { html } from "./html.js";
import { icon } from "./icon.js";
import { count } from "./format.js";

// Simularea culegerii în Locații 3D (?pick=id): traseul stivuitorului pentru o listă de cules, în
// ordinea listei și în cea mai scurtă, cu distanța, timpul estimat și opririle; stivuitorul merge
// pe el în desen (pornit, oprit, grăbit, urmărit de cameră). Traseul scurt se poate pune pe listă:
// în Culegere, rândurile apar apoi în ordinea lui.

const SPEEDS = [1, 5, 20];
const PLANS = { short: "Traseul scurt", list: "Ordinea listei" };
const PHASES = {
  drive: "merge",
  turn: "se întoarce spre raft",
  lift: "ridică furcile",
  handle: "ia marfa",
  lower: "coboară furcile",
  back: "pleacă mai departe",
};

/** mm:ss */
export function clock(seconds) {
  const s = Math.max(0, Math.round(seconds));
  return `${String(Math.floor(s / 60)).padStart(2, "0")}:${String(s % 60).padStart(2, "0")}`;
}

/** „45 s”, „12 min”, „1 h 05 min” */
export function minutes(seconds) {
  if (seconds < 90) return `${Math.round(seconds)} s`;
  const m = Math.round(seconds / 60);
  return m < 60 ? `${m} min` : `${Math.floor(m / 60)} h ${String(m % 60).padStart(2, "0")} min`;
}

export const meters = (m) => `${Math.round(m).toLocaleString("ro-RO")} m`;

/**
 * Pozițiile tuturor rândurilor listei în ordinea unui plan: rândurile fiecărei opriri (în ordinea
 * lor din listă), apoi cele fără oprire (lipsă, nu sunt pe plan, nu se ajunge la ele), ca înainte.
 */
export function lineOrder(lines, route, plan) {
  const order = plan.order.flatMap((i) => route.stops[i].lines.map((line) => line.index));
  const taken = new Set(order);
  return [...order, ...lines.map((line) => line.index).filter((index) => !taken.has(index))];
}

/** Alegerea unei liste de cules, pentru simulare (în panoul depozitului și în cel al simulării). */
export function pickChooser(picks, selected = null) {
  if (!picks.length) return html`<p class="locations-note">Nicio listă de cules acum: se fac din comenzi, în Culegere.</p>`;
  return html`<div class="pick-sim-choose">
    <label class="visually-hidden" for="pick-sim-choose">Lista de cules</label>
    <select class="form-select form-select-sm" id="pick-sim-choose" data-sim-pick>
      ${selected ? "" : html`<option value="">Alege o listă de cules…</option>`}
      ${picks.map((p) => html`<option value="${p.id}" ${p.id === selected ? "selected" : ""}>${p.order} · ${p.client} · ${count(p.lines, "poziție", "poziții")}</option>`)}
    </select>
  </div>`;
}

/**
 * @param {{ view: object, scene: object, onRender: () => void }} options vederea 3D, JSON-ul scenei
 *        (cu pick) și ce redesenează panoul (după ce traseul e gata)
 */
export function mountPickSimulation({ view, scene, onRender }) {
  const pick = scene.pick;
  let route = null;
  let failed = false;
  let planName = "short";
  let speed = 5;
  let following = false;
  let live = null; // elementele panoului care se schimbă în timp ce merge
  let shown = { at: -1, stop: undefined, playing: null };

  const sim = createPickSimulation(view, { onChange: update });
  sim.setSpeed(speed);

  // traseul se calculează după ce pagina arată „Se calculează” (la hale mari durează puțin)
  const timer = setTimeout(() => {
    try {
      route = planRoute(view.layout, view.slots, pick.lines);
      if (route.stops.length) sim.show(route, route.plans[planName]);
    } catch (error) {
      console.error(error);
      failed = true;
    }
    onRender();
  }, 30);

  const plan = () => route?.plans[planName];
  const stopSteps = () => sim.timeline?.steps.filter((s) => s.kind === "stop") ?? [];

  /** Ce se schimbă cât merge: ceasul, bara, ce face acum, opririle făcute. Cel mult de 10 ori pe secundă. */
  function update({ time, duration, playing, pose }) {
    if (!live) return;
    const stop = pose.stop?.code ?? null;
    const now = performance.now();
    if (now - shown.at < 100 && stop === shown.stop && playing === shown.playing) return;
    shown = { at: now, stop, playing };
    live.bar.style.width = `${duration ? (100 * time) / duration : 0}%`;
    live.clock.textContent = `${clock(time)} / ${clock(duration)}`;
    live.now.textContent = pose.phase === "done"
      ? (time > 0 ? `Gata: ${count(pose.done, "oprire", "opriri")}, înapoi la ${route.start.name.toLowerCase()}.` : "")
      : pose.stop
        ? `Oprirea ${pose.number}: ${pose.stop.code}, ${PHASES[pose.phase]}.`
        : time > 0 ? `Stivuitorul ${PHASES.drive}${pose.done ? `, după ${count(pose.done, "oprire", "opriri")}` : ""}.` : "Gata de plecare.";
    // iconița (pornește / oprește) se schimbă din CSS, după aria-pressed
    live.play.setAttribute("aria-pressed", String(playing));
    live.play.title = playing ? "Oprește" : "Pornește";
    for (const item of live.stops) {
      const n = Number(item.dataset.simStop);
      item.classList.toggle("is-done", n <= pose.done && !(pose.number === n));
      item.classList.toggle("is-current", pose.number === n);
    }
  }

  function figures() {
    const { list, short } = route.plans;
    const current = plan();
    const saved = list.distance - short.distance;
    const savedTime = list.time - short.time;
    const share = list.distance > 0 ? Math.round((100 * saved) / list.distance) : 0;
    const note = saved > 0.5
      ? html`<p class="pick-sim-saving">Traseul scurt are cu <strong>${meters(saved)}</strong> mai puțin (${share}%) și durează cu ~${minutes(savedTime)} mai puțin decât ordinea listei.</p>`
      : html`<p class="pick-sim-saving is-same">${pick.routed ? "Lista e deja în ordinea traseului scurt." : "Ordinea listei e deja cea mai scurtă."}</p>`;
    return html`
      <div class="btn-group btn-group-sm pick-sim-plans" role="group" aria-label="Ordinea opririlor">
        ${Object.entries(PLANS).map(([name, label]) => html`<button type="button" class="btn btn-outline-secondary ${name === planName ? "active" : ""}" aria-pressed="${name === planName}" data-sim="plan" data-plan="${name}">${label}</button>`)}
      </div>
      <dl class="locations-figures">
        <div><dt>Distanță</dt><dd>${meters(current.distance)}</dd></div>
        <div><dt>Timp estimat</dt><dd>${minutes(current.time)}</dd></div>
        <div><dt>Opriri</dt><dd>${route.stops.length}</dd></div>
        <div><dt>${planName === "short" ? "Ordinea listei" : "Traseul scurt"}</dt><dd>${meters(planName === "short" ? list.distance : short.distance)}</dd></div>
      </dl>
      ${note}`;
  }

  function player() {
    return html`
      <div class="pick-sim-player">
        <button type="button" class="btn btn-sm btn-primary locations-icon" data-sim="play" data-sim-ref="play" aria-pressed="false" aria-label="Pornește sau oprește stivuitorul" title="Pornește"><span class="when-off">${icon("player-play")}</span><span class="when-on">${icon("player-pause")}</span></button>
        <button type="button" class="btn btn-sm btn-outline-secondary locations-icon" data-sim="restart" aria-label="De la început" title="De la început">${icon("player-skip-back")}</button>
        <div class="btn-group btn-group-sm" role="group" aria-label="Viteza">
          ${SPEEDS.map((value) => html`<button type="button" class="btn btn-outline-secondary ${value === speed ? "active" : ""}" aria-pressed="${value === speed}" data-sim="speed" data-speed="${value}">×${value}</button>`)}
        </div>
        <button type="button" class="btn btn-sm btn-outline-secondary locations-icon ${following ? "active" : ""}" aria-pressed="${following}" data-sim="follow" aria-label="Camera urmărește stivuitorul" title="Camera urmărește stivuitorul">${icon("current-location")}</button>
      </div>
      <div class="pick-sim-progress">
        <div class="progress" role="presentation"><div class="progress-bar" data-sim-ref="bar"></div></div>
        <span class="mono" data-sim-ref="clock">00:00 / ${clock(sim.duration)}</span>
      </div>
      <p class="pick-sim-now" data-sim-ref="now" role="status">Gata de plecare.</p>`;
  }

  function stops() {
    const steps = stopSteps();
    return html`<ol class="pick-sim-stops" aria-label="Opririle">
      ${steps.map((s) => html`<li data-sim-stop="${s.number}">
        <button type="button" class="pick-sim-stop" data-sim="seek" data-at="${s.start}" title="Sari la oprirea ${s.number}">
          <span class="pick-sim-number">${s.number}</span>
          <span class="pick-sim-what">
            <span class="mono">${s.stop.code}</span>
            ${s.stop.lines.map((line) => html`<span class="pick-sim-line">${line.name} · ${line.quantity} ${line.unit}</span>`)}
          </span>
          <span class="mono pick-sim-eta">${clock(s.start)}</span>
        </button>
      </li>`)}
    </ol>`;
  }

  function skipped() {
    const reasons = { missing: "fără stoc", "off-plan": "nu e pe plan", unreachable: "stivuitorul nu ajunge acolo" };
    if (!route.skipped.length) return "";
    return html`<p class="locations-note text-danger">În afara traseului: ${route.skipped.map(({ line, reason }) => `${line.location ?? line.name} (${reasons[reason]})`).join(", ")}.</p>`;
  }

  function apply() {
    if (pick.status !== "open") return html`<p class="locations-note">Lista e „${pick.statusTitle}”: ordinea ei nu se mai schimbă.</p>`;
    const { list, short } = route.plans;
    if (list.distance - short.distance <= 0.5) return "";
    return html`<button type="button" class="btn btn-sm btn-primary" data-sim="apply">Pune traseul scurt pe listă</button>`;
  }

  return {
    title: `Culegerea ${pick.order}`,
    /** Panoul simulării (în locul celui al depozitului). */
    panel() {
      const head = html`
        ${pickChooser(scene.picks?.length ? scene.picks : [{ id: pick.id, order: pick.order, client: pick.client, lines: pick.lines.length }], pick.id)}
        <p class="locations-note">${pick.client} · ${count(pick.lines.length, "poziție", "poziții")}${pick.routed ? " · în ordinea traseului" : ""}</p>`;
      const close = html`<div class="locations-actions">
        <button type="button" class="btn btn-sm btn-outline-secondary" data-sim="close">Închide simularea</button>
      </div>`;
      if (failed) return html`${head}<p class="locations-note text-danger">Traseul nu s-a putut calcula.</p>${close}`;
      if (!route) return html`${head}<p class="locations-hint">Se calculează traseul…</p>${close}`;
      if (!route.stops.length) return html`${head}<p class="locations-note">Nicio locație de pe plan de cules în lista asta.</p>${skipped()}${close}`;
      return html`
        ${head}
        ${figures()}
        ${player()}
        ${stops()}
        ${skipped()}
        <div class="locations-actions">${apply()}<button type="button" class="btn btn-sm btn-outline-secondary" data-sim="close">Închide simularea</button></div>
        <p class="locations-note">Estimare: stivuitorul merge cu ${String(FORKLIFT.speed).replace(".", ",")} m/s, furcile urcă cu ${String(FORKLIFT.lift).replace(".", ",")} m/s, ${FORKLIFT.handle} s pentru fiecare produs luat și ${FORKLIFT.turn} s pentru întors la fiecare raft. Pleacă de la ${route.start.name.toLowerCase()} și se întoarce acolo.</p>`;
    },
    /** După ce panoul e pe pagină: elementele care se schimbă cât merge. */
    attach(container) {
      const ref = (name) => container.querySelector(`[data-sim-ref="${name}"]`);
      live = route && route.stops.length && ref("bar")
        ? { bar: ref("bar"), clock: ref("clock"), now: ref("now"), play: ref("play"), stops: [...container.querySelectorAll("[data-sim-stop]")] }
        : null;
      shown = { at: -1, stop: undefined, playing: null };
      if (live) sim.seek(sim.time); // starea de acum, în panoul nou
    },
    /** Un buton din panou (data-sim). */
    act(button, { close }) {
      switch (button.dataset.sim) {
        case "play":
          if (sim.playing) sim.pause();
          else sim.play();
          break;
        case "restart":
          sim.restart();
          break;
        case "speed":
          speed = Number(button.dataset.speed);
          sim.setSpeed(speed);
          for (const b of button.parentElement.children) {
            const on = b === button;
            b.classList.toggle("active", on);
            b.setAttribute("aria-pressed", String(on));
          }
          break;
        case "follow":
          following = !following;
          // de sus, peste rafturi: altfel camera ar intra în ele, pe culoarele înguste
          view.follow(following ? sim.forklift : null, { offset: { x: 2.5, y: 11, z: 6.5 } });
          button.classList.toggle("active", following);
          button.setAttribute("aria-pressed", String(following));
          break;
        case "seek":
          sim.seek(Number(button.dataset.at));
          break;
        case "plan":
          if (button.dataset.plan !== planName) {
            planName = button.dataset.plan;
            sim.show(route, plan());
            onRender();
          }
          break;
        case "apply": {
          const { short } = route.plans;
          step(button, api("POST", `api/picks/${pick.id}/route`, { order: lineOrder(pick.lines, route, short), version: pick.version, meters: Math.round(short.distance) }),
            `Lista ${pick.order} e acum în ordinea traseului scurt (${meters(short.distance)}).`);
          break;
        }
        case "close":
          close();
          break;
      }
    },
    dispose() {
      clearTimeout(timer);
      if (following) view.follow(null);
      sim.dispose();
    },
  };
}
