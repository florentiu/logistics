function credentials() {
  const email = process.env.LOGISTICS_VISUAL_EMAIL;
  const password = process.env.LOGISTICS_VISUAL_PASSWORD;
  if (!email || !password) throw new Error("Setează LOGISTICS_VISUAL_EMAIL și LOGISTICS_VISUAL_PASSWORD pentru contul de test.");
  return { Email: email, Password: password };
}

export async function signIn(page, path) {
  const { Email, Password } = credentials();
  await page.goto(path);
  await page.getByLabel("Email").fill(Email);
  await page.getByLabel("Parolă").fill(Password);
  await page.getByRole("button", { name: "Intră în cont" }).click();
}

export async function signInCookies(playwright, baseURL) {
  const context = await playwright.request.newContext({ baseURL });
  try {
    const login = await context.get("/login");
    if (!login.ok()) throw new Error(`Pagina de autentificare a răspuns cu HTTP ${login.status()}.`);
    const token = /name="__RequestVerificationToken"[^>]*value="([^"]+)"/.exec(await login.text())?.[1];
    if (!token) throw new Error("Lipsește tokenul formularului de autentificare.");
    const result = await context.post("/login", {
      form: { ...credentials(), __RequestVerificationToken: token },
      maxRedirects: 0,
    });
    if (result.status() !== 302) throw new Error(`Autentificarea pentru capturi a răspuns cu HTTP ${result.status()}.`);
    return (await context.storageState()).cookies;
  } finally {
    await context.dispose();
  }
}
