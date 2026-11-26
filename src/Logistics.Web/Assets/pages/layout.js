import { api } from "../app/store.js";
import { delegate, refs } from "../app/dom.js";
import { html, setHtml } from "../app/html.js";
import { count } from "../app/format.js";
import { toast } from "../app/toast.js";
import { actionModal, reload } from "../app/action-modal.js";
import { createPlan } from "../app/layout-plan.js";
import { fieldChange, inspector, toggleCell } from "../app/layout-inspector.js";
import { aisleOf, locationCount, structureIssues, validate } from "../warehouse/rules.js";
import {
  addClass, addDock, addEquipment, addRack, addZone, duplicateRack, freeRows, generateRows, move, pairRack,
  pasteItems, remove, removeClass, rotateRack,
} from "../warehouse/edit.js";
import { rackFootprint } from "../warehouse/layout.js";
import { RACK_TYPES, rackTypes } from "../warehouse/rack-types.js";

// Configurația depozitului (Views/Warehouse/Layout.cshtml): editorul. Pagina vine cu starea în JSON
// (Warehouse/LayoutJson): ciorna, versiunea publicată, ce oprește publicarea, dacă omul o poate
// schimba și rampele de la Sosiri. Aici: planul (app/layout-plan.js), proprietățile elementului ales
// (app/layout-inspector.js), anularea și refacerea, regulile verificate pe loc (aceleași ca în
// server), ciorna salvată singură (cu revizia ei: peste una veche, 409), generatorul de rânduri,
// publicarea cu ce se schimbă la locații, versiunile, exportul și importul, vederea 3D.

const SAVE_DELAY = 1200; // ms după ultima schimbare
const HISTORY = 200;

const time = (iso) => (iso ? new Date(iso).toLocaleTimeString("ro-RO", { hour: "2-digit", minute: "2-digit" }) : "");
const typing = (el) => el?.isContentEditable || el?.matches?.("input, textarea, select");
const m = (mm) => (mm / 1000).toLocaleString("ro-RO", { maximumFractionDigits: 2 });

export function mount(root, page) {
  const els = refs(root);
  const state = JSON.parse(els.state.textContent);
  const canEdit = root.dataset.canEdit === "true";
  const modal = actionModal(els.modal, page, { scrollable: true });

  const history = { past: [], present: withLists(state.draft.layout), future: [] };
  let selection = new Set();
  let clipboard = [];
  let issues = [];
  let revision = state.draft.revision;
  let changed = state.changed;
  let save = { status: "idle", at: state.draft.savedAt, error: null };
  let timer = null;
  let saving = null;
  let conflict = false;
  let scene = null;
  let loadingScene = false;
  let drawnLayout = null; // documentul afișat ultima dată în scena 3D
  let mode = "plan";

  const plan = createPlan(els.plan, {
    readOnly: !canEdit,
    onSelect(picked, additive) {
      if (!picked) selection = new Set();
      else if (additive) {
        selection = new Set(selection);
        if (selection.has(picked.id)) selection.delete(picked.id);
        else selection.add(picked.id);
      } else selection = new Set([picked.id]);
      render();
    },
    onMove(ids, dx, dz) {
      commit(move(history.present, ids, dx, dz));
    },
  });
  page.cleanup(() => plan.dispose());

  // ---------- documentul și istoricul ----------

  function withLists(layout) {
    return {
      version: 1,
      ...layout,
      racks: (layout.racks ?? []).map((rack) => ({ type: "pallet", numbering: "forward", storageClass: null, skip: [], ...rack })),
      zones: layout.zones ?? [],
      docks: layout.docks ?? [],
      equipment: layout.equipment ?? [],
      storageClasses: (layout.storageClasses ?? []).map((c) => ({ mode: "preferred", prefixes: [], products: [], ...c })),
    };
  }

  function commit(next, { select = null } = {}) {
    if (!next || next === history.present || !canEdit) return;
    history.past.push(history.present);
    if (history.past.length > HISTORY) history.past.shift();
    history.present = next;
    history.future = [];
    if (select) selection = new Set(select);
    changed = true;
    render();
    scheduleSave();
  }

  function undo() {
    if (!history.past.length) return;
    history.future.push(history.present);
    history.present = history.past.pop();
    changed = true;
    render();
    scheduleSave();
  }

  function redo() {
    if (!history.future.length) return;
    history.past.push(history.present);
    history.present = history.future.pop();
    changed = true;
    render();
    scheduleSave();
  }

  /** Elementele alese, cu felul lor (cele care nu mai sunt în document ies din selecție). */
  function picked() {
    const layout = history.present;
    const found = [];
    for (const [kind, list] of [["rack", layout.racks], ["zone", layout.zones], ["dock", layout.docks], ["equipment", layout.equipment]]) {
      for (const item of list) if (selection.has(item.id)) found.push({ kind, item });
    }
    if (found.length !== selection.size) selection = new Set(found.map((p) => p.item.id));
    return found;
  }

  // ---------- desenul paginii ----------

  function render() {
    const layout = history.present;
    issues = validate(layout);
    const current = picked();
    plan.render(layout, { selection, invalid: new Set(issues.map((issue) => issue.id).filter(Boolean)) });
    renderInspector(current);
    for (const [action, enabled] of [["undo", history.past.length > 0], ["redo", history.future.length > 0]]) {
      const button = root.querySelector(`[data-action="${action}"]`);
      if (button) button.disabled = !enabled;
    }
    renderStatus();
    if (mode === "3d") refreshScene();
  }

  function renderInspector(current) {
    // câmpul în care e omul rămâne cel în care e, și după ce formularul se face din nou
    const active = document.activeElement;
    const key = els.inspector.contains(active) && active.dataset.field
      ? { field: active.dataset.field, owner: active.closest("[data-class]")?.dataset.class ?? null }
      : null;
    const { title, body } = inspector({ layout: history.present, picked: current, issues, docks: state.docks ?? [] });
    els.inspectorTitle.textContent = title;
    setHtml(els.inspector, html`<fieldset${canEdit ? "" : html` disabled`}>${body}</fieldset>`);
    if (key) {
      const scope = key.owner ? els.inspector.querySelector(`[data-class="${CSS.escape(key.owner)}"]`) : els.inspector;
      scope?.querySelector(`[data-field="${CSS.escape(key.field)}"]`)?.focus({ preventScroll: true });
    }
  }

  function renderStatus() {
    const layout = history.present;
    const parts = [];
    if (!canEdit) parts.push("Doar de văzut");
    else if (conflict) parts.push("Ciorna a fost salvată între timp de altcineva: încarcă din nou pagina");
    else if (save.status === "saving") parts.push("Se salvează…");
    else if (save.status === "pending") parts.push("Modificări nesalvate");
    else if (save.status === "blocked") parts.push(`Nu se salvează: ${save.error}`);
    else if (save.status === "error") parts.push(`Nu s-a salvat: ${save.error}`);
    else if (save.at) parts.push(`Salvată la ${time(save.at)}`);
    else parts.push("Ciorna nu e salvată încă");
    if (!state.published) parts.push("nepublicată");
    else if (!changed) parts.push(`publicată: versiunea ${state.published.number}`);
    parts.push(count(locationCount(layout), "locație", "locații"));
    els.status.textContent = parts.join(" · ");
    els.status.classList.toggle("text-danger", conflict || save.status === "error" || save.status === "blocked");
  }

  // ---------- ciorna, salvată singură ----------

  function scheduleSave() {
    if (!canEdit || conflict) return;
    save = { ...save, status: "pending" };
    clearTimeout(timer);
    timer = setTimeout(saveNow, SAVE_DELAY);
    renderStatus();
  }

  /** Salvează acum ce e de salvat; întoarce true dacă ciorna e la zi. */
  async function saveNow() {
    clearTimeout(timer);
    if (saving) return saving;
    if (save.status !== "pending" && save.status !== "error") return save.status === "idle";
    const layout = history.present;
    const broken = structureIssues(layout);
    if (broken.length) {
      save = { ...save, status: "blocked", error: broken[0].message };
      renderStatus();
      return false;
    }
    save = { ...save, status: "saving" };
    renderStatus();
    saving = (async () => {
      try {
        const answer = await api("PUT", "api/warehouse/layout/draft", { layout, revision });
        revision = answer.draft.revision;
        // între timp s-a mai schimbat ceva: se mai salvează o dată
        save = { status: history.present === layout ? "idle" : "pending", at: answer.draft.savedAt, error: null };
        if (save.status === "pending") timer = setTimeout(saveNow, SAVE_DELAY);
        return save.status === "idle";
      } catch (error) {
        if (error.status === 409) {
          conflict = true;
          toast(error.message, "danger");
        }
        save = { ...save, status: error.status === 422 ? "blocked" : "error", error: error.message };
        return false;
      } finally {
        saving = null;
        renderStatus();
      }
    })();
    return saving;
  }

  page.guard(() => (canEdit && !conflict && save.status !== "idle" ? "Ultimele schimbări ale configurației nu s-au salvat încă. Pleci oricum?" : null));
  page.cleanup(() => clearTimeout(timer));

  // ---------- vederea 3D ----------

  async function showScene() {
    if (loadingScene) return;
    try {
      if (!scene) {
        loadingScene = true;
        const { createWarehouseView } = await import("../three/warehouse/view.js");
        if (page.disposed || mode !== "3d") return;
        scene = createWarehouseView(els.scene, {
          grid: true, // aici se așază rafturile și zonele: caroiajul ajută la măsurat
          onSelect(hit) {
            // aici se editează raftul: un clic oriunde pe el (o locație sau plăcuța lui) îl alege
            const id = hit?.type === "rack" ? hit.id : hit?.type === "location" ? hit.slot.rack : null;
            const rack = id ? history.present.racks.find((r) => r.id === id) : null;
            selection = rack ? new Set([rack.id]) : new Set();
            render();
          },
        });
        page.cleanup(() => scene.dispose());
      }
      clearTimeout(sceneTimer);
      syncScene();
      scene.setRendering(true);
      els.sceneMessage.hidden = true;
    } catch (error) {
      console.error(error);
      scene?.setRendering(false);
      els.sceneMessage.textContent = "Vederea 3D nu s-a putut deschide.";
      els.sceneMessage.hidden = false;
    } finally {
      loadingScene = false;
    }
  }

  function syncScene() {
    if (!scene || mode !== "3d") return;
    const layout = history.present;
    if (layout !== drawnLayout) {
      scene.setLayout(layout);
      drawnLayout = layout;
    }
    const rack = layout.racks.find((item) => selection.has(item.id));
    scene.select(null);
    scene.selectRack(rack?.id ?? null);
  }

  let sceneTimer = null;
  function refreshScene() {
    clearTimeout(sceneTimer);
    if (scene) sceneTimer = setTimeout(syncScene, 250);
  }
  page.cleanup(() => clearTimeout(sceneTimer));

  function setMode(next) {
    mode = next;
    for (const button of root.querySelectorAll("[data-view]")) {
      const on = button.dataset.view === next;
      button.classList.toggle("active", on);
      button.setAttribute("aria-pressed", on);
    }
    els.plan.hidden = next !== "plan";
    els.scene.hidden = next !== "3d";
    els.zoom.hidden = next !== "plan";
    els.hint.hidden = next !== "plan";
    if (next === "3d") showScene();
    else {
      clearTimeout(sceneTimer);
      scene?.setRendering(false);
    }
  }

  // ---------- acțiunile ----------

  const where = () => {
    const c = plan.center();
    return { x: Math.max(0, Math.min(history.present.building.length - 2000, c.x)), z: Math.max(0, Math.min(history.present.building.width - 2000, c.z)) };
  };

  function deleteSelection() {
    if (!selection.size) return;
    commit(remove(history.present, [...selection]), { select: [] });
  }

  function generator(from) {
    const layout = history.present;
    const aisle = aisleOf(layout);
    const prints = layout.racks.map(rackFootprint);
    const x = prints.length ? Math.min(...prints.map((p) => p.x)) : 3000;
    const z = prints.length ? Math.max(...prints.map((p) => p.z + p.width)) + aisle : aisle + 1000;
    const num = (label, name, value, step = 0.01, unit = "m") => html`<label class="layout-field"><span>${label}</span>
      <span class="layout-input"><input type="number" class="form-control form-control-sm" name="${name}" value="${value}" step="${step}" min="0" required><span class="layout-unit">${unit}</span></span></label>`;
    modal.open({
      title: "Generează rânduri de rafturi",
      body: html`<p class="layout-note">Rafturile se pun de la colțul dat, rând după rând, cu culoarul în fața fiecăruia. Perechile spate în spate au între ele ${m(100)} m.</p>
        <div class="layout-grid">
          <label class="layout-field"><span>Felul rafturilor</span><select class="form-select form-select-sm" name="type" data-generator-type>
            ${rackTypes.map((key) => html`<option value="${key}">${RACK_TYPES[key].label}</option>`)}</select></label>
          ${num("Câte rânduri", "rows", 6, 1, "")}
          ${num("Coloane pe rând", "bays", 10, 1, "")}
          ${num("Lățimea unei coloane", "bayWidth", 1.8)}
          ${num("Adâncimea raftului", "depth", 1.1)}
          ${num("Niveluri", "levels", 4, 1, "")}
          ${num("Primul nivel, de la podea", "firstLevel", 0.15)}
          ${num("Între niveluri", "pitch", 1.5)}
          ${num("Culoarul", "aisle", aisle / 1000)}
          ${num("Colțul: de la vest (x)", "x", x / 1000)}
          ${num("Colțul: de la nord (z)", "z", z / 1000)}
          <label class="layout-field"><span>Rândurile merg</span><select class="form-select form-select-sm" name="direction">
            <option value="x">de la vest la est</option><option value="z">de la nord la sud</option></select></label>
          <label class="layout-field"><span>Coloana 01 la</span><select class="form-select form-select-sm" name="column01">
            <option value="end">capătul de est / sud</option><option value="start">capătul de vest / nord</option></select></label>
          <label class="layout-field"><span>Primul rând</span><input type="text" class="form-control form-control-sm mono" name="firstRow" value="${freeRows(layout)[0] ?? "A"}" maxlength="4" autocapitalize="characters"></label>
          <label class="layout-field"><span>Clasa de marfă</span><select class="form-select form-select-sm" name="storageClass">
            <option value="">Orice marfă</option>${layout.storageClasses.map((c) => html`<option value="${c.id}">${c.name}</option>`)}</select></label>
        </div>
        <div class="form-check"><input class="form-check-input" type="checkbox" name="backToBack" id="gen-back" checked><label class="form-check-label" for="gen-back">Perechi spate în spate</label></div>
        <div class="form-check"><input class="form-check-input" type="checkbox" name="markAisles" id="gen-aisles" checked><label class="form-check-label" for="gen-aisles">Marchează culoarele pe podea</label></div>`,
      submit: "Generează",
      from,
      onSubmit(data) {
        const mmOf = (name) => Math.round(Number(data.get(name)) * 1000);
        const intOf = (name) => Math.max(1, Math.round(Number(data.get(name))));
        const result = generateRows(history.present, {
          x: mmOf("x"), z: mmOf("z"), rows: intOf("rows"), bays: intOf("bays"), bayWidth: mmOf("bayWidth"), depth: mmOf("depth"),
          levels: intOf("levels"), firstLevel: mmOf("firstLevel"), pitch: mmOf("pitch"), aisle: mmOf("aisle"),
          direction: data.get("direction"), column01: data.get("column01"), firstRow: String(data.get("firstRow") || "A").toUpperCase(),
          storageClass: data.get("storageClass") || null, backToBack: data.has("backToBack"), markAisles: data.has("markAisles"),
          type: data.get("type") in RACK_TYPES ? data.get("type") : "pallet",
        });
        commit(result.layout, { select: result.ids });
        modal.close();
        toast(`${count(result.ids.length, "rând nou", "rânduri noi")}: ${result.layout.racks.filter((r) => result.ids.includes(r.id)).map((r) => r.row).join(", ")}.`, "success");
      },
    });
    // alt fel de raft: măsurile lui și numele câmpurilor (la sol, primul palet e pe podea)
    els.modal.querySelector("[data-generator-type]").addEventListener("change", (event) => {
      const kind = RACK_TYPES[event.target.value] ?? RACK_TYPES.pallet;
      const form = event.target.form;
      const fields = { bayWidth: kind.preset.bay / 1000, depth: kind.preset.depth / 1000, levels: kind.preset.levels, firstLevel: kind.preset.firstLevel / 1000, pitch: kind.preset.pitch / 1000 };
      const names = { bays: `${kind.fields.bays} pe rând`, bayWidth: kind.fields.bayWidth, depth: kind.fields.depth, levels: kind.fields.levels, firstLevel: kind.fields.firstLevel, pitch: kind.fields.pitch };
      for (const [name, value] of Object.entries(fields)) form.elements[name].value = value;
      for (const [name, title] of Object.entries(names)) {
        const field = form.elements[name].closest(".layout-field");
        field.hidden = title == null;
        if (title) field.querySelector("span").textContent = title;
      }
    });
  }

  async function publish(from) {
    // se publică ciorna salvată: cea de pornire (revizia 0) se salvează întâi
    if (revision === 0 && save.status === "idle") save = { ...save, status: "pending" };
    if (!(await saveNow()) && save.status !== "idle") {
      toast(save.error ?? "Ciorna nu s-a putut salva.", "danger");
      return;
    }
    let preview;
    try {
      preview = await api("POST", "api/warehouse/layout/preview", { layout: history.present });
    } catch (error) {
      toast(error.message, "danger");
      return;
    }
    const { change } = preview;
    const codes = (list) => (list.length > 12 ? `${list.slice(0, 12).join(", ")} … (încă ${list.length - 12})` : list.join(", "));
    const body = html`
      ${preview.issues.length ? html`<div class="alert alert-danger small"><strong>Nu se poate publica încă:</strong>
        <ul class="mb-0">${preview.issues.slice(0, 15).map((issue) => html`<li>${issue.message}</li>`)}</ul></div>` : ""}
      ${change.inUse.length ? html`<div class="alert alert-warning small"><strong>Locații scoase care au marfă</strong> (mut-o întâi pe alte rafturi):
        <ul class="mb-0">${change.inUse.slice(0, 15).map((l) => html`<li><span class="mono">${l.code}</span>: ${l.stock.map((s) => `${s.name} (${s.quantity} ${s.unit})`).join(", ")}</li>`)}</ul></div>` : ""}
      <dl class="layout-change">
        <div><dt>Locații noi</dt><dd>${change.added.length}</dd></div>
        <div><dt>Scoase</dt><dd>${change.removed.length}</dd></div>
        <div><dt>Rămân</dt><dd>${change.kept}</dd></div>
      </dl>
      ${change.added.length ? html`<p class="layout-note">Noi: <span class="mono">${codes(change.added)}</span></p>` : ""}
      ${change.removed.length ? html`<p class="layout-note">Scoase: <span class="mono">${codes(change.removed)}</span></p>` : ""}
      <p class="layout-note">Locațiile care rămân își păstrează stocul și blocarea. Publicarea intră în istoric; o versiune veche se poate pune oricând înapoi în ciornă.</p>`;
    modal.open({
      title: state.published ? `Publici versiunea ${state.published.number + 1}` : "Publici configurația",
      body,
      submit: "Publică",
      from,
      ready: preview.canPublish,
      focus: ".btn-close",
      onSubmit: () => modal.send(api("POST", "api/warehouse/layout/publish", { revision }), "Configurația e publicată: locațiile sunt la zi."),
    });
  }

  async function versions(from) {
    let list;
    try {
      ({ versions: list } = await api("GET", "api/warehouse/layout/versions"));
    } catch (error) {
      toast(error.message, "danger");
      return;
    }
    modal.open({
      title: "Versiunile publicate",
      body: list.length
        ? html`<ul class="layout-versions" role="list">${list.map((v) => html`<li>
            <div><strong>Versiunea ${v.number}</strong> · ${count(v.locations, "locație", "locații")}<br>
              <span class="layout-note">${new Date(v.publishedAt).toLocaleString("ro-RO", { dateStyle: "short", timeStyle: "short" })} · ${v.publishedBy}</span></div>
            ${canEdit ? html`<button type="button" class="btn btn-sm btn-outline-secondary" data-restore="${v.number}">Pune în ciornă</button>` : ""}
          </li>`)}</ul>`
        : html`<p class="layout-note">Nicio versiune publicată încă.</p>`,
      from,
    });
  }

  async function restore(number) {
    if (!(await saveNow()) && save.status !== "idle" && !conflict) return;
    try {
      await api("POST", `api/warehouse/layout/versions/${number}/restore`, { revision });
      toast(`Versiunea ${number} e în ciornă.`, "success");
      modal.close(reload);
    } catch (error) {
      toast(error.message, "danger");
    }
  }

  function exportLayout() {
    const blob = new Blob([JSON.stringify(history.present, null, 2)], { type: "application/json" });
    const link = document.createElement("a");
    link.href = URL.createObjectURL(blob);
    link.download = `configuratie-depozit${state.published ? `-v${state.published.number}` : ""}.json`;
    link.click();
    setTimeout(() => URL.revokeObjectURL(link.href), 1000);
  }

  async function importLayout(file) {
    try {
      const layout = withLists(JSON.parse(await file.text()));
      const broken = structureIssues(layout);
      if (broken.length) throw new Error(broken[0].message);
      commit(layout, { select: [] });
      plan.fit();
      toast(`Configurația din ${file.name} e în ciornă: verific-o, apoi public-o.`, "success");
    } catch (error) {
      toast(`Fișierul nu e o configurație de depozit: ${error.message}`, "danger");
    }
  }

  // ---------- evenimentele ----------

  root.addEventListener("click", delegate({
    '[data-action="add-rack"]': () => {
      const { x, z } = where();
      const { layout, id } = addRack(history.present, x, z);
      commit(layout, { select: [id] });
    },
    '[data-action="generate"]': (button) => generator(button),
    '[data-action="add-zone"]': () => {
      const { x, z } = where();
      const { layout, id } = addZone(history.present, x, z);
      commit(layout, { select: [id] });
    },
    '[data-action="add-dock"]': () => {
      const { layout, id } = addDock(history.present, state.docks ?? []);
      commit(layout, { select: [id] });
    },
    '[data-action="add-equipment"]': () => {
      const { x, z } = where();
      const { layout, id } = addEquipment(history.present, x, z);
      commit(layout, { select: [id] });
    },
    '[data-action="undo"]': undo,
    '[data-action="redo"]': redo,
    "[data-view]": (button) => setMode(button.dataset.view),
    "[data-zoom]": (button) => (button.dataset.zoom === "fit" ? plan.fit() : plan.zoom(button.dataset.zoom === "in" ? 0.7 : 1.4)),
    '[data-action="versions"]': (button) => versions(button),
    '[data-action="export"]': exportLayout,
    '[data-action="publish"]': (button) => publish(button),
    '[data-action="rotate"]': () => {
      const [first] = picked();
      if (first?.kind === "rack") commit(rotateRack(history.present, first.item.id, 90));
    },
    '[data-action="duplicate"]': () => {
      const [first] = picked();
      if (first?.kind !== "rack") return;
      const { layout, id } = duplicateRack(history.present, first.item.id);
      commit(layout, { select: [id] });
    },
    '[data-action="pair"]': () => {
      const [first] = picked();
      if (first?.kind !== "rack") return;
      const { layout, id } = pairRack(history.present, first.item.id);
      commit(layout, { select: [id] });
    },
    '[data-action="delete"]': deleteSelection,
    '[data-action="add-class"]': () => commit(addClass(history.present).layout),
    '[data-action="remove-class"]': (button) => commit(removeClass(history.present, button.closest("[data-class]").dataset.class)),
    "[data-cell]": (button) => {
      const [first] = picked();
      if (first?.kind === "rack") commit(toggleCell(history.present, first.item.id, button.dataset.cell));
    },
    "[data-pick]": (button) => {
      const [, id] = button.dataset.pick.split(":");
      selection = new Set([id]);
      render();
    },
  }));

  // „Pune în ciornă” e în fereastră (în afara paginii)
  page.on(els.modal, "click", delegate({ "[data-restore]": (button) => restore(Number(button.dataset.restore)) }));

  els.inspector.addEventListener("change", (event) => {
    if (!event.target.dataset.field || !canEdit) return;
    const next = fieldChange(history.present, picked(), event.target);
    if (next) commit(next);
    else event.target.classList.add("is-invalid");
  });
  els.inspector.addEventListener("submit", (event) => event.preventDefault());

  els.import?.addEventListener("change", () => {
    const [file] = els.import.files;
    if (file) importLayout(file);
    els.import.value = "";
  });

  page.on(document, "keydown", (event) => {
    if (event.defaultPrevented || typing(event.target) || els.modal.classList.contains("show")) return;
    const key = event.key;
    const letter = key.toLowerCase();
    const ctrl = event.ctrlKey || event.metaKey;
    if (key === "Escape" && selection.size) {
      selection = new Set();
      render();
      return;
    }
    if (!canEdit) return;
    const clipboardShortcut = ctrl && !event.shiftKey && !event.altKey;
    if (clipboardShortcut && letter === "c" && selection.size && window.getSelection()?.isCollapsed !== false) {
      const items = picked();
      if (!items.length) return;
      event.preventDefault();
      if (event.repeat) return;
      clipboard = structuredClone(items);
      toast(`${count(clipboard.length, "element copiat", "elemente copiate")}.`);
    } else if (clipboardShortcut && letter === "v" && clipboard.length) {
      event.preventDefault();
      if (event.repeat) return;
      const { layout, ids } = pasteItems(history.present, clipboard, mode === "plan" ? plan.cursor() : null);
      commit(layout, { select: ids });
    } else if (ctrl && letter === "z") {
      event.preventDefault();
      if (event.shiftKey) redo();
      else undo();
    } else if (ctrl && letter === "y") {
      event.preventDefault();
      redo();
    } else if ((key === "Delete" || key === "Backspace") && selection.size) {
      event.preventDefault();
      deleteSelection();
    } else if (!ctrl && letter === "r" && selection.size === 1) {
      const [first] = picked();
      if (first?.kind === "rack") commit(rotateRack(history.present, first.item.id, event.shiftKey ? -90 : 90));
    } else if (key.startsWith("Arrow") && selection.size) {
      event.preventDefault();
      const step = event.shiftKey ? 1000 : 100;
      const [dx, dz] = { ArrowLeft: [-step, 0], ArrowRight: [step, 0], ArrowUp: [0, -step], ArrowDown: [0, step] }[key];
      commit(move(history.present, [...selection], dx, dz));
    }
  });

  // ?row=C: rândul C ales (de exemplu din Locații); ?view=3d: direct în 3D
  const params = new URLSearchParams(window.location.search);
  const row = params.get("row")?.toUpperCase();
  const asked = row && history.present.racks.find((rack) => rack.row === row);
  if (asked) selection = new Set([asked.id]);
  render();
  if (params.get("view") === "3d") setMode("3d");
}
