import { expect, test } from "@playwright/test";
import { signIn } from "./sign-in.mjs";

const arrival = "AV-E2E-DEP";
const order = "CMD-E2E-DEP";
const sku = "AMB-E2E-DEP";
const product = "Cutii carton 60 × 40";
const rack = "A-01-01";
const arrivalsPath = "/inbound?date=2026-11-20";

async function expectStock(page, total, receiving, dispatch, shelves) {
  await page.goto(`/warehouse?q=${sku}`);
  const row = page.getByRole("region", { name: "Tabel stoc" }).getByRole("row", { name: new RegExp(sku) });
  await expect(row.getByRole("cell")).toHaveText([sku, product, "BUC", total, receiving, dispatch, shelves], { useInnerText: true });
}

test("marfa bună trece din recepție pe raft, la culegere și la încărcare", async ({ page }) => {
  await signIn(page, arrivalsPath);
  await expect(page.getByRole("heading", { level: 1, name: "Sosiri" })).toBeVisible();
  const arrivalRow = page.getByRole("row", { name: new RegExp(arrival) });
  const depotTabs = page.getByRole("navigation", { name: "Paginile din Depozit" });
  const load = page.getByRole("region", { name: "Platformă curierat", exact: true });
  const loadAction = load.getByRole("button", { name: "Confirmă încărcarea" });

  await test.step("Recepționează marfa pe telefon și înregistrează diferențele", async () => {
    const previousViewport = page.viewportSize();
    await page.setViewportSize({ width: 390, height: 844 });
    await arrivalRow.getByRole("link", { name: "Recepție" }).click();
    const received = page.getByRole("spinbutton", { name: `Primit: ${product}` });
    const damaged = page.getByRole("spinbutton", { name: `Deteriorat: ${product}` });
    const confirm = page.getByRole("button", { name: "Confirmă recepția" });

    await expect(page.getByText("Totul a venit cum s-a anunțat.")).toBeVisible();
    await expect(received).toHaveValue("20");
    await received.fill("18");
    await damaged.fill("19");
    await confirm.click();
    await expect(page.getByRole("status").filter({ hasText: "deteriorate pot fi cel mult cele primite (18)" })).toBeVisible();
    await expect(confirm).toBeEnabled();

    await damaged.fill("3");
    await expect(page.getByText("lipsă 2 BUC, deteriorat 3 BUC")).toBeVisible();
    await confirm.click();
    await expect(arrivalRow.locator(".list-identity-detail .status-chip")).toHaveText("Recepționată · cu diferențe");
    await page.setViewportSize(previousViewport);
    await page.getByRole("link", { name: "Neconformități", exact: true }).click();
    await expect(arrivalRow.getByText("lipsă 2 BUC, deteriorat 3 BUC")).toBeVisible();

    const receipt = await arrivalRow.getByRole("link", { name: arrival }).getAttribute("href");
    await arrivalRow.getByRole("button", { name: `Rezolvă avizul ${arrival}` }).click();
    const resolution = page.getByRole("dialog", { name: `Rezolvă avizul ${arrival}` });
    await expect(resolution.getByText("lipsă 2 BUC, deteriorat 3 BUC")).toBeVisible();
    const note = resolution.getByLabel("Cum s-a rezolvat");
    const save = resolution.getByRole("button", { name: "Salvează rezolvarea" });
    await note.fill("   ");
    await save.click();
    await expect(resolution.getByRole("alert")).toContainText("Scrie pe scurt cum s-a rezolvat");
    await note.fill("Furnizorul trimite diferența.");
    await save.click();
    await expect(arrivalRow).toHaveCount(0);
    await page.goto(receipt);
    await expect(page.getByText(/Diferențe lămurite .*Furnizorul trimite diferența\./)).toBeVisible();
    await expectStock(page, "15", "15", "—", "");
  });

  await test.step("Refuză raftul inexistent și depozitează pe raftul valid", async () => {
    await depotTabs.getByRole("link", { name: "Depozitare" }).click();
    const row = page.getByRole("row", { name: new RegExp(sku) });
    await expect(row.getByRole("cell", { name: "15 BUC" })).toBeVisible();
    await row.getByRole("button", { name: "Depozitează" }).click();
    const dialog = page.getByRole("dialog", { name: `Depozitezi ${product}` });
    const location = dialog.getByLabel("Raftul");
    await expect(dialog.getByLabel("Cantitatea (BUC)")).toHaveValue("15");
    await location.fill("Z-99-99");
    await dialog.getByRole("button", { name: "Depozitează" }).click();
    await expect(dialog.getByRole("alert")).toHaveText("Nu există locația Z-99-99.");
    await expect(dialog.getByLabel("Cantitatea (BUC)")).toHaveValue("15");
    await expect(dialog).toBeVisible();

    await location.fill(rack);
    await dialog.getByRole("button", { name: "Depozitează" }).click();
    await expect(dialog).toBeHidden();
    await expect(row).toHaveCount(0);
    await expectStock(page, "15", "—", "—", `${rack} 15`);
  });

  await test.step("Verifică dacă încărcarea este blocată înainte de culegere", async () => {
    await depotTabs.getByRole("link", { name: "Încărcare" }).click();
    await expect(load.getByRole("row", { name: new RegExp(order) })).toBeVisible();
    await expect(load.getByText("O comandă de cules")).toBeVisible();
    await expect(loadAction).toBeDisabled();
  });

  await test.step("Culege 6 din 8 bucăți și verifică stocul pe zone", async () => {
    await depotTabs.getByRole("link", { name: "Culegere" }).click();
    await page.getByRole("button", { name: "Fă listele de culegere" }).click();
    const open = page.getByRole("region", { name: "Liste de cules" }).getByRole("row", { name: new RegExp(order) });
    await open.getByRole("button", { name: "Culeasă" }).click();
    const dialog = page.getByRole("dialog", { name: `Culegerea comenzii ${order}` });
    const picked = dialog.getByRole("spinbutton", { name: `Cules: ${product}, raft ${rack}` });
    await expect(picked).toHaveValue("8");
    await picked.fill("6");
    await dialog.getByRole("button", { name: "Culeasă" }).click();

    const dispatch = page.getByRole("region", { name: "Liste la expediere" }).getByRole("row", { name: new RegExp(order) });
    await expect(open).toHaveCount(0);
    await expect(dispatch.getByText("incompletă")).toBeVisible();
    const desktop = page.viewportSize();
    await page.setViewportSize({ width: 390, height: 844 });
    await expect(dispatch.getByText("Culeasă cu lipsuri")).toBeInViewport();
    await expect(dispatch.getByRole("button", { name: "Încărcată", exact: true })).toBeInViewport();
    await page.setViewportSize(desktop);
    await expectStock(page, "15", "—", "6", `${rack} 9`);
    const wide = page.viewportSize();
    await page.setViewportSize({ width: 390, height: 844 });
    const productRow = page.getByRole("region", { name: "Tabel stoc" }).getByRole("row", { name: new RegExp(sku) });
    await expect(productRow.getByRole("link", { name: "La expediere 6", exact: true })).toHaveAttribute("href", "/warehouse/picking");
    await page.setViewportSize(wide);
  });

  await test.step("Încarcă comanda pe telefon și verifică ieșirea mărfii din stoc", async () => {
    await depotTabs.getByRole("link", { name: "Încărcare" }).click();
    const previousViewport = page.viewportSize();
    await page.setViewportSize({ width: 390, height: 844 });
    await expect(load.getByText("Gata de încărcare")).toBeVisible();
    await expect(load.getByText("O comandă cu lipsuri")).toBeVisible();
    const orderRow = load.getByRole("row", { name: new RegExp(order) });
    await expect(orderRow.getByText("Lipsuri la culegere")).toBeVisible();
    await loadAction.click();
    await expect(page.getByRole("progressbar")).toHaveAttribute("aria-valuetext", "1 din 1 încărcate");
    await expect(loadAction).toHaveCount(0);
    await expect(orderRow.getByText("Lipsuri la culegere")).toBeVisible();
    await page.setViewportSize(previousViewport);
    await expectStock(page, "9", "—", "—", `${rack} 9`);
  });
});
