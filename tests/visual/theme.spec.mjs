import { expect, test } from "@playwright/test";
import { signInCookies } from "./sign-in.mjs";

const arrivals = "/inbound?date=2026-11-18";
let cookies;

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
  await page.goto("/shipments?status=ready&carrier=curier&q=EXP-V052");
  await expect(rows).toHaveCount(1);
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
    await expect(confirm).toBeInViewport();
    expect(await table.evaluate((el) => el.scrollWidth)).toBe(await table.evaluate((el) => el.clientWidth));
    await expect(page).toHaveScreenshot("incarcare-mobil.png");

    await date.fill("2026-11-17");
    await expect(page.getByText("Planul din 17.11.2026 nu e confirmat", { exact: false })).toBeVisible();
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
    depot, orders: [...stops, unplanned], vehicles: trips, onTheWay: { count: 1, saved: 42 },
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
    await expect(map.getByText("B 81 CUR")).toBeVisible();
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
    await expect(map.getByText("B 82 CUR")).toBeVisible();
    await map.getByRole("button", { name: "Toate cursele" }).tap();
    await expect(map.locator(".map-stop.is-dim")).toHaveCount(0);
    await listView.tap();
    await expect(second).toHaveAttribute("aria-pressed", "false");
    await expect(page.locator("#trips-details")).toBeHidden();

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
    onTheWay: { count: 0, saved: 0 }, totals: { neplanificat: { count: 0 } },
  };
  await useTripsPlan(page, empty);
  await page.goto("/trips");
  const map = page.getByRole("region", { name: "Harta curselor" });
  await expect(page.getByText("Nu sunt curse planificate pentru azi.")).toBeVisible();
  await expect(map.locator(".map-depot.is-legend")).toBeVisible();
  await expect(map.locator(".leaflet-marker-pane .map-depot")).toBeInViewport();
});
