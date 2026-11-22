// Intrarea prin contul firmei, la furnizorul de identitate local (Keycloak, docker compose up -d
// keycloak): butonul din pagina de login, formularul Keycloak, apoi înapoi la pagina cerută.

function credentials() {
  const email = process.env.LOGISTICS_VISUAL_EMAIL;
  const password = process.env.LOGISTICS_VISUAL_PASSWORD;
  if (!email || !password) throw new Error("Setează LOGISTICS_VISUAL_EMAIL și LOGISTICS_VISUAL_PASSWORD pentru contul de test din Keycloak.");
  return { email, password };
}

export async function signIn(page, path) {
  const { email, password } = credentials();
  await page.goto(path);
  await page.getByRole("button", { name: "Intră cu contul firmei" }).click();
  await page.locator("#username").fill(email);
  await page.locator("#password").fill(password);
  await page.locator("#kc-login").click();
  await page.waitForURL((url) => url.pathname + url.search === path);
}

// cookie-urile unei sesiuni, pentru capturile care pornesc fiecare din pagina lor
export async function signInCookies(browser, baseURL) {
  const context = await browser.newContext({ baseURL });
  try {
    await signIn(await context.newPage(), "/");
    return (await context.storageState()).cookies;
  } finally {
    await context.close();
  }
}
