import { expect, test } from "@playwright/test";
import { signInCookies } from "./sign-in.mjs";

const arrivals = "/inbound?date=2026-11-18";
let cookies;

test.use({ launchOptions: { args: ["--use-angle=swiftshader", "--enable-unsafe-swiftshader"] } });

async function showKeyboard(page, height = 570) {
  // Chromium headless nu are tastatură de sistem. Micșorăm numai zona vizibilă.
  await page.evaluate((height) => {
    Object.defineProperties(window.visualViewport, {
      height: { value: height, configurable: true },
      offsetTop: { value: 16, configurable: true },
    });
    window.visualViewport.dispatchEvent(new Event("resize"));
  }, height);
}

test.beforeAll(async ({ playwright, baseURL }) => {
  cookies = await signInCookies(playwright, baseURL);
});

test.beforeEach(async ({ page }) => {
  await page.context().addCookies(cookies);
  await page.goto(arrivals);
  await expect(page.getByRole("heading", { level: 1, name: "Sosiri" })).toBeVisible();
  await expect(page.locator(".inbound-table tbody tr")).toHaveCount(3);

  // Păstrăm indicatorii și textul real al stărilor, cu o durată fixă în capturi.
  await page.locator(".inbound-table .status-chip").evaluateAll((chips) => {
    for (const chip of chips) {
      const label = [...chip.childNodes].find((node) => node.nodeType === Node.TEXT_NODE);
      if (label) label.textContent = label.textContent.replace(/\d+ min\b/g, "45 min");
    }
  });
});

test("lista de sosiri pe desktop", async ({ page }) => {
  await expect(page).toHaveScreenshot("sosiri-desktop.png");
});

test("dialogul de alocare a rampei", async ({ page }) => {
  const row = page.getByRole("row").filter({ hasText: "AV-1701" });
  await row.getByRole("button", { name: "La rampă" }).click();

  const dialog = page.getByRole("dialog", { name: "AV-1701 trage la rampă" });
  const dock = dialog.getByLabel("Rampa");
  await expect(dock).toBeFocused();
  await expect(dock).toHaveValue("1");
  await expect(dock.locator("option")).toHaveCount(4);
  await page.mouse.move(0, 0);
  await expect(page).toHaveScreenshot("alocare-rampa.png");

  await dialog.getByRole("button", { name: "Renunță" }).click();
  await expect(dialog).toBeHidden();
});

test.describe("Sosiri pe telefon", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test("lista de sosiri pe telefon arată avizul, furnizorul și rampa lângă acțiuni", async ({ page }) => {
    const table = page.getByRole("region", { name: "Tabel sosiri" });
    const first = table.getByRole("row").filter({ hasText: "AV-1701" });
    const summary = first.locator(".list-identity-detail");
    const ramp = first.getByRole("button", { name: "La rampă", exact: true });
    const state = page.getByLabel("Stare", { exact: true });
    await expect(state.locator("option:checked")).toHaveText("Toate · 3");
    await expect(summary.getByText("Furnizor Nord SRL")).toBeInViewport({ ratio: 0.99 });
    await expect(summary.getByText("08:30–09:00")).toBeInViewport({ ratio: 0.99 });
    await expect(summary.getByText("Rampa 1", { exact: true })).toBeInViewport({ ratio: 0.99 });
    await expect(summary.getByText("B 17 LOG")).toBeInViewport({ ratio: 0.99 });
    await expect(summary.getByText("La poartă de 45 min")).toBeInViewport({ ratio: 0.99 });
    await expect(ramp).toBeInViewport({ ratio: 0.99 });
    await expect(page).toHaveScreenshot("sosiri-mobil.png");

    const scheduled = table.getByRole("row").filter({ hasText: "AV-1702" });
    await scheduled.getByRole("button", { name: "Mai mult pentru AV-1702" }).tap();
    await scheduled.getByRole("button", { name: "Anulează avizul" }).tap();
    const cancel = page.getByRole("dialog", { name: "Anulezi avizul AV-1702?" });
    await expect(cancel).toBeVisible();
    await cancel.getByRole("button", { name: "Renunță" }).tap();

    await page.getByRole("searchbox", { name: "Căutare" }).fill("AV-1701");
    await state.selectOption("at_gate");
    await expect(page).toHaveURL(/status=at_gate/);
    await expect(table.locator("tbody tr")).toHaveCount(1);
    await expect(first).toBeVisible();
    await expect(page.getByLabel("Ziua", { exact: true })).toHaveValue("2026-11-18");
    await expect(page.getByRole("searchbox", { name: "Căutare" })).toHaveValue("AV-1701");
    await table.evaluate((node) => { node.scrollLeft = node.scrollWidth; });
    await expect(table.getByRole("columnheader", { name: "Produse", exact: true })).toBeInViewport({ ratio: 0.99 });
    await expect(ramp).toBeInViewport({ ratio: 0.99 });
  });
});

test.describe("Dialoguri pe ecran tactil", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test("dialogul de alocare a rampei are acțiuni suficient de mari pentru atingere", async ({ page }) => {
    await page.getByRole("row").filter({ hasText: "AV-1701" }).getByRole("button", { name: "La rampă" }).tap();
    const dialog = page.getByRole("dialog", { name: "AV-1701 trage la rampă" });
    await expect(dialog.getByLabel("Rampa")).toBeFocused();

    const footer = dialog.locator(".modal-footer");
    const cancel = footer.getByRole("button", { name: "Renunță" });
    const confirm = footer.getByRole("button", { name: "La rampă" });
    for (const action of [cancel, confirm]) {
      await expect(action).toBeInViewport({ ratio: 0.99 });
      expect((await action.boundingBox()).height).toBeGreaterThanOrEqual(44);
    }
    await cancel.tap();
    await expect(dialog).toBeHidden();
  });
});

test("meniul cu toate paginile pe mobil", async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 });
  await expect(page.locator(".shell-sections")).toBeHidden();
  await page.locator(".shell-picker").click();

  const menu = page.locator("#switcher");
  await expect(menu).toBeVisible();
  await expect(menu.getByRole("link", { name: "Locații" })).toBeVisible();
  await page.mouse.move(0, 0);
  await expect(page).toHaveScreenshot("navigare-mobil.png");

  await menu.getByRole("link", { name: "Locații" }).click();
  await expect(page.getByRole("heading", { level: 1, name: "Locații" })).toBeVisible();
  await page.getByRole("button", { name: /A-01-01/ }).click();
  const dialog = page.getByRole("dialog", { name: "Raftul A-01-01" });
  await expect(dialog.getByLabel("Motivul blocării")).toBeVisible();
  await expect(dialog.getByRole("button", { name: "Închide" })).toBeFocused();
  await dialog.getByRole("button", { name: "Închide" }).click();
  await expect(dialog).toBeHidden();
});

test("tabul activ rămâne la vedere când se schimbă lățimea ferestrei", async ({ page }) => {
  await page.setViewportSize({ width: 844, height: 390 });
  await page.goto("/history?date=2026-11-15");

  const tabs = page.locator("#tabbar");
  const history = tabs.getByRole("link", { name: "Istoric", exact: true });
  await expect(history).toHaveAttribute("aria-current", "page");
  await expect(history).toBeInViewport({ ratio: 0.99 });

  await page.setViewportSize({ width: 390, height: 844 });
  await expect(history).toBeInViewport({ ratio: 0.99 });

  await page.getByRole("button", { name: "Transport", exact: true }).click();
  await page.locator("#switcher").getByRole("link", { name: "Planificare", exact: true }).click();
  await expect(tabs.getByRole("link", { name: "Planificare", exact: true })).toHaveAttribute("aria-current", "page");
  await page.goBack();
  await expect(history).toHaveAttribute("aria-current", "page");
  await expect(history).toBeInViewport({ ratio: 0.99 });

  await page.setViewportSize({ width: 844, height: 390 });
  await expect(history).toBeInViewport({ ratio: 0.99 });
});

test.describe("Comenzi pe telefon", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test("comanda, clientul și destinația se văd lângă acțiunea pentru foi", async ({ page }) => {
    await page.goto("/orders?date=2026-11-18");
    const table = page.getByRole("region", { name: "Tabel comenzi" });
    const first = table.locator("tbody tr").first();
    const labels = first.getByRole("link", { name: "Foi colete pentru EXP-V052" });
    const identity = first.locator(".list-identity-detail");
    await expect(table.getByRole("columnheader", { name: "Comandă", exact: true })).toBeVisible();
    await expect(table.getByRole("columnheader", { name: "Client", exact: true })).toHaveCount(0);
    await expect(identity.getByText("Ambalaje Central SRL")).toBeInViewport({ ratio: 0.99 });
    await expect(identity.getByText("Cluj-Napoca, CJ")).toBeInViewport({ ratio: 0.99 });
    await expect(labels).toBeInViewport({ ratio: 0.99 });
    await expect(labels).toHaveAttribute("href", "/labels?parcel=EXP-V052-01");
    await expect(page).toHaveScreenshot("comenzi-mobil.png");

    await table.evaluate((element) => { element.scrollLeft = element.scrollWidth; });
    await expect(table.getByRole("columnheader", { name: "Transport", exact: true })).toBeInViewport({ ratio: 0.99 });
    await expect(labels).toBeInViewport({ ratio: 0.99 });
    expect(await page.locator("#content").evaluate((element) => element.scrollWidth - element.clientWidth)).toBe(0);
  });
});

test("lista expedierilor și acțiunile ei pe mobil", async ({ page }) => {
  await page.goto("/shipments");
  const table = page.getByRole("region", { name: "Tabel expedieri" });
  const rows = table.locator("tbody tr");
  await expect(rows).toHaveCount(50);
  await expect(page).toHaveScreenshot("expedieri-desktop.png");

  const header = table.getByRole("columnheader", { name: "Comanda" });
  const top = (await header.boundingBox()).y;
  await table.evaluate((el) => { el.scrollTop = 160; });
  expect(await table.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
  expect((await header.boundingBox()).y).toBe(top);

  await page.getByRole("link", { name: "Pagina următoare" }).click();
  await expect(rows).toHaveCount(2);

  await page.setViewportSize({ width: 390, height: 844 });
  await page.goto("/shipments");
  const filters = page.getByRole("form", { name: "Filtre pentru expedieri" });
  const state = filters.getByLabel("Stare", { exact: true });
  const card = rows.filter({ hasText: "EXP-V052" }).locator(".list-identity-detail");
  await expect(state.locator("option:checked")).toHaveText("Toate · 52");
  await expect(page.getByRole("navigation", { name: "Stările expedierilor" })).toBeHidden();
  await expect(card.getByText("Ambalaje Central SRL")).toBeInViewport({ ratio: 0.99 });
  await expect(card.getByText("Cluj-Napoca, CJ")).toBeInViewport({ ratio: 0.99 });
  await expect(card.getByText("De expediat", { exact: true })).toBeInViewport({ ratio: 0.99 });
  await expect(page).toHaveScreenshot("expedieri-mobil.png");

  await page.goto("/shipments?status=ready&carrier=curier&q=EXP-V052");
  await expect(rows).toHaveCount(1);
  await expect(state).toHaveValue("ready");
  await state.selectOption("booked");
  await expect(state).toHaveValue("booked");
  await expect(filters.getByRole("searchbox")).toHaveValue("EXP-V052");
  await expect(filters.getByLabel("Transportator")).toHaveValue("curier");
  await expect(table.getByText("Nicio expediere pentru filtrele alese.")).toBeVisible();
  await state.selectOption("ready");
  await expect(rows.filter({ hasText: "EXP-V052" })).toHaveCount(1);
  await page.getByRole("link", { name: "Resetează filtrele" }).click();
  await expect(page).toHaveURL(/\/shipments\?status=ready$/);

  const row = rows.filter({ hasText: "EXP-V052" });
  const more = row.getByRole("button", { name: "Mai mult pentru EXP-V052" });
  await expect(more).toBeVisible();
  const left = (await more.boundingBox()).x;
  await table.evaluate((el) => { el.scrollLeft = 160; });
  expect(await table.evaluate((el) => el.scrollLeft)).toBeGreaterThan(0);
  expect((await more.boundingBox()).x).toBe(left);
  await more.click();
  await row.getByRole("button", { name: "Pașii expedierii" }).click();
  const events = page.getByRole("dialog", { name: "Pașii expedierii EXP-V052" });
  await expect(events).toBeVisible();
  await events.getByRole("button", { name: "Închide" }).click();
  await expect(events).toBeHidden();

  await row.getByRole("button", { name: "AWB", exact: true }).click();
  await expect(page.getByRole("dialog", { name: "AWB pentru EXP-V052" }).getByLabel("AWB-ul de la transportator")).toBeFocused();
});

test.describe("Aviz recepționat pe telefon", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test("detaliile recepției se deschid din Sosiri și pot afișa doar diferențele", async ({ page }) => {
    await page.goto("/inbound?date=2026-11-20&q=AV-NC01");
    await page.getByRole("link", { name: "Detalii recepție AV-NC01", exact: true }).tap();
    await expect(page.getByRole("heading", { level: 1, name: "Recepție AV-NC01" })).toBeVisible();
    const table = page.getByRole("region", { name: "Produsele avizului" });
    const lines = table.locator("tbody").getByRole("row");
    const quantitySummary = table.locator('[data-line="NC-01"] .receipt-product-summary');
    const filter = page.getByRole("switch", { name: "Doar diferențele" });
    const shown = page.getByRole("status", { name: "Produse afișate" });
    await expect(shown).toHaveText("3");
    await expect(lines).toHaveCount(3);
    await expect(quantitySummary.getByText("48 KG", { exact: true })).toBeInViewport();
    await expect(quantitySummary.getByText("44,5 KG", { exact: true })).toBeInViewport();
    await expect(quantitySummary.getByText("1,5 KG", { exact: true })).toBeInViewport();
    await expect(quantitySummary.getByText("lipsă 3,5 KG, deteriorat 1,5 KG")).toBeInViewport();
    expect(await table.evaluate((element) => element.scrollWidth - element.clientWidth)).toBe(0);

    await filter.check();
    await expect(shown).toHaveText("2");
    await expect(lines).toHaveCount(2);
    await expect(table.getByText("Bandă de sigilare", { exact: true })).toBeHidden();
    await expect(page).toHaveScreenshot("receptie-detalii-mobil.png");
    await filter.uncheck();
    await expect(lines).toHaveCount(3);
    await expect(table.getByText("Bandă de sigilare", { exact: true })).toBeVisible();

    await page.setViewportSize({ width: 900, height: 1024 });
    await expect(table.getByRole("columnheader", { name: "Diferență", exact: true })).toBeVisible();
    await expect(table.getByRole("columnheader")).toHaveCount(7);
    await expect(page.getByRole("button", { name: "Confirmă recepția", exact: true })).toHaveCount(0);
  });
});

test.describe("Recepție pe telefon", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test("recepția sare între diferențe și ține confirmarea la vedere", async ({ page }) => {
    await page.goto("/inbound?date=2026-11-19");
    await page.getByRole("row", { name: /AV-TAB-01/ }).getByRole("link", { name: "Recepție" }).tap();
    const form = page.locator('[data-ref="receive-form"]');
    const first = form.getByRole("spinbutton", { name: "Primit: Bandă adezivă 01" });
    const damaged = form.getByRole("spinbutton", { name: "Deteriorat: Bandă adezivă 01" });
    const last = form.getByRole("spinbutton", { name: "Primit: Folie stretch 18" });
    const firstRow = form.locator('[data-line="AMB-T01"]');
    const lastRow = form.locator('[data-line="AMB-T18"]');
    const differences = form.getByRole("button", { name: "Vezi diferențele", exact: true });
    const confirm = form.getByRole("button", { name: "Confirmă recepția", exact: true });
    await expect(differences).toBeHidden();
    expect((await first.boundingBox()).height).toBeGreaterThanOrEqual(44);
    expect((await first.boundingBox()).y).toBe((await damaged.boundingBox()).y);
    expect(await page.locator("#content").evaluate((element) => element.scrollWidth - element.clientWidth)).toBe(0);

    await first.fill("46");
    await damaged.fill("2");
    await expect(firstRow.getByText("lipsă 2 BUC, deteriorat 2 BUC")).toBeVisible();
    await expect(form.getByRole("status")).toHaveText("1 produs cu diferențe");
    await expect(differences).toBeInViewport();
    await expect(page).toHaveScreenshot("receptie-mobil.png");

    await last.fill("47.875");
    await expect(form.getByRole("status")).toHaveText("2 produse cu diferențe");
    await differences.tap();
    await expect(firstRow).toBeFocused();
    await expect(firstRow.getByText("lipsă 2 BUC, deteriorat 2 BUC")).toBeInViewport();
    await differences.tap();
    await expect(lastRow).toBeFocused();
    await expect(lastRow.getByText("lipsă 0,125 BUC", { exact: true })).toBeInViewport();

    await last.tap();
    await showKeyboard(page, 385);
    const action = await confirm.boundingBox();
    expect(action.y + action.height).toBeLessThanOrEqual(401);
    const field = await last.boundingBox();
    expect(field.y + field.height).toBeLessThan(action.y);
    await expect(last).toBeFocused();
  });
});

test.describe("Cantități pe tabletă", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("recepția cu multe produse", async ({ page }) => {
    await page.goto("/inbound?date=2026-11-19");
    await page.getByRole("row", { name: /AV-TAB-01/ }).getByRole("link", { name: "Recepție" }).tap();
    const form = page.locator('[data-ref="receive-form"]');
    await expect(form.getByRole("status")).toHaveText("Totul a venit cum s-a anunțat.");
    const received = form.getByRole("spinbutton", { name: "Primit: Bandă adezivă 01" });
    await expect(received).toHaveAttribute("inputmode", "decimal");
    expect((await received.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await received.tap();
    await received.fill("46");
    await page.keyboard.press("Tab");
    const damaged = form.getByRole("spinbutton", { name: "Deteriorat: Bandă adezivă 01" });
    await expect(damaged).toBeFocused();
    await damaged.fill("2");
    await expect(form.getByText("lipsă 2 BUC, deteriorat 2 BUC")).toBeVisible();
    await expect(page).toHaveScreenshot("receptie-tableta.png");

    const last = form.getByRole("spinbutton", { name: "Primit: Folie stretch 18" });
    await last.tap();
    await showKeyboard(page);
    const confirm = form.getByRole("button", { name: "Confirmă recepția" });
    const action = await confirm.boundingBox();
    expect(action.y + action.height).toBeLessThanOrEqual(586);
    const field = await last.boundingBox();
    expect(field.y + field.height).toBeLessThan(action.y);
    await expect(last).toBeFocused();
  });

  test("culegerea cu confirmarea la vedere", async ({ page }) => {
    await page.goto("/warehouse/picking");
    const row = page.getByRole("row", { name: /CMD-TAB-01/ });
    await row.getByRole("button", { name: "Culeasă" }).tap();
    const dialog = page.getByRole("dialog", { name: "Culegerea comenzii CMD-TAB-01" });
    const first = dialog.getByRole("spinbutton", { name: "Cules: Bandă adezivă 01, raft A-01-01" });
    await expect(first).toBeFocused();
    await first.fill("2.5");
    await page.keyboard.press("Tab");
    const second = dialog.getByRole("spinbutton", { name: "Cules: Cutii carton 02, raft A-01-01" });
    await expect(second).toBeFocused();
    await expect(page).toHaveScreenshot("culegere-tableta.png");

    await showKeyboard(page);
    const confirm = dialog.getByRole("button", { name: "Culeasă" });
    const initial = await confirm.boundingBox();
    expect(initial.y + initial.height).toBeLessThanOrEqual(586);
    await dialog.locator(".modal-body").evaluate((el) => { el.scrollTop = el.scrollHeight; });
    await expect(dialog.getByText("Lipsă stoc · 5 BUC")).toBeInViewport();
    expect(await confirm.boundingBox()).toEqual(initial);
  });

  test("depozitarea cu lista derulabilă și câmpuri pentru touch", async ({ page }) => {
    await page.goto("/warehouse/putaway");
    const table = page.getByRole("region", { name: "Tabel depozitare" });
    const row = table.getByRole("row", { name: /AMB-D01/ });
    const action = row.getByRole("button", { name: "Depozitează" });
    const header = table.getByRole("columnheader", { name: "Produs" });
    expect((await action.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await expect(page).toHaveScreenshot("depozitare-tableta.png");

    const top = (await header.boundingBox()).y;
    await table.evaluate((el) => { el.scrollTop = 180; });
    expect(await table.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
    expect((await header.boundingBox()).y).toBe(top);
    await table.evaluate((el) => { el.scrollTop = 0; });

    await action.tap();
    const dialog = page.getByRole("dialog", { name: "Depozitezi Cutii carton 01" });
    const location = dialog.getByLabel("Raftul");
    const quantity = dialog.getByRole("spinbutton", { name: "Cantitatea (BUC)" });
    await expect(location).toBeFocused();
    await expect(location).toHaveValue("A-01-01");
    expect((await location.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await expect(quantity).toHaveAttribute("inputmode", "decimal");
    expect((await quantity.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await page.keyboard.press("Tab");
    await expect(quantity).toBeFocused();
    await quantity.fill("24");
    await expect(page).toHaveScreenshot("dialog-depozitare-tableta.png");

    const confirm = dialog.getByRole("button", { name: "Depozitează" });
    const initial = await confirm.boundingBox();
    expect(initial.y + initial.height).toBeGreaterThan(266);
    await showKeyboard(page, 250);
    const footer = await confirm.boundingBox();
    expect(footer.y + footer.height).toBeLessThanOrEqual(266);
    const field = await quantity.boundingBox();
    const body = await dialog.locator(".modal-body").boundingBox();
    expect(field.y).toBeGreaterThanOrEqual(body.y);
    expect(field.y + field.height).toBeLessThanOrEqual(body.y + body.height);
    await expect(quantity).toBeFocused();
    await dialog.getByRole("button", { name: "Renunță" }).tap();
    await expect(dialog).toBeHidden();

    await page.setViewportSize({ width: 390, height: 844 });
    await page.reload();
    await expect(row.getByText("Raft sugerat A-01-01")).toBeInViewport();
    await expect(row.getByText("În recepție de la 19.11 09:01")).toBeInViewport();
    await expect(action).toBeInViewport();
    expect(await table.evaluate((el) => el.scrollWidth)).toBe(await table.evaluate((el) => el.clientWidth));
  });
});

test.describe("Încărcare pe tabletă și telefon", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("încărcarea afișează progresul, ordinea opririlor și lipsurile", async ({ page }) => {
    await page.goto("/warehouse/loading?date=2026-11-19");
    await expect(page.getByRole("progressbar", { name: "Încărcături confirmate" })).toHaveAttribute("aria-valuetext", "1 din 3 încărcate");
    const date = page.getByLabel("Planul din");
    expect((await date.boundingBox()).height).toBeGreaterThanOrEqual(44);

    const truck = page.getByRole("region", { name: "B 42 LOG", exact: true });
    const table = truck.getByRole("region", { name: "Comenzi pentru B 42 LOG" });
    const first = table.getByRole("row").nth(1);
    await expect(first.getByRole("cell").nth(0)).toHaveText("1");
    await expect(first.getByRole("cell").nth(1)).toHaveText("12");
    await expect(first.getByText("INC-V12", { exact: true })).toBeVisible();
    const confirm = truck.getByRole("button", { name: "Confirmă încărcarea pentru B 42 LOG" });
    await expect(confirm).toBeEnabled();
    expect((await confirm.boundingBox()).height).toBeGreaterThanOrEqual(44);

    const waiting = page.getByRole("region", { name: "Platformă curierat", exact: true });
    await expect(waiting.getByRole("button")).toBeDisabled();
    await expect(waiting.getByText("O comandă de cules")).toBeVisible();
    await expect(waiting.getByText("O comandă cu lipsuri")).toBeVisible();
    await expect(waiting.getByRole("row", { name: /CMD-TAB-01/ }).getByText("Lipsuri la culegere")).toBeVisible();

    const loaded = page.getByRole("region", { name: "Curier", exact: true });
    await expect(loaded.getByText("Încărcată", { exact: true })).toBeVisible();
    await expect(loaded.getByText("la 19.11 10:30, Ana Popescu")).toBeVisible();
    await expect(page).toHaveScreenshot("incarcare-tableta.png");

    const header = table.getByRole("columnheader", { name: "Ordine", exact: true });
    const top = (await header.boundingBox()).y;
    await table.evaluate((el) => { el.scrollTop = 130; });
    expect(await table.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
    expect((await header.boundingBox()).y).toBe(top);
    await table.evaluate((el) => { el.scrollTop = 0; });

    await page.setViewportSize({ width: 390, height: 844 });
    await expect(first.getByText("Oprirea 12")).toBeInViewport();
    await expect(first.getByText("2 colete")).toBeInViewport();
    await expect(first.locator(".load-order-summary").getByText("Distribuție Nord SRL", { exact: true })).toBeInViewport();
    await expect(confirm).toBeInViewport();
    expect(await table.evaluate((el) => el.scrollWidth)).toBe(await table.evaluate((el) => el.clientWidth));
    const picker = page.getByLabel("Încărcătură", { exact: true });
    await expect(picker.locator("option:checked")).toHaveText("B 42 LOG · Gata de încărcare");
    expect((await picker.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await expect(page).toHaveScreenshot("incarcare-mobil.png");

    const action = await confirm.boundingBox();
    await table.evaluate((el) => { el.scrollTop = el.scrollHeight; });
    const last = table.getByRole("row").last();
    await expect(last.getByText("Oprirea 1", { exact: true })).toBeInViewport();
    expect(await confirm.boundingBox()).toEqual(action);
    await expect(header).toBeInViewport();

    await picker.selectOption("platforma");
    await expect(truck).toBeHidden();
    await expect(waiting.getByText("O comandă de cules")).toBeVisible();
    await expect(waiting.getByRole("button")).toBeDisabled();
    await expect(page).toHaveURL(/load=platforma/);
    await page.reload();
    await expect(picker).toHaveValue("platforma");
    await expect(waiting).toBeVisible();

    await picker.selectOption("curier");
    await expect(loaded.getByText("Încărcată", { exact: true })).toBeVisible();
    await expect(loaded.getByRole("button")).toHaveCount(0);
    await date.fill("2026-11-17");
    await expect(page.getByText("Planul din 17.11.2026 nu e confirmat", { exact: false })).toBeVisible();
  });
});

test.describe("Culegere pe telefon", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test("culegerea arată lipsurile și lasă confirmarea la vedere pe telefon", async ({ page }) => {
    await page.goto("/warehouse/picking");
    const table = page.getByRole("region", { name: "Liste de cules" });
    const order = table.getByRole("row", { name: /CMD-TAB-01/ });
    const open = order.getByRole("button", { name: "Deschide lista", exact: true });
    await expect(order.locator(".pick-summary").getByText("Distribuție Nord SRL", { exact: true })).toBeInViewport();
    await expect(order.getByText("15 poziții", { exact: true })).toBeInViewport();
    await expect(order.getByText("1 fără stoc", { exact: true })).toBeInViewport();
    expect(await table.evaluate((element) => element.scrollWidth - element.clientWidth)).toBe(0);
    await expect(page).toHaveScreenshot("culegere-mobil.png");

    await open.tap();
    const dialog = page.getByRole("dialog", { name: "Culegerea comenzii CMD-TAB-01" });
    const first = dialog.getByRole("spinbutton", { name: "Cules: Bandă adezivă 01, raft A-01-01" });
    const second = dialog.getByRole("spinbutton", { name: "Cules: Cutii carton 02, raft A-01-01" });
    const confirm = dialog.getByRole("button", { name: "Culeasă", exact: true });
    await expect(first).toBeFocused();
    await expect(first).toHaveValue("3");
    expect((await first.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await first.fill("2.5");
    await page.keyboard.press("Tab");
    await expect(second).toBeFocused();
    await expect(page).toHaveScreenshot("dialog-culegere-mobil.png");

    await showKeyboard(page, 335);
    const footer = await confirm.boundingBox();
    expect(footer.y + footer.height).toBeLessThanOrEqual(351);
    await dialog.locator(".modal-body").evaluate((element) => { element.scrollTop = element.scrollHeight; });
    await expect(dialog.getByText("Lipsă stoc · 5 BUC")).toBeInViewport();
    expect(await confirm.boundingBox()).toEqual(footer);

    await dialog.getByRole("button", { name: "Renunță" }).tap();
    await expect(dialog).toBeHidden();
    await expect(open).toBeFocused();
  });
});

test.describe("Depozitare pe telefon", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test("depozitarea găsește produsul și păstrează acțiunea vizibilă deasupra tastaturii", async ({ page }) => {
    await page.goto("/warehouse/putaway");
    const table = page.getByRole("region", { name: "Tabel depozitare" });
    const filters = page.getByRole("form", { name: "Filtre pentru depozitare" });
    const query = filters.getByRole("searchbox");
    const row = table.getByRole("row", { name: /AMB-D01/ });
    const action = row.getByRole("button", { name: /Depozitează/ });
    await expect(row.getByText("Disponibil 48 BUC", { exact: true })).toBeInViewport();
    await expect(row.getByText("Raft sugerat A-01-01", { exact: true })).toBeInViewport();
    await expect(action).toBeInViewport();
    expect(await table.evaluate((element) => element.scrollWidth - element.clientWidth)).toBe(0);
    await expect(page).toHaveScreenshot("depozitare-mobil.png");

    await query.fill("cutii carton 01");
    await filters.getByRole("button", { name: "Caută", exact: true }).tap();
    await expect(table.locator("tbody tr[data-product]")).toHaveCount(1);
    await expect(row).toBeVisible();
    await expect(page.getByText("1 din 24 produse de depozitat")).toBeVisible();
    await action.tap();

    const dialog = page.getByRole("dialog", { name: "Depozitezi Cutii carton 01" });
    const location = dialog.getByLabel("Raftul");
    const confirm = dialog.getByRole("button", { name: "Depozitează", exact: true });
    await expect(location).toBeFocused();
    await expect(location).toHaveValue("A-01-01");
    await showKeyboard(page, 335);
    expect((await confirm.boundingBox()).y + (await confirm.boundingBox()).height).toBeLessThanOrEqual(351);

    await dialog.getByRole("button", { name: "Renunță" }).tap();
    await expect(dialog).toBeHidden();
    await expect(action).toBeFocused();

    await page.goto("/warehouse?q=AMB-D01");
    await page.getByRole("link", { name: "În recepție 48", exact: true }).tap();
    await expect(page).toHaveURL(/\/warehouse\/putaway\?q=AMB-D01$/);
    await expect(query).toHaveValue("AMB-D01");
    await expect(table.locator("tbody tr[data-product]")).toHaveCount(1);
    await expect(row).toBeVisible();
  });
});

test.describe("Stoc pe telefon", () => {
  test.use({ viewport: { width: 390, height: 844 }, hasTouch: true, isMobile: true });

  test("stocul arată totalul și deschide raftul fără derulare laterală", async ({ page }) => {
    await page.goto("/warehouse?q=AMB-S");
    const table = page.getByRole("region", { name: "Tabel stoc" });
    const filters = page.getByRole("form", { name: "Filtre pentru stoc" });
    const product = table.getByRole("row").filter({ hasText: "AMB-S22" });
    const rack = product.getByRole("link", { name: "A-02-2 72", exact: true });
    await expect(table.getByRole("columnheader", { name: "Produs", exact: true })).toBeVisible();
    await product.scrollIntoViewIfNeeded();
    await expect(product.getByText("Separatoare carton", { exact: true })).toBeInViewport({ ratio: 0.99 });
    await expect(product.getByRole("cell", { name: "92 BUC", exact: true })).toBeInViewport({ ratio: 0.99 });
    await expect(rack).toBeInViewport({ ratio: 0.99 });
    await expect(product.getByRole("link", { name: "B-02-1 20", exact: true })).toBeInViewport({ ratio: 0.99 });
    expect(await table.evaluate((element) => element.scrollWidth - element.clientWidth)).toBe(0);
    await expect(page).toHaveScreenshot("stoc-mobil.png");

    await rack.tap();
    await expect(page).toHaveURL(/\/warehouse\/locations\?q=A-02-2$/);
    await expect(page.getByRole("button", { name: /Detalii raft A-02-2/ })).toBeVisible();
    await page.goBack();
    const query = filters.getByRole("searchbox");
    await expect(query).toHaveValue("AMB-S");

    await query.fill("AMB-D01");
    await filters.getByRole("button", { name: "Caută", exact: true }).tap();
    const waiting = table.getByRole("row").filter({ hasText: "AMB-D01" });
    await expect(waiting.getByRole("link", { name: "În recepție 48", exact: true })).toHaveAttribute("href", "/warehouse/putaway?q=AMB-D01");
    await expect(waiting.getByRole("cell", { name: "48 BUC", exact: true })).toBeVisible();
    await expect(waiting.getByText("Pe rafturi", { exact: true })).toBeHidden();

    await query.fill("nu-exista");
    await filters.getByRole("button", { name: "Caută", exact: true }).tap();
    await expect(table.getByText("Niciun produs pentru căutarea aleasă.")).toBeVisible();
  });
});

test.describe("Locații pe tabletă și telefon", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("harta locațiilor, căutarea și detaliile raftului", async ({ page }) => {
    await page.goto("/warehouse/locations");
    const aisle = page.getByRole("region", { name: "Rafturi din rândul B" });
    const blocked = aisle.getByRole("button", { name: "Detalii raft B-03-2, blocată" });
    await expect(blocked.getByText("Inventar în curs")).toBeInViewport();
    expect((await blocked.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await expect(page).toHaveScreenshot("locatii-tableta.png");

    const last = aisle.getByRole("button", { name: /Detalii raft B-08-2/ });
    await expect(last).not.toBeInViewport();
    await aisle.evaluate((el) => { el.scrollLeft = el.scrollWidth; });
    await expect(last).toBeInViewport();

    await page.setViewportSize({ width: 390, height: 844 });
    const query = page.getByRole("searchbox", { name: "Căutare" });
    await query.fill("folie de protectie");
    await page.getByRole("button", { name: "Caută", exact: true }).tap();
    const results = page.getByRole("region", { name: "O locație găsită" });
    const result = results.getByRole("button");
    await expect(result).toHaveCount(1);
    await expect(result.getByText("Folie de protecție")).toBeVisible();
    await expect(result.getByText("12,5 KG", { exact: false })).toBeVisible();
    await result.tap();

    const detail = page.getByRole("dialog", { name: "Raftul B-03-2" });
    const close = detail.getByRole("button", { name: "Închide" });
    await expect(close).toBeFocused();
    await expect(detail.getByText("Inventar în curs")).toBeVisible();
    const stock = detail.getByRole("list", { name: "Produse în raft" });
    await expect(stock.getByRole("listitem")).toHaveCount(2);
    await expect(stock.getByText("Cutii carton întărit")).toBeVisible();
    await expect(detail.getByRole("button", { name: "Deblochează raftul" })).toBeVisible();
    await expect(page).toHaveScreenshot("locatii-detalii-mobil.png");
    await page.keyboard.press("Escape");
    await expect(detail).toBeHidden();
    await expect(result).toBeFocused();

    await query.fill("b-08-2");
    await page.getByRole("button", { name: "Caută", exact: true }).tap();
    await results.getByRole("button", { name: "Detalii raft B-08-2, liberă" }).tap();
    const editor = page.getByRole("dialog", { name: "Raftul B-08-2" });
    const reason = editor.getByLabel("Motivul blocării");
    await expect(reason).toBeVisible();
    await expect(reason).not.toBeFocused();
    await reason.fill("Control vizual");
    await editor.getByRole("button", { name: "Blochează raftul" }).tap();
    const changed = results.getByRole("button", { name: "Detalii raft B-08-2, blocată" });
    await expect(changed.getByText("Control vizual")).toBeVisible();
    await changed.tap();
    await editor.getByRole("button", { name: "Deblochează raftul" }).tap();
    await expect(results.getByRole("button", { name: "Detalii raft B-08-2, liberă" })).toBeVisible();
    await page.getByRole("link", { name: "Resetează căutarea" }).tap();
    await expect(aisle).toBeVisible();
  });
});

test.describe("Registrul de stoc pe tabletă și telefon", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("mișcările arată traseul și păstrează ziua la filtrare", async ({ page }) => {
    await page.goto("/warehouse/moves?date=2026-11-19");
    const table = page.getByRole("region", { name: "Tabel mișcări" });
    const entries = table.locator("tbody tr");
    const first = entries.first();
    await expect(entries).toHaveCount(28);
    await expect(first.getByText("Încărcare", { exact: true })).toBeVisible();
    await expect(first.getByText("12,5 KG")).toBeVisible();
    await expect(table.getByRole("columnheader", { name: "Traseu" })).toBeVisible();
    await expect(page).toHaveScreenshot("miscari-tableta.png");

    const header = table.getByRole("columnheader", { name: "Produs" });
    const top = (await header.boundingBox()).y;
    await table.evaluate((el) => { el.scrollTop = 160; });
    expect(await table.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
    expect((await header.boundingBox()).y).toBe(top);
    await table.evaluate((el) => { el.scrollTop = 0; });

    await page.setViewportSize({ width: 390, height: 844 });
    const product = first.getByRole("cell").nth(1);
    await expect(product.getByText("Expediere → Încărcată")).toBeInViewport();
    await expect(product.getByText("CMD-M07")).toBeInViewport();
    await expect(product.getByText("Ion Ionescu")).toBeInViewport();
    expect(await table.evaluate((el) => el.scrollWidth)).toBe(await table.evaluate((el) => el.clientWidth));
    await expect(page).toHaveScreenshot("miscari-mobil.png");

    const query = page.getByRole("searchbox", { name: "Căutare" });
    await query.fill("cmdm07");
    await query.press("Enter");
    await expect(entries).toHaveCount(2);
    const kind = page.getByLabel("Tip de mișcare");
    await kind.selectOption("dispatch");
    await expect(entries).toHaveCount(1);
    await expect(first.getByText("Încărcare", { exact: true })).toBeVisible();
    await expect(page.getByText("1 din 28 afișate")).toBeVisible();

    await page.getByLabel("Ziua").fill("2026-11-17");
    await expect(page.getByText("Nicio mișcare de stoc în ziua aleasă.")).toBeVisible();
    await expect(query).toHaveValue("cmdm07");
    await expect(kind).toHaveValue("dispatch");
    await page.getByRole("link", { name: "Resetează filtrele" }).tap();
    await expect(page).toHaveURL(/\/warehouse\/moves\?date=2026-11-17$/);
    await expect(query).toHaveValue("");
    await expect(kind).toHaveValue("");
  });
});

test.describe("Neconformități pe tabletă și telefon", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("neconformitățile păstrează avizul și diferențele lângă rezolvare", async ({ page }) => {
    await page.goto("/inbound/issues");
    const table = page.getByRole("region", { name: "Tabel neconformități" });
    const row = table.getByRole("row").filter({ has: page.getByRole("link", { name: "AV-NC01", exact: true }) });
    await expect(table.getByRole("row").nth(1)).toHaveText(/AV-NC01/);
    await expect(row.getByText("lipsă 3,5 KG, deteriorat 1,5 KG")).toBeVisible();
    await expect(row.getByText("în plus 3 BUC")).toBeVisible();
    await expect(page).toHaveScreenshot("neconformitati-tableta.png");

    const header = table.getByRole("columnheader", { name: "Aviz și furnizor" });
    const top = (await header.boundingBox()).y;
    await table.evaluate((el) => { el.scrollTop = 160; });
    expect(await table.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
    expect((await header.boundingBox()).y).toBe(top);

    await page.setViewportSize({ width: 390, height: 844 });
    const query = page.getByRole("searchbox", { name: "Căutare" });
    await query.fill("folie de protectie");
    await query.press("Enter");
    await expect(table.locator("tbody tr")).toHaveCount(1);
    await expect(row.getByText("Paleți returnabili")).toBeInViewport();
    expect(await table.evaluate((el) => el.scrollWidth)).toBe(await table.evaluate((el) => el.clientWidth));
    const edit = row.getByRole("button", { name: "Rezolvă avizul AV-NC01" });
    expect((await edit.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await edit.tap();

    const dialog = page.getByRole("dialog", { name: "Rezolvă avizul AV-NC01" });
    const note = dialog.getByLabel("Cum s-a rezolvat");
    const save = dialog.getByRole("button", { name: "Salvează rezolvarea" });
    await expect(note).toBeFocused();
    await expect(dialog.getByText("Ambalaje Central SRL")).toBeVisible();
    await expect(dialog.getByText("lipsă 3,5 KG, deteriorat 1,5 KG")).toBeVisible();
    await expect(dialog.getByText("în plus 3 BUC")).toBeVisible();
    await note.fill("Furnizorul trimite cantitatea lipsă.");
    await expect(page).toHaveScreenshot("neconformitati-rezolvare-mobil.png");

    const original = await save.boundingBox();
    expect(original.y + original.height).toBeGreaterThan(316);
    await showKeyboard(page, 300);
    const footer = await save.boundingBox();
    expect(footer.y + footer.height).toBeLessThanOrEqual(316);
    const field = await note.boundingBox();
    const body = await dialog.locator(".modal-body").boundingBox();
    expect(field.y).toBeGreaterThanOrEqual(body.y);
    expect(field.y + field.height).toBeLessThanOrEqual(body.y + body.height);
    await page.keyboard.press("Escape");
    await expect(dialog).toBeHidden();
    await expect(edit).toBeFocused();
    await page.getByRole("link", { name: "Resetează căutarea" }).tap();
    await expect(table.locator("tbody tr")).toHaveCount(14);
  });
});

test.describe("Programul rampelor pe tabletă și telefon", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("rampele separă programările suprapuse și deschid avizul ales", async ({ page }) => {
    await page.goto("/inbound/docks?date=2026-11-16");
    const schedule = page.getByRole("region", { name: "Programul rampelor" });
    const firstDock = schedule.getByRole("region", { name: "Rampa 1", exact: true });
    const first = firstDock.getByRole("link", { name: /AV-RP01/ });
    const second = firstDock.getByRole("link", { name: /AV-RP02/ });
    await expect(first).toHaveAccessibleName(/07:00–08:30.*Întârzie/);
    await expect(second).toHaveAccessibleName(/07:45–09:15.*La poartă/);
    const a = await first.boundingBox();
    const b = await second.boundingBox();
    expect(a.x + a.width).toBeGreaterThan(b.x);
    expect(a.y + a.height).toBeLessThanOrEqual(b.y);
    await expect(schedule.getByRole("region", { name: "Rampa 4" }).getByText("Nicio programare.")).toBeVisible();
    await expect(page).toHaveScreenshot("rampe-tableta.png");

    const label = firstDock.getByRole("heading");
    const left = (await label.boundingBox()).x;
    const afternoon = schedule.getByRole("link", { name: /AV-RP06/ });
    await expect(afternoon).not.toBeInViewport();
    await schedule.evaluate((el) => { el.scrollLeft = el.scrollWidth; });
    await expect(afternoon).toBeInViewport();
    expect((await label.boundingBox()).x).toBe(left);
    await schedule.evaluate((el) => { el.scrollLeft = 0; });

    await page.setViewportSize({ width: 390, height: 844 });
    await expect(second.getByText("07:45–09:15")).toBeInViewport();
    await expect(second.getByText("La poartă")).toBeInViewport();
    expect((await second.boundingBox()).height).toBeGreaterThanOrEqual(44);
    expect(await schedule.evaluate((el) => el.scrollWidth)).toBe(await schedule.evaluate((el) => el.clientWidth));
    await expect(page).toHaveScreenshot("rampe-mobil.png");

    const date = page.getByLabel("Ziua", { exact: true });
    await date.fill("2026-11-15");
    await expect(schedule.getByText("Nicio programare.")).toHaveCount(4);
    await date.fill("2026-11-16");
    await second.tap();
    await expect(page.getByRole("heading", { level: 1, name: "Sosiri" })).toBeVisible();
    await expect(page.getByRole("row", { name: /AV-RP02/ })).toBeVisible();
    await expect(page.getByRole("row", { name: /AV-RP01/ })).toHaveCount(0);
  });
});

test.describe("Istoric pe tabletă și telefon", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("istoricul păstrează contextul operațiunilor și filtrele între pagini", async ({ page }) => {
    await page.goto("/history?date=2026-11-15");
    const table = page.getByRole("region", { name: "Tabel istoric" });
    const rows = table.locator("tbody tr");
    const first = rows.first();
    await expect(rows).toHaveCount(50);
    await expect(first.getByRole("cell", { name: "AV-I55", exact: true })).toBeVisible();
    await expect(page.getByText("1–50 din 55 de acțiuni")).toBeInViewport();
    await expect(page).toHaveScreenshot("istoric-tableta.png");

    const header = table.getByRole("columnheader", { name: "Acțiune", exact: true });
    const top = (await header.boundingBox()).y;
    await table.evaluate((el) => { el.scrollTop = 200; });
    expect(await table.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
    expect((await header.boundingBox()).y).toBe(top);
    await table.evaluate((el) => { el.scrollTop = 0; });

    await page.setViewportSize({ width: 390, height: 844 });
    await expect(first.getByRole("cell").nth(0)).toHaveText(/Diferențe lămurite.*11:45:00.*Ana Popescu/s);
    await expect(first.getByRole("cell").nth(1)).toHaveText(/AV-I55.*procesul-verbal PV-2026-55/s);
    expect(await table.evaluate((el) => el.scrollWidth)).toBe(await table.evaluate((el) => el.clientWidth));
    const next = page.getByRole("link", { name: "Pagina următoare" });
    await expect(next).toBeInViewport();
    await expect(page).toHaveScreenshot("istoric-mobil.png");

    const query = page.getByRole("searchbox", { name: "Referință" });
    const action = page.getByLabel("Tip de acțiune");
    const day = page.getByLabel("Ziua");
    const search = page.getByRole("button", { name: "Caută", exact: true });
    await query.fill("av-i");
    await search.tap();
    await expect(next).toHaveAttribute("href", /date=2026-11-15.*q=av-i.*page=2/);
    await next.tap();
    await expect(rows).toHaveCount(5);
    await expect(page.getByText("51–55 din 55 de acțiuni")).toBeVisible();
    await expect(query).toHaveValue("av-i");
    await expect(day).toHaveValue("2026-11-15");

    await page.goto("/history?date=2026-11-15&q=av-i&page=2147483647");
    await expect(rows).toHaveCount(5);
    await expect(page.getByRole("navigation", { name: "Paginare" }).locator('[aria-current="page"]')).toHaveText("2");

    await action.selectOption("arrival.received");
    await search.tap();
    await expect(rows).toHaveCount(14);
    await expect(action).toHaveValue("arrival.received");
    await expect(first.getByRole("cell").nth(1)).toHaveText(/AV-I54.*lipsă 3,5 KG.*în plus 3 BUC/s);
    await query.fill("AV-I55");
    await search.tap();
    await expect(page.getByText("Nicio acțiune pentru filtrele alese.")).toBeVisible();

    await page.getByRole("link", { name: "Resetează filtrele" }).tap();
    await expect(page).toHaveURL(/\/history\?date=2026-11-15$/);
    await expect(rows).toHaveCount(50);
    await day.fill("2026-11-14");
    await search.tap();
    await expect(page.getByText("Nicio acțiune în ziua aleasă.")).toBeVisible();
  });
});

const tripsPlan = (() => {
  const depot = { name: "Depozit București", lat: 44.43, lng: 26.10 };
  const stops = [
    ["Ploiești", "Distribuție Nord SRL", 44.94, 26.03],
    ["Câmpina", "Ambalaje Central SRL", 45.13, 25.74],
    ["Sinaia", "Logistica Valea Prahovei SRL", 45.35, 25.55],
    ["Predeal", "Distribuție Montană SRL", 45.50, 25.56],
    ["Brașov", "Depozit Regional Brașov SRL", 45.65, 25.60],
    ["Brașov", "Ambalaje pentru Distribuție și Logistică Transilvania SRL", 45.68, 25.62],
    ["Sfântu Gheorghe", "Distribuție Centrală SRL", 45.86, 25.79],
    ["Târgoviște", "Logistica Vest SRL", 44.93, 25.46],
    ["Pitești", "Ambalaje Argeș SRL", 44.85, 24.87],
    ["Urziceni", "Distribuție Est SRL", 44.72, 26.64],
  ].map(([city, client, lat, lng], index) => ({
    id: "CMD-C" + String(index + 1).padStart(2, "0"), city, client, lat, lng,
    method: "flota", parcels: index === 1 ? 1 : 4, m3: index === 1 ? 0.1 : 0.8,
    county: "PH", km: 86, reason: "", onTheWay: index === 1, detour: index === 1 ? 4 : 0,
  }));
  const trips = [
    { id: "viz-c1", plate: "B 81 CUR", type: "Dubă", destination: "Sfântu Gheorghe", km: 336, minutes: 285, m3: 4.9, capacityM3: 12.4, orders: stops.slice(0, 7) },
    { id: "viz-c2", plate: "B 82 CUR", type: "Dubă", destination: "Pitești", km: 242, minutes: 195, m3: 1.6, capacityM3: 12.4, orders: stops.slice(7, 9) },
    { id: "viz-c3", plate: "B 83 CUR", type: "Autoutilitară", destination: "Urziceni", km: 124, minutes: 115, m3: 0.8, capacityM3: 9.6, orders: stops.slice(9) },
    { id: "viz-c4", plate: "B 84 CUR", type: "Autoutilitară", orders: [] },
    { id: "viz-c5", plate: "B 85 CUR", type: "Dubă", orders: [] },
  ];
  for (const vehicle of trips) {
    vehicle.orders.forEach((order, index) => Object.assign(order, { vehicleId: vehicle.id, stop: index + 1 }));
  }
  const unplanned = { id: "CMD-C11", client: "Distribuție Sud SRL", city: "Giurgiu", county: "GR", lat: 43.93, lng: 25.98, method: "neplanificat", parcels: 2, m3: 0.3, km: 65, reason: "" };
  return {
    depot, orders: [...stops, unplanned], vehicles: trips,
    totals: { neplanificat: { count: 1 }, curier: { count: 4 }, platforma: { count: 2 } },
    settings: { cutoff: "16:00", planningEnd: "19:00", maxRouteKm: 400, carriers: [
      { id: "curier", name: "Curier", color: 1 },
      { id: "platforma", name: "Platformă", color: 2 },
    ] },
  };
})();

async function useTripsPlan(page, plan) {
  await page.route("**/api/plan", (route) => route.fulfill({ json: plan }));
  await page.route("**/api/routes?*", (route) => route.fulfill({ status: 204 }));
  await page.route("https://tile.openstreetmap.org/**", (route) => route.fulfill({ status: 204 }));
}

// Panoul principal: planul și „De rezolvat” de pe ecranul de mai jos
async function useDashboardData(page) {
  const plan = structuredClone(tripsPlan);
  plan.vehicles = plan.vehicles.slice(0, 2);
  plan.vehicles[0].orders = plan.vehicles[0].orders.slice(0, 5);
  plan.vehicles[0].m3 = 3.3;
  plan.tomorrow = [];
  plan.confirmedAt = null;
  plan.byZone = [
    { id: "muntenia", name: "Muntenia", total: 8, flota: 5, curier: 2, neplanificat: 1 },
    { id: "transilvania", name: "Transilvania", total: 3, flota: 2, platforma: 1 },
    { id: "dobrogea", name: "Dobrogea", total: 0 },
  ];
  plan.totals = {
    flota: { count: 7, parcels: 25, m3: 4.9, cost: 560 },
    curier: { count: 2, parcels: 8, m3: 1.6, cost: 56 },
    platforma: { count: 1, parcels: 4, m3: 0.8, cost: 64 },
    neplanificat: { count: 1, parcels: 2, m3: 0.3, cost: 0 },
  };
  await page.route("**/api/plan", (route) => route.fulfill({ json: plan }));
  await page.route("**/api/attention", (route) => route.fulfill({
    json: {
      counts: { critical: 1, warning: 1, info: 1 },
      items: [
        { severity: "critical", severityTitle: "Critic", title: "Diferențe la recepția AV-NC01", detail: "2 produse de verificat", url: "inbound/issues?q=AV-NC01" },
        { severity: "warning", severityTitle: "De azi", title: "O comandă fără transport", detail: "Alocă transportul pentru planul de azi", url: "planning" },
        { severity: "info", severityTitle: "De urmărit", title: "Marfă în zona de recepție", detail: "24 produse de depozitat", url: "warehouse/putaway" },
      ],
    },
  }));
}

test.describe("Panoul principal pe desktop și telefon", () => {
  test.use({ viewport: { width: 1440, height: 900 }, hasTouch: true, isMobile: true });

  test("panoul pune operațiunile urgente la vedere și păstrează focusul la actualizarea orei", async ({ page }) => {
    await useDashboardData(page);
    await page.clock.install({ time: new Date("2026-11-21T15:59:00+02:00") });
    await page.goto("/");

    const attention = page.getByRole("region", { name: "De rezolvat", exact: true });
    const urgent = attention.getByRole("link", { name: /Diferențe la recepția AV-NC01/ });
    const activity = page.getByRole("region", { name: "Activitatea de azi" });
    const planner = activity.getByRole("link", { name: /Comenzi fără transport/ });
    const methods = page.getByRole("region", { name: "Tabel metode de transport" });
    const zones = page.getByRole("region", { name: "Tabel zone" });
    const fleet = page.getByRole("region", { name: "Flota proprie", exact: true });
    await expect(urgent).toBeVisible();
    await expect(planner).toHaveAttribute("href", "/planning");
    await expect(fleet.getByRole("link", { name: "B 81 CUR" })).toHaveAttribute("href", "/vehicles?v=viz-c1");
    // indicatorii zilei: un rând, deasupra widgeturilor
    const tops = await activity.locator(".kpi").evaluateAll((kpis) => kpis.map((kpi) => kpi.getBoundingClientRect().top));
    expect(tops).toHaveLength(4);
    expect(new Set(tops).size).toBe(1);
    const below = (await activity.boundingBox()).y + (await activity.boundingBox()).height;
    expect((await attention.boundingBox()).y).toBeGreaterThan(below);
    await expect(page).toHaveScreenshot("panou-desktop.png");

    await page.setViewportSize({ width: 390, height: 844 });
    expect((await attention.boundingBox()).y).toBeGreaterThan((await activity.boundingBox()).y);
    await expect(urgent).toBeInViewport();
    await expect(methods.getByRole("columnheader", { name: "Colete", exact: true })).toHaveCount(0);
    await expect(methods.getByText("25 de colete", { exact: false }).first()).toBeVisible();
    await expect(zones.getByRole("columnheader")).toHaveCount(2);
    const muntenia = zones.getByRole("row", { name: /Muntenia/ });
    await expect(muntenia.locator(".dash-zone-methods")).toContainText("Neplanificate 1");
    for (const table of [methods, zones]) {
      expect(await table.evaluate((element) => element.scrollWidth - element.clientWidth)).toBe(0);
    }
    await expect(page).toHaveScreenshot("panou-mobil.png");

    const phase = activity.locator('[data-ref="phase"]');
    await expect(phase.getByText("Se primesc comenzi", { exact: true })).toBeVisible();
    await planner.focus();
    await page.clock.runFor(61000);
    await expect(phase.getByText("Planificare", { exact: true })).toBeVisible();
    await expect(planner).toBeFocused();
    await page.clock.setSystemTime(new Date("2026-11-21T19:01:00+02:00"));
    await page.clock.runFor(30000);
    await expect(phase.getByText("Planificarea s-a încheiat", { exact: true })).toBeVisible();
    await expect(phase.getByText("19:00", { exact: true })).toBeVisible();
    await expect(planner).toBeFocused();

    await urgent.tap();
    await expect(page).toHaveURL(/\/inbound\/issues\?q=AV-NC01$/);
    await expect(page.getByRole("heading", { name: "Neconformități", exact: true })).toBeVisible();
  });

  test("panoul afișează starea planului chiar dacă serverul nu îl poate încărca", async ({ page }) => {
    await page.route("**/api/plan", (route) => route.fulfill({ status: 503, json: {} }));
    await page.route("**/api/attention", (route) => route.fulfill({
      json: { items: [], counts: { critical: 0, warning: 0, info: 0 } },
    }));
    await page.goto("/");
    const activity = page.getByRole("region", { name: "Activitatea de azi" });
    await expect(activity.getByRole("status")).toHaveText("Planul nu s-a putut încărca.");
    const attention = page.getByRole("region", { name: "De rezolvat", exact: true });
    await expect(attention.getByText("Nimic de rezolvat acum.")).toBeVisible();
  });
});

test.describe("Aranjarea panoului principal", () => {
  test.use({ viewport: { width: 1440, height: 900 } });

  test("administratorul ascunde, mută și redimensionează widgeturile, apoi salvează", async ({ page }) => {
    await useDashboardData(page);
    const saved = [];
    await page.route("**/api/dashboard", (route) => {
      const body = route.request().postDataJSON();
      saved.push(body);
      return route.fulfill({ json: body });
    });
    await page.clock.setFixedTime(new Date("2026-11-21T15:59:00+02:00")); // doar ora: tragerea are nevoie de timere adevărate
    await page.goto("/");
    const widgets = page.locator('[data-ref="widgets"]');
    const widget = (id) => widgets.locator(`[data-widget="${id}"]`);
    const arrange = page.getByRole("button", { name: "Aranjează panoul" });
    const bar = page.getByRole("region", { name: "Aranjarea panoului" });
    const add = bar.getByRole("button", { name: "Adaugă widget" });
    const save = bar.getByRole("button", { name: "Salvează", exact: true });
    const area = (id) => widget(id).evaluate((el) => el.style.gridArea);
    await expect(page.getByRole("region", { name: "Tabel zone" })).toContainText("Muntenia");

    await arrange.click();
    await expect(bar).toBeVisible();
    await expect(arrange).toBeHidden();
    await expect(widgets).toHaveClass(/grid-stack/);
    await expect(add).toBeDisabled(); // toate sunt pe panou
    await expect(page).toHaveScreenshot("panou-aranjare.png");

    // ascunde „Flota proprie”: locul ei din stânga rămâne liber
    await page.getByRole("button", { name: "Ascunde Flota proprie" }).click();
    await expect(widget("fleet")).toBeHidden();
    await expect(add).toBeFocused();

    // „Pe zone”, trasă de titlu în stânga
    const zonesHead = widget("zones").locator(".app-card-head");
    const from = await zonesHead.boundingBox();
    const to = await widget("attention").boundingBox();
    await page.mouse.move(from.x + 60, from.y + from.height / 2);
    await page.mouse.down();
    await page.mouse.move(from.x - 200, from.y + from.height / 2, { steps: 8 });
    await page.mouse.move(to.x + 60, from.y + from.height / 2, { steps: 8 });
    await page.mouse.up();
    await expect(widget("zones")).toHaveAttribute("gs-x", "0");

    // „Pe metode de transport”, cu două rânduri mai înaltă, din colțul din dreapta jos
    const handle = await widget("methods").locator(".ui-resizable-se").boundingBox();
    await page.mouse.move(handle.x + handle.width / 2, handle.y + handle.height / 2);
    await page.mouse.down();
    await page.mouse.move(handle.x + handle.width / 2, handle.y + handle.height / 2 + 40, { steps: 5 });
    await page.mouse.move(handle.x + handle.width / 2, handle.y + handle.height / 2 + 82, { steps: 5 });
    await page.mouse.up();
    await expect(widget("methods")).toHaveAttribute("gs-h", "8");

    await save.click();
    await expect(bar).toBeHidden();
    await expect(arrange).toBeVisible();
    await expect(widgets).not.toHaveClass(/grid-stack/);
    expect(saved).toEqual([{
      widgets: [
        { id: "attention", x: 0, y: 0, w: 6, h: 6 },
        { id: "methods", x: 6, y: 0, w: 6, h: 8 },
        { id: "zones", x: 0, y: 6, w: 6, h: 9 },
      ],
    }]);
    // fără GridStack: grila CSS, cu locurile salvate; cea ascunsă rămâne ascunsă
    expect(await area("zones")).toBe("7 / 1 / span 9 / span 6");
    expect(await area("methods")).toBe("1 / 7 / span 8 / span 6");
    await expect(widget("fleet")).toBeHidden();
    await expect(widgets.locator(".ui-resizable-handle, .dash-widget-hide")).toHaveCount(0);
    expect(await widgets.evaluate((el) => [...el.children].map((child) => child.dataset.widget))).toEqual(["attention", "methods", "zones", "fleet"]);

    // „Renunță” lasă panoul cum era
    await arrange.click();
    await page.getByRole("button", { name: "Ascunde De rezolvat" }).click();
    await add.click();
    await expect(bar.getByRole("button", { name: "De rezolvat" })).toBeVisible();
    await expect(bar.getByRole("button", { name: "Flota proprie" })).toBeVisible();
    await page.keyboard.press("Escape");
    await bar.getByRole("button", { name: "Renunță" }).click();
    await expect(widget("attention")).toBeVisible();
    expect(await area("attention")).toBe("1 / 1 / span 6 / span 6");
    expect(saved).toHaveLength(1);

    // „Aranjarea implicită” le pune pe toate înapoi; se salvează doar la „Salvează”
    await arrange.click();
    await bar.getByRole("button", { name: "Aranjarea implicită" }).click();
    await expect(widget("fleet")).toBeVisible();
    expect(saved).toHaveLength(1);
    await save.click();
    await expect(bar).toBeHidden();
    expect(saved.at(-1)).toEqual({
      widgets: [
        { id: "attention", x: 0, y: 0, w: 6, h: 6 },
        { id: "methods", x: 6, y: 0, w: 6, h: 6 },
        { id: "fleet", x: 0, y: 6, w: 6, h: 6 },
        { id: "zones", x: 6, y: 6, w: 6, h: 9 },
      ],
    });
    await expect(page.getByRole("link", { name: "B 81 CUR" })).toBeVisible();
  });
});

test.describe("Curse pe tabletă și telefon", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("cursele păstrează vehiculul selectat între listă și hartă", async ({ page }) => {
    await useTripsPlan(page, tripsPlan);
    await page.goto("/trips");
    const vehicles = page.getByRole("region", { name: "Vehicule" });
    const first = vehicles.getByRole("button", { name: /B 81 CUR/ });
    const second = vehicles.getByRole("button", { name: /B 82 CUR/ });
    const map = page.getByRole("region", { name: "Harta curselor" });
    const mapView = page.getByRole("button", { name: "Hartă", exact: true });
    const listView = page.getByRole("button", { name: "Listă", exact: true });
    await expect(first).toHaveAccessibleName(/B 81 CUR.*7 opriri.*336 km/);
    const idle = vehicles.locator("summary");
    await expect(idle).toHaveText(/Fără cursă.*2/);
    await idle.tap();
    await expect(vehicles.getByText("B 84 CUR")).toBeVisible();
    await idle.tap();
    await expect(map).toBeHidden();
    await expect(page.locator(".leaflet-container")).toHaveCount(0);

    await first.focus();
    await first.press("Enter");
    await expect(first).toBeFocused();
    await expect(first).toHaveAttribute("aria-pressed", "true");
    const details = page.getByRole("region", { name: /Opriri.*B 81 CUR/ });
    const stops = details.getByRole("list", { name: "Opriri în ordinea traseului" }).getByRole("listitem");
    await expect(stops).toHaveCount(7);
    await expect(stops.nth(1).getByText("pe drum +4 km")).toBeVisible();
    await expect(details.getByRole("link", { name: "Foi colete" })).toHaveAttribute("href", "/labels?trip=viz-c1");
    await expect(details.getByRole("link", { name: "Încărcare 3D" })).toHaveAttribute("href", "/vehicles?v=viz-c1");
    await page.getByRole("heading", { level: 1, name: "Curse" }).click();
    await expect(page).toHaveScreenshot("curse-tableta.png");

    await page.setViewportSize({ width: 390, height: 844 });
    await expect(first).toHaveAttribute("aria-pressed", "true");
    expect((await mapView.boundingBox()).height).toBeGreaterThanOrEqual(44);
    expect(await page.locator("#content").evaluate((el) => el.scrollWidth)).toBe(await page.locator("#content").evaluate((el) => el.clientWidth));
    await expect(page).toHaveScreenshot("curse-mobil.png");

    await mapView.tap();
    await expect(mapView).toHaveAttribute("aria-pressed", "true");
    await expect(vehicles).toBeHidden();
    await expect(map.locator(".map-stop.is-dim")).toHaveCount(3);
    await expect(map.locator(".leaflet-overlay-pane path")).toHaveCount(4);
    await map.locator('[title="CMD-C02 · Câmpina"]').press("Enter");
    const popup = map.locator(".leaflet-popup-content");
    await expect(popup.getByText("CMD-C02", { exact: true })).toBeVisible();
    expect(await popup.evaluate((el) => el.scrollHeight)).toBeGreaterThan(await popup.evaluate((el) => el.clientHeight));
    await map.locator(".leaflet-popup-close-button").tap({ timeout: 5000 });
    await listView.tap();
    await expect(first).toHaveAttribute("aria-pressed", "true");
    await expect(details).toBeVisible();

    await second.tap();
    await expect(first).toHaveAttribute("aria-pressed", "false");
    await expect(page.getByRole("region", { name: /Opriri.*B 82 CUR/ }).getByText("Pitești", { exact: true })).toBeVisible();
    await mapView.tap();
    await expect(map.locator(".map-stop.is-dim")).toHaveCount(8);
    await listView.tap();
    await second.tap();
    await expect(second).toHaveAttribute("aria-pressed", "false");
    await expect(page.locator("#trips-details")).toBeHidden();
    await mapView.tap();
    await expect(map.locator(".map-stop.is-dim")).toHaveCount(0);

    await page.setViewportSize({ width: 1280, height: 760 });
    await expect(map).toBeInViewport();
    await expect(mapView).toBeHidden();
    await first.click();
    const stopList = details.getByRole("list", { name: "Opriri în ordinea traseului" });
    const bounds = await vehicles.boundingBox();
    await stopList.evaluate((el) => { el.scrollTop = el.scrollHeight; });
    expect(await stopList.evaluate((el) => el.scrollTop)).toBeGreaterThan(0);
    expect((await vehicles.boundingBox()).y).toBe(bounds.y);
    await expect(stops.last()).toBeInViewport();
  });
});

test("harta curselor afișează depozitul și fără opriri", async ({ page }) => {
  const empty = {
    ...tripsPlan, orders: [], vehicles: tripsPlan.vehicles.slice(3),
    totals: { neplanificat: { count: 0 } },
  };
  await useTripsPlan(page, empty);
  await page.goto("/trips");
  const map = page.getByRole("region", { name: "Harta curselor" });
  await expect(page.getByText("Nu sunt curse planificate pentru azi.")).toBeVisible();
  await expect(map.locator(".map-depot.is-legend")).toBeVisible();
  await expect(map.locator(".leaflet-marker-pane .map-depot")).toBeInViewport();
});

test.describe("Planificare pe tabletă și telefon", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("planificarea păstrează grupa și nu confirmă cât e ceva de rezolvat", async ({ page }) => {
    const plan = structuredClone(tripsPlan);
    plan.tomorrow = [];
    plan.movesCount = 0;
    plan.zones = { muntenia: "Muntenia" };
    plan.fleet = plan.vehicles;
    for (const vehicle of plan.vehicles) vehicle.cost = vehicle.km * 2;
    Object.assign(plan.vehicles[0], { overM3: true, m3: 13.2 });
    plan.vehicles[0].orders[0].m3 = 9.1;
    for (const order of plan.orders) Object.assign(order, { zone: "muntenia", time: "09:20" });
    plan.orders.find((order) => order.id === "CMD-C11").reason = "Alege transportul pentru această comandă.";
    function updateTotals() {
      for (const method of ["neplanificat", "flota", "curier", "platforma"]) {
        const orders = plan.orders.filter((order) => order.method === method);
        plan.totals[method] = {
          count: orders.length,
          parcels: orders.reduce((total, order) => total + order.parcels, 0),
          m3: orders.reduce((total, order) => total + order.m3, 0),
          cost: method === "flota" ? plan.vehicles.filter((vehicle) => vehicle.orders.length).reduce((total, vehicle) => total + vehicle.cost, 0) : 0,
        };
      }
    }
    updateTotals();
    await useTripsPlan(page, plan);
    const assignments = [];
    await page.route("**/api/plan/moves", (route) => {
      const request = route.request().postDataJSON();
      assignments.push(request);
      const [id] = request.orders;
      const order = plan.orders.find((entry) => entry.id === id);
      const vehicle = plan.vehicles.find((entry) => entry.id === order.vehicleId);
      if (vehicle) {
        vehicle.orders = vehicle.orders.filter((entry) => entry.id !== id);
        Object.assign(vehicle, { overM3: false, m3: vehicle.orders.reduce((total, entry) => total + entry.m3, 0) });
      }
      order.method = request.target;
      updateTotals();
      order.vehicleId = null;
      order.stop = null;
      order.manual = true;
      plan.movesCount += 1;
      plan.confirmedAt = null;
      return route.fulfill({ json: plan });
    });
    let confirmations = 0;
    await page.route("**/api/plan/confirm", (route) => {
      if (++confirmations === 1) return route.fulfill({ status: 422, json: { detail: "Planul s-a schimbat între timp." } });
      plan.confirmedAt = "2026-11-19T14:15:00+02:00";
      return route.fulfill({ json: plan });
    });

    await page.goto("/planning");
    const group = page.getByLabel("Grup de transport");
    const board = page.locator("#planning-board");
    const toolbar = page.getByRole("region", { name: "Starea planului de azi" });
    const confirm = toolbar.getByRole("button", { name: "Confirmă planul" });
    const move = board.getByRole("button", { name: "Mută comanda CMD-C11" });
    await expect(group).toHaveValue("neplanificat");
    await expect(board.locator(".board-col")).toHaveCount(1);
    await expect(confirm).toBeDisabled();
    await expect(page).toHaveScreenshot("planificare-tableta.png");

    await page.setViewportSize({ width: 1440, height: 900 });
    await expect(group).toBeHidden();
    await expect(board.locator(".board-col")).toHaveCount(4);
    await expect(page).toHaveScreenshot("planificare-desktop.png");

    await page.setViewportSize({ width: 390, height: 844 });
    expect(await board.evaluate((el) => el.scrollWidth)).toBe(await board.evaluate((el) => el.clientWidth));
    expect((await move.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await move.focus();
    await move.press("Enter");
    const dialog = page.getByRole("dialog");
    await expect(dialog).toHaveAccessibleName("Mută comanda CMD-C11");
    const destination = dialog.getByLabel("Destinație");
    const submit = dialog.getByRole("button", { name: "Mută comanda" });
    await expect(destination).toBeFocused();
    await expect(destination).toHaveValue("neplanificat");
    await expect(submit).toBeDisabled();
    await page.keyboard.press("Escape");
    await expect(move).toBeFocused();
    await move.tap();
    await destination.selectOption("curier");
    await expect(page).toHaveScreenshot("planificare-mutare-mobil.png");
    await submit.tap();
    await expect(dialog).toBeHidden();
    await expect(group).toHaveValue("neplanificat");
    await expect(group).toBeFocused();
    await expect(confirm).toBeDisabled(); // B 81 CUR e încă supraîncărcat

    await group.selectOption("flota");
    const vehicle = board.locator(".board-vehicle.is-overloaded");
    await expect(vehicle.getByText("Supraîncărcat · 13,2 m³ / 12,4 m³")).toBeInViewport();
    await vehicle.getByRole("button", { name: "Mută comanda CMD-C01" }).tap();
    await expect(dialog).toHaveAccessibleName("Mută comanda CMD-C01");
    await destination.selectOption("curier");
    await submit.tap();
    await expect(confirm).toBeEnabled();
    expect(assignments).toEqual([
      { orders: ["CMD-C11"], target: "curier" },
      { orders: ["CMD-C01"], target: "curier" },
    ]);

    await confirm.tap();
    await expect(toolbar.getByRole("alert")).toHaveText("Planul s-a schimbat între timp.");
    await confirm.tap();
    await expect(toolbar.getByRole("button", { name: /Plan confirmat la/ })).toBeDisabled();
    await expect(toolbar.getByRole("alert")).toBeHidden();

    await page.setViewportSize({ width: 1440, height: 900 });
    await expect(group).toBeHidden();
    await expect(board.locator(".board-col")).toHaveCount(4);
    const movedOrder = board.locator('.order-card[data-order="CMD-C11"]');
    await expect(movedOrder).toHaveAttribute("draggable", "true");
    await movedOrder.dragTo(board.locator('.board-col[data-drop="neplanificat"] .board-col-body'));
    await expect(board.locator('.board-col[data-drop="neplanificat"]')).toContainText("CMD-C11");
    expect(assignments.at(-1)).toEqual({ orders: ["CMD-C11"], target: "neplanificat" });
  });
});

const labelList = () => [
  {
    id: "vehicle:viz-f01", method: "flota", title: "B 42 LOG → Brașov",
    orders: [{
      id: "FOI-V01", client: "Distribuție Regională Brașov SRL", city: "Brașov", stop: 1,
      parcels: Array.from({ length: 5 }, (_, index) => ({
        n: index + 1, code: `FOI-V01-0${index + 1}`, dims: index === 1 ? "60×40×35 cm" : "40×30×25 cm",
        kg: index === 1 ? 9.5 : 6, edited: false,
      })),
    }],
  },
  {
    id: "neplanificat", method: "neplanificat", title: "Neplanificate",
    orders: [{
      id: "FOI-V02", client: "Ambalaje Central SRL", city: "Ploiești",
      parcels: [{ n: 1, code: "FOI-V02-01", dims: "40×30×17 cm", kg: 4, edited: false }],
    }],
  },
];

test.describe("Foi colete pe tabletă și telefon", () => {
  test.use({ viewport: { width: 768, height: 1024 }, hasTouch: true, isMobile: true });

  test("foile păstrează coletul între căutare, editare și tipărire", async ({ page }) => {
    const groups = labelList();
    const token = await page.locator('meta[name="request-verification-token"]').getAttribute("content");
    const clear = await page.request.delete("/api/parcels/FOI-V01/2?date=2026-11-19", { headers: { RequestVerificationToken: token } });
    expect(clear.ok()).toBeTruthy();
    await page.route("**/api/parcels", (route) => route.fulfill({ json: { groups } }));
    await page.route("**/api/parcels/FOI-V01/2?*", async (route) => {
      if (route.request().method() !== "PUT") return route.continue();
      const response = await route.fetch();
      if (response.ok()) groups[0].orders[0].parcels[1].edited = true;
      await route.fulfill({ response });
    });

    await page.goto("/labels?date=2026-11-19");
    const list = page.getByRole("region", { name: "Lista coletelor" });
    const search = page.getByRole("searchbox", { name: "Caută" });
    const listView = page.getByRole("button", { name: "Listă", exact: true });
    const edit = page.getByRole("button", { name: "Editează", exact: true });
    const preview = page.getByRole("button", { name: "Previzualizare", exact: true });
    const print = page.getByRole("button", { name: "Printează A6", exact: true });
    const sheet = page.frameLocator('iframe[title="Previzualizarea foii coletului"]');
    const code = sheet.locator(".ids .code");
    const parcel = list.getByRole("button", { name: "Colet FOI-V01-02" });
    const notes = page.getByRole("textbox", { name: "Observații" });
    const save = page.getByRole("button", { name: "Salvează", exact: true });
    const day = page.locator("#labels-date");

    await expect(listView).toHaveAttribute("aria-pressed", "true");
    await expect(list.getByRole("button", { name: /^Colet / })).toHaveCount(6);
    await expect(page).toHaveScreenshot("foi-colete-tableta.png");
    await search.fill("brasov");
    await expect(list.getByRole("button", { name: /^Colet / })).toHaveCount(5);
    await search.fill("foi-v01-02");
    await expect(list.getByRole("button", { name: /^Colet / })).toHaveCount(1);

    await page.setViewportSize({ width: 390, height: 844 });
    expect((await parcel.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await parcel.tap();
    await expect(code).toHaveText("FOI-V01-02");
    await expect(print).toBeEnabled();
    await expect(preview).toHaveAttribute("aria-pressed", "true");
    await expect(list).toBeHidden();
    await expect(page.getByRole("button", { name: "Coletul următor" })).toBeDisabled();
    await expect(page.getByRole("link", { name: "Toate foile comenzii" })).toHaveAttribute("href", "/labels/order/FOI-V01?date=2026-11-19");
    expect(await page.locator("#content").evaluate((el) => el.scrollWidth - el.clientWidth)).toBe(0);
    await expect(page).toHaveScreenshot("foi-colete-previzualizare-mobil.png");

    await edit.tap();
    await notes.fill("A se transporta vertical.");
    await showKeyboard(page, 520);
    await expect(save).toBeInViewport();
    await page.evaluate(() => {
      delete window.visualViewport.height;
      delete window.visualViewport.offsetTop;
      window.visualViewport.dispatchEvent(new Event("resize"));
    });
    await preview.tap();
    await expect(sheet.locator(".notes")).toHaveText("A se transporta vertical.");
    await expect(print).toBeEnabled();
    await expect(page.getByText("Corecturi nesalvate", { exact: true })).toBeVisible();

    await listView.tap();
    await expect(parcel).toHaveAttribute("aria-pressed", "true");
    page.once("dialog", (dialog) => dialog.dismiss());
    await day.fill("2026-11-20");
    await expect(day).toHaveValue("2026-11-19");
    await expect(page).toHaveURL(/date=2026-11-19.*parcel=FOI-V01-02/);

    await edit.tap();
    await expect(notes).toHaveValue("A se transporta vertical.");
    await save.tap();
    await expect(page.getByText("Foaia a fost salvată.", { exact: true })).toBeVisible();
    await preview.tap();
    await expect(sheet.locator(".notes")).toHaveText("A se transporta vertical.");
    await expect(print).toBeEnabled();

    await code.evaluate((element) => {
      const frame = element.ownerDocument.defaultView;
      frame.print = () => { frame.parent.document.body.dataset.printedParcel = element.textContent.trim(); };
    });
    await print.tap();
    await expect(page.locator("body")).toHaveAttribute("data-printed-parcel", "FOI-V01-02");
    await listView.tap();
    await expect(parcel).toHaveAttribute("aria-description", "Cu corecturi salvate");
  });

  test("un răspuns întârziat din editor nu schimbă coletul deschis", async ({ page }) => {
    await page.route("**/api/parcels", (route) => route.fulfill({ json: { groups: labelList() } }));
    let finishFirst;
    let firstArrived;
    const waiting = new Promise((resolve) => { finishFirst = resolve; });
    const requested = new Promise((resolve) => { firstArrived = resolve; });
    await page.route("**/api/parcels/FOI-V01/1?*", async (route) => {
      firstArrived();
      await waiting;
      await route.continue();
    });

    try {
      await page.goto("/labels?date=2026-11-19");
      await requested;
      await page.getByRole("button", { name: "Colet FOI-V02-01" }).tap();
      await page.getByRole("button", { name: "Editează", exact: true }).tap();
      const name = page.getByRole("textbox", { name: "Destinatar", exact: true });
      await expect(name).toHaveValue("Ambalaje Central SRL");
      const oldResponse = page.waitForResponse((response) => new URL(response.url()).pathname === "/api/parcels/FOI-V01/1");
      finishFirst();
      await oldResponse;
      await page.getByRole("button", { name: "Previzualizare", exact: true }).tap();
      await expect(page.frameLocator('iframe[title="Previzualizarea foii coletului"]').locator(".ids .code")).toHaveText("FOI-V02-01");
      await page.getByRole("button", { name: "Editează", exact: true }).tap();
      await expect(name).toHaveValue("Ambalaje Central SRL");
    } finally {
      finishFirst();
    }
  });
});

test.describe("Setări pe tabletă și telefon", () => {
  test.use({ viewport: { width: 900, height: 1024 }, hasTouch: true, isMobile: true });

  async function resetSettings(page) {
    const token = await page.locator('meta[name="request-verification-token"]').getAttribute("content");
    const reset = await page.request.delete("/api/settings", { headers: { RequestVerificationToken: token } });
    expect(reset.ok()).toBeTruthy();
  }

  test.afterEach(async ({ page }) => resetSettings(page));

  test("setările păstrează modificările și deschid secțiunea cu eroare", async ({ page }) => {
    await resetSettings(page);
    await page.goto("/settings");
    const nav = page.getByRole("navigation", { name: "Secțiuni setări" });
    const company = page.getByLabel("Denumirea firmei");
    const planningEnd = page.getByLabel("Planul se confirmă până la");
    const save = page.getByRole("button", { name: "Salvează", exact: true });
    await expect(planningEnd).toBeVisible();
    await expect(save).toBeDisabled();
    await expect(page.getByLabel("Secțiune", { exact: true })).toBeHidden();
    await expect(page).toHaveScreenshot("setari-program-tableta.png");

    await nav.getByRole("button", { name: "Firmă" }).tap();
    await company.fill("Logistica Nord SRL");
    await expect(page.getByText("Modificări nesalvate", { exact: true })).toBeVisible();
    await nav.getByRole("button", { name: "Program și depozit" }).tap();
    await planningEnd.fill("14:00");

    await page.setViewportSize({ width: 390, height: 844 });
    const section = page.getByLabel("Secțiune", { exact: true });
    await section.selectOption("transportatori");
    const add = page.getByRole("button", { name: "Adaugă transportator" });
    await expect(add).toBeVisible();
    await expect(nav).toBeHidden();
    expect(await page.locator("#content").evaluate((node) => node.scrollWidth - node.clientWidth)).toBe(0);
    await expect(page).toHaveScreenshot("setari-transportatori-mobil.png");

    await save.tap();
    const summary = page.getByText("Verifică valorile marcate.", { exact: true });
    await expect(summary).toBeVisible();
    await expect(section).toHaveValue("program");
    await expect(planningEnd).toBeFocused();
    await expect(planningEnd).toHaveAttribute("aria-invalid", "true");
    await expect(page.getByText("Trebuie să fie după ora limită pentru comenzi.")).toBeVisible();
    await expect(save).toBeInViewport();

    await section.selectOption("firma");
    await expect(company).toHaveValue("Logistica Nord SRL");
    await expect(summary).toBeVisible();
    await page.getByRole("button", { name: "Vezi prima eroare" }).tap();
    await expect(planningEnd).toBeFocused();
    await planningEnd.fill("19:45");
    await expect(summary).toBeHidden();
    await expect(planningEnd).not.toHaveAttribute("aria-invalid", "true");

    await section.selectOption("transportatori");
    await add.tap();
    const lastCarrier = page.getByLabel("Transportator", { exact: true }).last();
    await expect(lastCarrier).toBeFocused();
    await lastCarrier.fill("Transport Regional");
    await page.getByLabel("Lei / colet").last().fill("9.5");
    const panel = page.locator(".settings-editor");
    await panel.evaluate((element) => { element.scrollTop = element.scrollHeight; });
    expect(await panel.evaluate((element) => element.scrollTop)).toBeGreaterThan(0);
    await expect(save).toBeInViewport();
    await section.selectOption("zone");
    const choices = page.locator("#settings-zone select").first();
    await expect(choices.locator("option").last()).toHaveText("Transport Regional");
    await choices.selectOption({ label: "Transport Regional" });
    await save.tap();
    await expect(page.getByText("Setările au fost salvate.", { exact: true })).toBeVisible();
    await expect(save).toBeDisabled();
    await expect(section).toHaveValue("zone");

    await page.reload();
    await section.selectOption("firma");
    await expect(company).toHaveValue("Logistica Nord SRL");
    await section.selectOption("zone");
    await expect(choices.locator("option:checked")).toHaveText("Transport Regional");

    await section.selectOption("firma");
    await company.fill("Logistica Nord SRL draft");
    page.once("dialog", (dialog) => dialog.dismiss());
    await page.locator(".shell-picker").click();
    await page.locator('#switcher a[data-page="Panou principal"]').click();
    await expect(page).toHaveURL(/\/settings$/);
    await expect(company).toHaveValue("Logistica Nord SRL draft");
  });
});

test.describe("Vehicule pe tabletă și telefon", () => {
  test.use({
    viewport: { width: 900, height: 1024 }, hasTouch: true, isMobile: true,
  });

  test("vehiculele leagă oprirea de coletele din modelul 3D", async ({ page }) => {
    test.setTimeout(90000);
    const plan = structuredClone(tripsPlan);
    const [first, second] = plan.vehicles;
    plan.vehicles = [first, second];
    plan.settings.company = { name: "Logistica Nord SRL", logoFile: "", logoVersion: "" };
    first.cargo = { l: 420, w: 180, h: 190 };
    second.cargo = { l: 360, w: 175, h: 180 };
    first.orders = first.orders.slice(0, 4);
    for (const order of [first, second].flatMap((vehicle) => vehicle.orders)) {
      order.packages = [{ l: 95, w: 70, h: 75 }, { l: 70, w: 55, h: 55 }];
      if (order.id === "CMD-C02") order.packages[1] = { l: 230, w: 205, h: 210 };
      order.parcels = order.packages.length;
      order.m3 = order.packages.reduce((total, { l, w, h }) => total + l * w * h / 1e6, 0);
    }
    for (const vehicle of plan.vehicles) {
      const { l, w, h } = vehicle.cargo;
      vehicle.capacityM3 = l * w * h / 1e6;
      vehicle.m3 = vehicle.orders.reduce((total, order) => total + order.m3, 0);
    }
    await page.route("**/api/plan", (route) => route.fulfill({ json: plan }));
    await page.goto("/vehicles?v=viz-c1");

    const scene = page.getByRole("region", { name: "Încărcare 3D" });
    const stops = page.getByRole("region", { name: "Opriri", exact: true });
    const legs = stops.locator("ol button");
    const campina = stops.getByRole("button", { name: /CMD-C02/ });
    const picker = page.getByLabel("Vehicul", { exact: true });
    const top = scene.getByRole("button", { name: "De sus", exact: true });
    const rear = scene.getByRole("button", { name: "Dinspre uși", exact: true });
    const doors = scene.getByText("Uși spate", { exact: true });
    const selection = scene.locator(".planner-selection");
    await expect(picker).toHaveValue(first.id);
    await expect(scene.locator("canvas")).toBeVisible();
    await expect(scene.getByText("Cabină", { exact: true })).toBeInViewport();
    await expect(doors).toHaveAttribute("style", /translate/);
    await expect(legs.first()).toContainText("CMD-C01");
    const overviewMarker = await doors.getAttribute("style");

    await campina.focus();
    await campina.press("Enter");
    await expect(campina).toBeFocused();
    await expect(campina).toHaveAttribute("aria-pressed", "true");
    await expect(selection).toContainText("Oprirea 2 · Câmpina");
    await expect(selection).toContainText("1 colet în dubă · 1 colet neîncărcat");

    await stops.getByRole("button", { name: "Încărcare", exact: true }).tap();
    await expect(legs.first()).toContainText("CMD-C04");
    await expect(legs.last()).toContainText("CMD-C01");
    await expect(campina).toHaveAttribute("aria-pressed", "true");
    await top.tap();
    await expect(top).toHaveAttribute("aria-pressed", "true");
    await expect(doors).not.toHaveAttribute("style", overviewMarker);
    await expect(page).toHaveScreenshot("vehicule-tableta.png");

    await page.setViewportSize({ width: 390, height: 844 });
    await rear.tap();
    await expect(rear).toHaveAttribute("aria-pressed", "true");
    await expect(legs.first()).toBeInViewport({ ratio: 0.95 });
    await expect(page).toHaveScreenshot("vehicule-mobil.png");
    const rearMarker = await doors.getAttribute("style");
    const zoom = scene.getByRole("button", { name: "Mărește modelul" });
    expect((await zoom.boundingBox()).height).toBeGreaterThanOrEqual(44);
    await zoom.tap();
    await expect(doors).not.toHaveAttribute("style", rearMarker);
    expect(await page.locator("#content").evaluate((node) => node.scrollWidth - node.clientWidth)).toBe(0);

    await scene.getByRole("button", { name: "Toate opririle", exact: true }).tap();
    await expect(campina).toBeFocused();
    await expect(campina).toHaveAttribute("aria-pressed", "false");
    await campina.tap();
    await expect(selection).toContainText("Oprirea 2 · Câmpina");
    await picker.selectOption(second.id);
    await expect(page).toHaveURL(/\/vehicles\?v=viz-c2$/);
    await expect(picker).toHaveValue(second.id);
    await expect(selection).toContainText("4 colete în dubă");
    await expect(scene.getByRole("button", { name: "Toate opririle", exact: true })).toBeHidden();
  });
});
