export async function signIn(page, path) {
  const email = process.env.TMS_VISUAL_EMAIL;
  const password = process.env.TMS_VISUAL_PASSWORD;
  if (!email || !password) throw new Error("Setează TMS_VISUAL_EMAIL și TMS_VISUAL_PASSWORD pentru contul de test.");

  await page.goto(path);
  await page.getByLabel("Email").fill(email);
  await page.getByLabel("Parolă").fill(password);
  await page.getByRole("button", { name: "Intră în cont" }).click();
}
