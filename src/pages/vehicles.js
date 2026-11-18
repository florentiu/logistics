import { getPlan, ready, subscribe } from "../tms/store.js";
import { packAll } from "../tms/packing.js";
import { createLoadView } from "../three/load-view.js";
import { STOP_COLORS, count, esc, km, m3, num, progress, url } from "../tms/format.js";

// Vehicule: fiecare mașină a flotei, cu comenzile ei, încărcate în 3D.
// Coletele se încarcă invers ordinii de livrare: ultima oprire lângă cabină.

const stopColor = (stop) => STOP_COLORS[(stop - 1) % STOP_COLORS.length];

export async function mount(root) {
  const ref = (name) => root.querySelector(`[data-ref="${name}"]`);
  const els = { vehicles: ref("vehicles"), summary: ref("summary"), stops: ref("stops") };

  let selected = new URLSearchParams(location.search).get("v");
  let highlight = null;
  const view = createLoadView(ref("viewport"));
  let shownVehicle = null;
  let shownLoad = null;

  const mini = (label, ratio) => `
    <div class="mini-meter">
      <div class="mini-meter-label"><span>${label}</span><span>${num(ratio * 100)}%</span></div>
      ${progress(ratio, label)}
    </div>`;

  const meter = (label, used, max, unit, digits = 0) => `
    <div class="meter">
      <div class="meter-label">${label}</div>
      <div class="meter-value"><strong>${num(used, digits)}</strong> / ${num(max, digits)} ${unit}</div>
      ${progress(max ? used / max : 0, label)}
    </div>`;

  function render() {
    const plan = getPlan();
    const state = plan;
    if (!plan.vehicles.some((v) => v.id === selected)) selected = plan.vehicles[0]?.id;
    const vehicle = plan.vehicles.find((v) => v.id === selected);
    if (!vehicle) return;

    // Coletele în ordinea încărcării: ultima oprire întâi, cele grele întâi
    const packages = [...vehicle.orders]
      .reverse()
      .flatMap((o) => [...o.packages].sort((a, b) => b.l * b.w * b.h - a.l * a.w * a.h).map((p) => ({ ...p, id: o.id, stop: o.stop })));
    const { placed, rejected } = packAll(vehicle.cargo, packages);

    els.vehicles.innerHTML = plan.vehicles
      .map(
        (v) => `
          <a class="vehicle-item${v.id === selected ? " active" : ""}" href="${url("vehicule")}?v=${v.id}" data-vehicle="${v.id}">
            <div class="vehicle-item-head">
              <div>
                <span class="vehicle-plate">${esc(v.plate)}</span>
                <span class="vehicle-type">${esc(v.type)} · ${count(v.orders.length, "oprire", "opriri")}</span>
              </div>
              <span class="small text-body-secondary">${km(v.km)}</span>
            </div>
            ${mini("Volum", v.m3 / v.capacityM3)}
          </a>`,
      )
      .join("");

    const { l, w, h } = vehicle.cargo;
    els.summary.innerHTML = `
      <div class="summary-head">
        <div>
          <div class="summary-plate">${esc(vehicle.plate)}</div>
          <div class="summary-meta">${esc(vehicle.type)} · ${num(l / 100, 2)} × ${num(w / 100, 2)} × ${num(h / 100, 2)} m · Șofer: ${esc(vehicle.driver)}</div>
        </div>
        <div class="summary-count"><strong>${vehicle.orders.length}</strong> ${vehicle.orders.length === 1 ? "oprire" : "opriri"}</div>
      </div>
      <div class="summary-meters">
        ${meter("Volum", vehicle.m3, vehicle.capacityM3, "m³", 1)}
        ${meter("Traseu dus-întors", vehicle.km, state.settings.maxRouteKm, "km")}
      </div>
      ${
        rejected.length
          ? `<div class="alert alert-warning small py-2 mb-0">${count(rejected.length, "colet nu încape", "colete nu încap")} fizic în mașină. Mută o comandă pe altă mașină din <a href="${url("planificare")}">Planificare</a>.</div>`
          : ""
      }`;

    els.stops.innerHTML = vehicle.orders.length
      ? vehicle.orders
          .map(
            (o) => `
              <div class="stop-item${highlight === o.id ? " is-highlighted" : ""}" data-highlight="${o.id}">
                <span class="stop-num" style="background:${stopColor(o.stop)}">${o.stop}</span>
                <div class="stop-info">
                  <div class="stop-city">${esc(o.city)} <span class="text-body-secondary fw-normal">· ${o.id}</span></div>
                  <div class="stop-meta">${esc(o.client)} · ${count(o.parcels, "colet", "colete")} · ${m3(o.m3)}</div>
                </div>
              </div>`,
          )
          .join("")
      : '<div class="stops-empty">Mașina nu are comenzi în planul de azi.</div>';

    // logo-ul și numele firmei (din Setări) pe dubă
    const company = state.settings.company;
    const branding = {
      name: company.name,
      logoUrl: company.logoFile ? url(`logo-firma?v=${company.logoVersion}`) : null,
    };
    const vehicleKey = `${vehicle.id}|${branding.name}|${branding.logoUrl}`;
    if (shownVehicle !== vehicleKey) {
      view.setVehicle(vehicle, branding);
      shownVehicle = vehicleKey;
      shownLoad = null;
    }
    const loadKey = packages.map((p) => `${p.id}:${p.stop}`).join(",");
    if (shownLoad !== loadKey) {
      view.setParcels(placed, (p) => stopColor(p.stop));
      shownLoad = loadKey;
    }
    view.highlight(highlight);
  }

  root.addEventListener("click", (e) => {
    const vehicleLink = e.target.closest("[data-vehicle]");
    if (vehicleLink) {
      e.preventDefault();
      selected = vehicleLink.dataset.vehicle;
      highlight = null;
      history.replaceState(null, "", `?v=${selected}`);
      render();
      return;
    }
    const stop = e.target.closest("[data-highlight]");
    if (stop) {
      highlight = highlight === stop.dataset.highlight ? null : stop.dataset.highlight;
      render();
    }
  });

  await ready;
  subscribe(render);
  render();
}
