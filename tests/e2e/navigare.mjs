// Test în browser pentru navigarea fără reîncărcare (src/navigator.js).
//
//   TMS_URL=http://acme.localhost:8000 TMS_EMAIL=admin@firma.ro TMS_PASSWORD=… npm run test:e2e
//
// Rulează pe o aplicație pornită, cu un administrator al unei firme care are comenzi
// și flotă. Nu salvează nimic.
// Folosește Chrome-ul instalat (CHROME_PATH, implicit cel de pe macOS).

import { chromium } from "playwright-core";

const base = (process.env.TMS_URL ?? "http://acme.localhost:8000").replace(/\/$/, "");
const email = process.env.TMS_EMAIL;
const password = process.env.TMS_PASSWORD;
const chrome = process.env.CHROME_PATH ?? "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome";
if (!email || !password) {
  console.error("Lipsesc TMS_EMAIL și TMS_PASSWORD (un administrator).");
  process.exit(2);
}

const results = [];
const check = (name, ok, detail = "") => {
  results.push(ok);
  console.log(`${ok ? "OK  " : "FAIL"} ${name}${detail ? ` · ${detail}` : ""}`);
};

const browser = await chromium.launch({
  executablePath: chrome,
  headless: true,
  args: ["--use-angle=swiftshader", "--enable-unsafe-swiftshader", "--ignore-gpu-blocklist"],
});
const context = await browser.newContext({ viewport: { width: 1440, height: 900 } });
const page = await context.newPage();
const errors = [];
const webgl = [];
page.on("pageerror", (e) => errors.push(e.message));
page.on("console", (m) => {
  if (m.type() === "error") errors.push(m.text());
  if (/too many active webgl|oldest context/i.test(m.text())) webgl.push(m.text());
});
let planRequests = 0;
page.on("request", (r) => {
  if (new URL(r.url()).pathname.endsWith("/api/plan")) planRequests++;
});

// Orice pagină, din panoul cu toate paginile (butonul din stânga barei de sus)
const nav = async (label) => {
  await page.click(".shell-btn[data-shell-toggle]");
  await page.click(`#switcher a[data-page="${label}"]`);
};
const path = () => page.evaluate(() => location.pathname);
const samePage = () => page.evaluate(() => window.__faraReincarcare === true);

try {
  await page.goto(`${base}/login`);
  await page.fill("#email", email);
  await page.fill("#password", password);
  await Promise.all([page.waitForNavigation(), page.click('button[type="submit"]')]);
  await page.waitForLoadState("networkidle");
  await page.evaluate(() => (window.__faraReincarcare = true));

  // CSRF: o cerere care modifică, venită de pe alt site (sau fără antetele browserului),
  // e respinsă fără token; cu tokenul paginii trece. (Pe același site, Laravel o recunoaște
  // după antetul Sec-Fetch-Site, pe care o pagină străină nu-l poate falsifica.)
  const token = await page.evaluate(() => document.querySelector('meta[name="csrf-token"]').content);
  const send = (headers) =>
    context.request.fetch(`${base}/api/plan/moves`, { method: "DELETE", headers: { Accept: "application/json", "Sec-Fetch-Site": "cross-site", ...headers } }).then((r) => r.status());
  const csrf = [await send({}), await send({ "X-CSRF-TOKEN": token })];
  check("CSRF: de pe alt site fără token 419, cu token 200", csrf[0] === 419 && csrf[1] === 200, csrf.join(" / "));

  // ---------- toate paginile, din panou: titlul, secțiunea și tabul ----------
  const pages = [
    ["Sosiri", "/inbound", ".inbound-table", "Sosiri"],
    ["Rampe", "/inbound/docks", ".dock-board", "Sosiri"],
    ["Neconformități", "/inbound/issues", ".issues-table", "Sosiri"],
    ["Stoc", "/warehouse", ".stock-table", "Depozit"],
    ["Depozitare", "/warehouse/putaway", ".putaway-table", "Depozit"],
    ["Culegere", "/warehouse/picking", ".picking-page", "Depozit"],
    ["Încărcare", "/warehouse/loading", ".loading-page", "Depozit"],
    ["Locații", "/warehouse/locations", ".locations-page", "Depozit"],
    ["Mișcări", "/warehouse/moves", ".moves-table", "Depozit"],
    ["Comenzi", "/orders", '[data-module="orders"] table tbody tr', "Transport"],
    ["Planificare", "/planning", ".board-page .board-col", "Transport"],
    ["Curse", "/trips", ".leaflet-container", "Transport"],
    ["Vehicule", "/vehicles", ".viewport canvas", "Transport"],
    ["Foi colete", "/labels", ".labels-chip", "Transport"],
    ["Setări", "/settings", ".settings-grid .tms-card", ""], // Administrare: în meniul contului, nu în bară
    ["Aspect", "/appearance", ".theme-tile", ""],
    ["Panou principal", "/", ".kpi", ""],
  ];
  for (const [label, url, ready, section] of pages) {
    await nav(label);
    await page.waitForURL((u) => u.pathname === url);
    await page.waitForSelector(ready);
    const state = await page.evaluate(() => ({
      title: document.title,
      heading: document.querySelector("#tabbar h1").textContent.trim(),
      tab: document.querySelector('#tabbar .tab[aria-current="page"]')?.textContent.trim() ?? "",
      page: document.querySelector('#switcher a[aria-current="page"]')?.dataset.page,
      section: document.querySelector('.shell-section[aria-current="true"]')?.textContent.trim() ?? "",
      panelClosed: document.getElementById("switcher").hidden,
    }));
    const tabOk = url === "/" ? state.tab === "" : state.tab === label;
    check(
      `${label}: fără reîncărcare, titlu, secțiune și tab`,
      (await samePage()) && state.title.startsWith(label) && state.heading === label && state.page === label && state.section === section && tabOk && state.panelClosed,
      JSON.stringify(state),
    );
  }

  const leftovers = await page.evaluate(() => document.querySelectorAll("canvas, .leaflet-container").length);
  check("după plecare nu rămân scene 3D sau hărți", leftovers === 0, `${leftovers}`);
  check("planul se cere o singură dată pe tot drumul", planRequests === 1, `${planRequests} cereri /api/plan`);

  // ---------- contextele WebGL se eliberează ----------
  for (let i = 0; i < 20; i++) {
    await nav("Vehicule");
    await page.waitForSelector(".viewport canvas");
    await nav("Panou principal");
    await page.waitForSelector(".kpi");
  }
  check("20 × Vehicule ↔ Panou: contextele WebGL se eliberează", webgl.length === 0, webgl[0] ?? "");

  // ---------- Înapoi / Înainte ----------
  await nav("Curse");
  await page.waitForSelector(".leaflet-container");
  await page.goBack();
  await page.waitForSelector(".kpi");
  check("Înapoi", (await samePage()) && (await path()) === "/");
  await page.goForward();
  await page.waitForSelector(".leaflet-container");
  check("Înainte", (await samePage()) && (await path()) === "/trips");

  // ---------- secțiunea, taburile, scurtăturile și căutarea ----------
  await page.click('.shell-section:has-text("Transport")');
  await page.waitForURL((u) => u.pathname === "/orders");
  await page.click('#tabbar .tab:has-text("Planificare")');
  await page.waitForSelector(".board-page .board-col");
  check("secțiunea duce la prima ei pagină, taburile la celelalte", (await samePage()) && (await path()) === "/planning");

  await page.keyboard.press("g");
  await page.keyboard.press("c");
  await page.waitForURL((u) => u.pathname === "/orders");
  await page.keyboard.press("g");
  await page.keyboard.press("a");
  await page.waitForSelector(".kpi");
  check("scurtături: G C → Comenzi, G A → Panou principal", (await samePage()) && (await path()) === "/");

  await page.click(".shell-btn[data-shell-toggle]");
  await page.keyboard.press("Escape");
  check("Esc închide panoul cu toate paginile", await page.evaluate(() => document.getElementById("switcher").hidden));

  // ce e de rezolvat: aceeași listă în bara de sus și pe panoul principal
  await page.waitForSelector(".attention-panel .attention-item, .attention-panel .attention-empty.is-clear");
  await page.click(".shell-attention");
  await page.waitForSelector(".attention-menu.show .attention-item, .attention-menu.show .attention-empty.is-clear");
  const lists = await page.evaluate(() => [".attention-panel", ".attention-menu"].map((s) => document.querySelectorAll(`${s} .attention-item`).length));
  check("De rezolvat: aceeași listă în bara de sus și pe panou", lists[0] === lists[1], lists.join(" / "));
  await page.keyboard.press("Escape");

  await page.keyboard.press("Control+k");
  await page.waitForSelector(".palette.show .palette-input");
  await page.keyboard.type("foi col");
  await page.waitForSelector('.palette-item[aria-selected="true"]:has-text("Foi colete")');
  await page.keyboard.press("Enter");
  await page.waitForSelector(".labels-chip");
  check("căutarea deschide o pagină după nume", (await samePage()) && (await path()) === "/labels");

  // un cod scris (sau scanat) și Enter imediat: se deschide când vine răspunsul serverului
  const plate = await page.evaluate(async () => (await (await fetch("api/plan")).json()).vehicles[0]?.plate ?? "");
  await page.keyboard.press("/");
  await page.waitForSelector(".palette.show .palette-input");
  await page.keyboard.type(plate.replace(/\s+/g, ""));
  await page.keyboard.press("Enter");
  await page.waitForURL((u) => u.pathname === "/vehicles" && u.searchParams.has("v"));
  await page.waitForSelector(".viewport canvas");
  check(`căutarea după cod: ${plate} fără spații + Enter → vehiculul`, (await samePage()) && !(await page.isVisible(".palette.show")));

  // ---------- Comenzi: filtre și paginare (formular GET) ----------
  await nav("Comenzi");
  await page.waitForURL(/\/orders$/);
  await page.fill('input[name="date"]', "");
  await page.selectOption('select[name="zone"]', "transilvania");
  await page.waitForFunction(() => location.search.includes("zone=transilvania"));
  await page.waitForLoadState("networkidle");
  const zones = await page.$$eval('[data-module="orders"] tbody tr td:nth-child(5)', (tds) => [...new Set(tds.map((td) => td.textContent.trim()))]);
  check("filtrul de zonă", (await samePage()) && zones.join() === "Transilvania", zones.join());
  const second = await page.$('.pagination a.page-link:text-is("2")');
  if (second) {
    await second.click();
    await page.waitForFunction(() => /page=2/.test(location.search));
    check("paginarea", await samePage());
  }

  // ---------- modificări nesalvate ----------
  await nav("Aspect");
  await page.waitForSelector(".theme-tile");
  const saved = await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue("--tms-accent").trim());
  await page.click('.theme-tile:has-text("Contrast")');
  await page.waitForFunction(() => document.documentElement.style.getPropertyValue("--tms-accent") !== "");
  let asked = 0;
  page.once("dialog", (d) => {
    asked++;
    d.dismiss();
  });
  await nav("Planificare");
  await page.waitForTimeout(300);
  check("Aspect nesalvat: confirmare, „Rămân” rămâne", asked === 1 && (await path()) === "/appearance");
  page.once("dialog", (d) => d.accept());
  await nav("Planificare");
  await page.waitForURL(/\/planning$/);
  await page.waitForSelector(".board-page .board-col");
  const accent = await page.evaluate(() => getComputedStyle(document.documentElement).getPropertyValue("--tms-accent").trim());
  check("după plecare revine tema salvată", accent === saved, `${accent} (salvat: ${saved})`);

  await nav("Foi colete");
  await page.waitForSelector('.labels-form [name="notes"]');
  await page.fill('.labels-form [name="notes"]', "Fragil");
  let message = "";
  page.once("dialog", (d) => {
    message = d.message();
    d.dismiss();
  });
  await nav("Curse");
  await page.waitForTimeout(300);
  check("Foi colete nesalvat: confirmare", message.includes("nesalvate") && (await path()) === "/labels", message);
  page.once("dialog", (d) => d.accept());
  await nav("Curse");
  await page.waitForURL(/\/trips$/);

  // ---------- telefon: secțiunile stau în panou, care se închide după alegere ----------
  await page.setViewportSize({ width: 390, height: 844 });
  check("telefon: secțiunile din bară sunt ascunse", !(await page.isVisible(".shell-sections")) && (await page.isVisible(".shell-picker")));
  await page.click(".shell-picker");
  await page.click('#switcher a[data-page="Vehicule"]');
  await page.waitForSelector(".viewport canvas");
  check("telefon: panoul se închide după alegere", (await samePage()) && (await page.evaluate(() => document.getElementById("switcher").hidden)));
  await page.setViewportSize({ width: 1440, height: 900 });

  // ---------- sesiunea expirată ----------
  await context.clearCookies();
  await nav("Planificare");
  await page.waitForURL(/\/login$/);
  check("sesiune expirată → login", (await path()) === "/login");

  check("fără erori JS", errors.length === 0, errors.slice(0, 3).join(" | "));
} catch (error) {
  check("testul a rulat până la capăt", false, error.message);
} finally {
  await browser.close();
}

console.log(`\n${results.filter(Boolean).length}/${results.length} verificări trecute`);
process.exit(results.every(Boolean) ? 0 : 1);
